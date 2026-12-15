package com.musictycoon.agency;

import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Comparator;
import java.util.List;
import java.util.Optional;

import com.musictycoon.agency.hub.HubHudService;
import com.musictycoon.artist.OfficeRoster;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.notification.NotificationInbox;
import com.musictycoon.production.ProductionQuery;
import com.musictycoon.production.ProductionQuery.Active;
import com.musictycoon.wallet.WalletService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;

@Service
class LiveHubHudService implements HubHudService {
    private final CurrentAgency currentAgency;
    private final WalletService wallet;
    private final MailQuery mail;
    private final NotificationInbox notifications;
    private final GigCompletion gigs;
    private final ProductionQuery productions;
    private final HubGoals goals;
    private final GameConfig config;
    private final JdbcClient jdbc;

    LiveHubHudService(CurrentAgency currentAgency, WalletService wallet, MailQuery mail,
                      NotificationInbox notifications, GigCompletion gigs, ProductionQuery productions,
                      HubGoals goals, GameConfig config, JdbcClient jdbc) {
        this.currentAgency = currentAgency;
        this.wallet = wallet;
        this.mail = mail;
        this.notifications = notifications;
        this.gigs = gigs;
        this.productions = productions;
        this.goals = goals;
        this.config = config;
        this.jdbc = jdbc;
    }

    @Override
    // Resolve the player before taking the agency lock, then see a concurrent payout after waiting.
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Hud read() {
        long agencyId = currentAgency.id();
        Instant now = gigs.completeDue(agencyId);
        record Row(String name, int level, int exp, boolean guideRunning, int artists, int office) {}
        Row row = jdbc.sql("""
                        SELECT a.name, a.level, a.exp, a.tutorial_done_at IS NULL AND a.tutorial_skipped_at IS NULL,
                               (SELECT COUNT(*) FROM artist x WHERE x.owner_agency_id = a.id AND x.status <> 'DISCARDED'),
                               COALESCE((SELECT f.level FROM facility f WHERE f.agency_id = a.id AND f.type = 'OFFICE'), 1)
                        FROM agency a WHERE a.id = ?
                        """).param(agencyId)
                .query((r, n) -> new Row(r.getString(1), r.getInt(2), r.getInt(3), r.getBoolean(4), r.getInt(5), r.getInt(6)))
                .single();
        int[] steps = Arrays.stream(config.get("agency.level.exp").split(","))
                .map(String::trim).mapToInt(Integer::parseInt).toArray();
        int level = Math.clamp(row.level(), 1, steps.length);
        int capacity = OfficeRoster.capacity(config, row.office());
        long balance = wallet.balance(agencyId);
        Optional<Active> song = productions.active(agencyId);
        Goal goal = goals.next(new HubGoals.Agency(agencyId, level, row.exp(), steps, balance, row.artists(),
                row.artists() + OfficeRoster.reserved(jdbc, agencyId), capacity, row.office(), row.guideRunning()), song);
        return new Hud(balance, mail.countUnclaimed(agencyId), notifications.unreadCount(agencyId),
                row.name(), level, row.exp(), steps[level - 1], level < steps.length ? steps[level] : null,
                row.artists(), capacity, activities(agencyId, song, now), goal);
    }

    /** Everything that is running, soonest first. A finished recording stays until its release. */
    private List<Activity> activities(long agencyId, Optional<Active> song, Instant now) {
        record Timed(Instant endsAt, Activity activity) {}
        List<Timed> list = new ArrayList<>(jdbc.sql("""
                        SELECT 'GIG', a.name, g.name, x.started_at, x.ends_at
                        FROM gig_assignment x JOIN gig g ON g.id = x.gig_id JOIN artist a ON a.id = x.artist_id
                        WHERE x.agency_id = ? AND x.status = 'IN_PROGRESS'
                        UNION ALL
                        SELECT 'TRAINING', a.name, s.name, t.started_at, t.ends_at
                        FROM training t JOIN artist a ON a.id = t.artist_id JOIN session s ON s.id = t.session_id
                        WHERE a.owner_agency_id = ? AND t.status = 'IN_PROGRESS'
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
