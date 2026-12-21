package com.musictycoon.agency;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.List;
import java.util.Optional;

import com.musictycoon.agency.hub.HubHudService;
import com.musictycoon.artist.OfficeRoster;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.production.ProductionQuery;
import com.musictycoon.production.ProductionQuery.Active;
import com.musictycoon.wallet.IdleSettlement;
import com.musictycoon.wallet.StarterContract;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.TransactionDefinition;
import org.springframework.transaction.support.TransactionSynchronizationManager;
import org.springframework.transaction.support.TransactionTemplate;

@Service
class LiveHubHudService implements HubHudService {
    private record Row(long id, String name, int level, int exp, boolean guideRunning, int artists, int office,
                       long balance, int reserved, long unread, long unclaimed, boolean hasReleased,
                       boolean hasProduction, boolean hasTraining, String revision, String catalogue, String roster,
                       Idle idle) {
        boolean needsSettlement() {
            return idle == null ? !guideRunning && artists > 0 : idle.secondsToTick() <= 0;
        }

        HudChallenges.Key key() {
            return new HudChallenges.Key(id, level, artists, reserved, office, hasReleased, revision, catalogue, roster);
        }
    }

    private enum Mode { SNAPSHOT, LOCKED, SETTLED }

    private final IdleSettlement settlement;
    private final CurrentAgency currentAgency;
    private final GameClock clock;
    private final GigCompletion gigs;
    private final ProductionQuery productions;
    private final HubGoals goals;
    private final HudChallenges challenges;
    private final GameConfig config;
    private final JdbcClient jdbc;
    private final TransactionTemplate transaction;
    private final boolean snapshots;
    private final Counter snapshotHits;

    LiveHubHudService(IdleSettlement settlement, CurrentAgency currentAgency, GigCompletion gigs, ProductionQuery productions,
                      HubGoals goals, GameConfig config, JdbcClient jdbc, GameClock clock,
                      HudChallenges challenges, PlatformTransactionManager manager, MeterRegistry registry,
                      @Value("${game.hud.snapshot:true}") boolean snapshots) {
        this.transaction = new TransactionTemplate(manager);
        this.transaction.setIsolationLevel(TransactionDefinition.ISOLATION_READ_COMMITTED);
        this.snapshots = snapshots && challenges.enabled();
        this.snapshotHits = registry.counter("game.hud.snapshot");
        this.challenges = challenges;
        this.currentAgency = currentAgency;
        this.settlement = settlement;
        this.clock = clock;
        this.gigs = gigs;
        this.productions = productions;
        this.goals = goals;
        this.config = config;
        this.jdbc = jdbc;
    }

    @Override
    public Hud read() {
        long userId = currentAgency.userId();
        if (snapshots && config.canPinSnapshot() && !TransactionSynchronizationManager.isActualTransactionActive()) {
            HudChallenges.Entry entry = challenges.hint(userId);
            if (entry != null) {
                Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
                // One non-locking statement observes the owner, activity, wallet, inbox and revisions
                // together. Never finish this path with a second database read.
                Row row = summary(userId, now, Mode.SNAPSHOT).orElse(null);
                if (row != null && !row.needsSettlement()
                        && !row.hasProduction() && !row.hasTraining()
                        && entry.key().equals(row.key()) && config.pinSnapshot(row.revision())) {
                    snapshotHits.increment();
                    return render(userId, row, now, false, challenges.hit(entry));
                }
            }
        }
        return transaction.execute(status -> readLocked(userId));
    }

    private Hud readLocked(long userId) {
        long agencyId = currentAgency.idForUpdate();
        // Take the time and read related rows only after any competing payout has released the lock.
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        Optional<Row> idle = summary(agencyId, now, Mode.LOCKED);
        if (idle.isEmpty() || idle.get().needsSettlement()) {
            settlement.settle(agencyId);
            now = clock.now().truncatedTo(ChronoUnit.SECONDS);
            idle = summary(agencyId, now, Mode.LOCKED);
        }
        boolean hadGig = idle.isEmpty();
        Row row;
        if (hadGig) {
            now = gigs.completeDue(agencyId);
            row = summary(agencyId, now, Mode.SETTLED).orElseThrow();
        } else {
            row = idle.get();
        }
        config.pinSnapshot(row.revision());
        return render(userId, row, now, hadGig, null);
    }

    private Hud render(long userId, Row row, Instant now, boolean hadGig, HudChallenges.Facts facts) {
        long agencyId = row.id();
        int[] steps = Arrays.stream(config.get("agency.level.exp").split(","))
                .map(String::trim).mapToInt(Integer::parseInt).toArray();
        int capacity = OfficeRoster.capacity(config, row.office());
        Optional<Active> song = row.hasProduction() ? productions.active(agencyId) : Optional.empty();
        var agency = new HubGoals.Agency(agencyId, row.level(), row.exp(), steps, row.balance(), row.artists(),
                row.artists() + row.reserved(), capacity, row.office(), row.guideRunning(), row.hasReleased());
        int level = agency.level();
        Goal goal = facts == null ? goals.next(agency, song, userId, row.key()) : goals.cached(agency, facts);
        return new Hud(row.balance(), row.unclaimed(), row.unread(),
                row.name(), level, row.exp(), steps[level - 1], level < steps.length ? steps[level] : null,
                row.artists(), capacity, activities(agencyId, song, now, hadGig || row.hasTraining()), goal, row.idle());
    }

    private Optional<Row> summary(long id, Instant now, Mode mode) {
        boolean snapshot = mode == Mode.SNAPSHOT;
        String owner = snapshot
                ? "JOIN user_account u ON u.id = a.user_id WHERE u.id = ? AND u.status = 'ACTIVE'"
                : "WHERE a.id = ?";
        // Mixing a locking subquery with a snapshot could fetch a newer rules revision.
        String version = !config.canPinSnapshot() ? "NULL" : snapshot
                ? "(SELECT revision FROM game_config_revision WHERE singleton = 1)"
                : "(SELECT revision FROM game_config_revision WHERE singleton = 1 FOR SHARE)";
        String scores = challenges.enabled() && mode != Mode.SETTLED
                ? """
                  (SELECT revision FROM hud_goal_revision WHERE agency_id = 0) AS catalogue,
                  (SELECT revision FROM hud_goal_revision WHERE agency_id = a.id) AS roster
                  """ : "NULL AS catalogue, NULL AS roster";
        return jdbc.sql("""
                        SELECT a.id, a.name, a.level, a.exp, a.tutorial_done_at IS NULL AND a.tutorial_skipped_at IS NULL AS guiding,
                               (SELECT COUNT(*) FROM artist x WHERE x.owner_agency_id = a.id AND x.status <> 'DISCARDED') AS artists,
                               COALESCE((SELECT f.level FROM facility f WHERE f.agency_id = a.id AND f.type = 'OFFICE'), 1) AS office,
                               a.currency, st.settled_through, st.work_ticks, st.rest_ticks, st.support_ticks,
                               st.bill_carry, lead_artist.status='IDLE' AND lead_artist.owner_agency_id=a.id AS working,
                               (SELECT COUNT(*) FROM bid b WHERE b.agency_id = a.id AND b.status = 'TOP') AS held_seats,
                               (SELECT COUNT(*) FROM notification n WHERE n.agency_id = a.id AND n.read_at IS NULL) AS unread_count,
                               (SELECT COUNT(*) FROM mail m WHERE m.agency_id = a.id AND %s) AS unclaimed,
                               EXISTS(SELECT 1 FROM `release` rel WHERE rel.agency_id = a.id) AS has_released,
                               EXISTS(SELECT 1 FROM production p WHERE p.agency_id = a.id AND p.active_slot = 1) AS has_production,
                               EXISTS(SELECT 1 FROM artist ar JOIN training t ON t.active_artist_id = ar.id
                                      WHERE ar.owner_agency_id = a.id) AS has_training,
                               %s AS config_revision, %s
                        FROM agency a
                        LEFT JOIN agency_settlement st ON st.agency_id = a.id
                        LEFT JOIN artist lead_artist ON lead_artist.id = st.artist_id
                        %s
                          AND (? OR NOT EXISTS (SELECT 1 FROM gig_assignment x
                                                WHERE x.agency_id = a.id AND x.status = 'IN_PROGRESS'))
                        """.formatted(MailQuery.UNCLAIMED, version, scores, owner))
                .params(Timestamp.from(now), id, mode == Mode.SETTLED)
                .query((r, n) -> new Row(r.getLong("id"), r.getString("name"), r.getInt("level"), r.getInt("exp"),
                        r.getBoolean("guiding"), r.getInt("artists"), r.getInt("office"),
                        r.getLong("currency"), r.getInt("held_seats"), r.getLong("unread_count"),
                        r.getLong("unclaimed"), r.getBoolean("has_released"), r.getBoolean("has_production"),
                        r.getBoolean("has_training"), r.getString("config_revision"),
                        r.getString("catalogue"), r.getString("roster"), projection(r, now)))
                .optional();
    }

    private static Idle projection(java.sql.ResultSet row, Instant now) throws java.sql.SQLException {
        Timestamp through = row.getTimestamp("settled_through");
        if (through == null) return null;
        var state = new StarterContract.State(row.getInt("work_ticks"), row.getInt("rest_ticks"),
                row.getInt("support_ticks"), row.getInt("bill_carry"));
        long elapsed = Math.max(0, now.getEpochSecond() - through.toInstant().getEpochSecond());
        return new Idle(StarterContract.RATE, (int) Math.max(0, 30 - elapsed), state.workTicks(), state.restTicks(),
                state.supportTicks(), state.dailyBill(), state.billCarry(), row.getBoolean("working"));
    }

    /** Everything that is running, soonest first. A finished recording stays until its release. */
    private List<Activity> activities(long agencyId, Optional<Active> song, Instant now, boolean hasArtistWork) {
        if (!hasArtistWork && song.isEmpty()) return List.of();
        record Timed(Instant endsAt, Activity activity) {}
        List<Timed> list = new ArrayList<>();
        if (hasArtistWork) list.addAll(jdbc.sql("""
                        SELECT 'GIG', a.name, g.name, x.started_at, x.ends_at
                        FROM gig_assignment x JOIN gig g ON g.id = x.gig_id JOIN artist a ON a.id = x.artist_id
                        WHERE x.agency_id = ? AND x.status = 'IN_PROGRESS'
                        UNION ALL
                        SELECT 'TRAINING', a.name, s.name, t.started_at, t.ends_at
                        FROM artist a JOIN training t ON t.active_artist_id = a.id JOIN session s ON s.id = t.session_id
                        WHERE a.owner_agency_id = ?
                        """).params(agencyId, agencyId)
                .query((r, n) -> {
                    Instant endsAt = r.getTimestamp(5).toInstant();
                    return new Timed(endsAt, activity(Kind.valueOf(r.getString(1)), r.getString(2), r.getString(3),
                            r.getTimestamp(4).toInstant(), endsAt, now));
                }).list());
        song.ifPresent(s -> list.add(new Timed(s.endsAt(),
                activity(Kind.PRODUCTION, null, s.genreName(), s.startedAt(), s.endsAt(), s.done() ? s.endsAt() : now))));
        list.sort(Comparator.comparing(Timed::endsAt));
        return list.stream().map(Timed::activity).toList();
    }

    private static Activity activity(Kind kind, String artist, String title, Instant startedAt, Instant endsAt, Instant now) {
        long left = Math.max(0, Duration.between(now, endsAt).toSeconds());
        return new Activity(kind, artist, title, Duration.between(startedAt, endsAt).toSeconds(), left, left == 0);
    }
}
