package com.musictycoon.production;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.agency.BoothService;
import com.musictycoon.agency.FacilityQuery;
import com.musictycoon.artist.ArtistGrowth;
import com.musictycoon.artist.ArtistLock;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.notification.NotificationService;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Production and release (FR-005, FR-006), unlocking (FR-009) and the true ending (FR-010).
 * Data flow follows erd.md 5.1. Every write for one action happens in one transaction.
 */
@Service
public class ProductionService {
    public record SlotRequest(long sessionId, long artistId) {}

    /**
     * Everything SCR-012 compares: the release against the song's requirements, money and agency experience gained.
     * {@code alreadyUnlocked}: passed, but the song was unlocked before, so only the badge shows.
     */
    public record ReleaseResult(long releaseId, long productionId, String genreName, String songTitle, int filledSessions,
                                int score, long revenue, int streakPenaltyPercent, long balance, int requiredScore,
                                long requiredRevenue, int agencyExp, boolean unlockPassed, boolean alreadyUnlocked,
                                UnlockedSong unlockedSong, boolean trueEnding, String coverKey) {}

    public record UnlockedSong(long id, String title, int unlockOrder, boolean flagship, String fullMixKey,
                               String rewardVideoKey) {}

    private record Target(long songId, String title, int unlockOrder, boolean flagship, int requiredScore,
                          long requiredRevenue, String fullMixKey, String rewardVideoKey) {}

    private record Row(long id, long agencyId, long genreId, String genreCode, long songId, String status,
                       Instant endsAt) {}

    private record Slot(long sessionId, long artistId, int rank) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final ProductionRules rules;
    private final WalletService wallet;
    private final ArtistLock artistLock;
    private final ArtistGrowth artistGrowth;
    private final AgencyGrowth agencyGrowth;
    private final FacilityQuery facilities;
    private final BoothService booths;
    private final NotificationService notifications;

    ProductionService(JdbcClient jdbc, GameClock clock, ProductionRules rules, WalletService wallet,
                      ArtistLock artistLock, ArtistGrowth artistGrowth, AgencyGrowth agencyGrowth,
                      FacilityQuery facilities, BoothService booths, NotificationService notifications) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.rules = rules;
        this.wallet = wallet;
        this.artistLock = artistLock;
        this.artistGrowth = artistGrowth;
        this.agencyGrowth = agencyGrowth;
        this.facilities = facilities;
        this.booths = booths;
        this.notifications = notifications;
    }

    /** Starts one production. The agency row lock serializes booth and "one production at a time" checks. */
    @Transactional
    public long start(long agencyId, long genreId, List<SlotRequest> slots) {
        if (slots == null || slots.isEmpty() || slots.size() > 4)
            throw bad("SLOTS_INVALID", "슬롯에 아티스트를 1명 이상, 4명 이하로 넣어 주세요.");
        Set<Long> sessions = new HashSet<>();
        Set<Long> artists = new HashSet<>();
        for (SlotRequest slot : slots) {
            if (!sessions.add(slot.sessionId())) throw bad("SLOTS_INVALID", "같은 세션에 두 명을 넣을 수 없습니다.");
            if (!artists.add(slot.artistId())) throw bad("SLOTS_INVALID", "한 아티스트는 한 세션만 맡을 수 있습니다.");
        }

        boolean tutorial = lockAgency(agencyId);
        boolean released = jdbc.sql("SELECT COUNT(*) FROM genre WHERE id = ? AND released = TRUE")
                .param(genreId).query(Long.class).single() > 0;
        if (!released) throw bad("GENRE_UNAVAILABLE", "지금 제작할 수 없는 장르입니다.");
        Set<Long> genreSessions = new HashSet<>(jdbc.sql("SELECT session_id FROM genre_session WHERE genre_id = ?")
                .param(genreId).query(Long.class).list());
        if (!genreSessions.containsAll(sessions)) throw bad("SLOTS_INVALID", "이 장르에 없는 세션입니다.");

        long active = jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ? AND status IN ('IN_PROGRESS', 'DONE')")
                .param(agencyId).query(Long.class).single();
        if (active > 0) throw conflict("PRODUCTION_ACTIVE", "진행 중이거나 발매를 기다리는 곡이 있습니다.");
        if (!booths.hasFree(agencyId)) throw conflict("BOOTH_BUSY", "녹음 부스가 모두 사용 중입니다.");

        List<Long> owned = jdbc.sql("""
                        SELECT id FROM artist WHERE owner_agency_id = ? AND status <> 'DISCARDED' AND id IN (%s)
                        """.formatted(placeholders(artists.size())))
                .params(concat(agencyId, artists)).query(Long.class).list();
        if (owned.size() != artists.size()) throw bad("ARTIST_NOT_OWNED", "우리 기획사 아티스트만 넣을 수 있습니다.");
        for (long artistId : artists)
            if (!artistLock.occupy(artistId, ArtistLock.WorkStatus.PRODUCING))
                throw conflict("ARTIST_BUSY", "다른 일을 하고 있는 아티스트가 있습니다.");

        Target target = nextTarget(agencyId, genreId);
        int parts = slots.size();
        long cost = tutorial ? 0 : rules.cost(parts);
        Duration duration = tutorial ? rules.tutorialDuration()
                : rules.duration(parts, facilities.studio(agencyId).productionTimeMultiplier());
        // The production columns store whole seconds. Avoid MySQL rounding a late start into the next second.
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);

        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO production (agency_id, genre_id, target_song_id, status, cost, started_at, ends_at)
                        VALUES (?, ?, ?, 'IN_PROGRESS', ?, ?, ?)
                        """)
                .params(agencyId, genreId, target.songId(), cost, Timestamp.from(now), Timestamp.from(now.plus(duration)))
                .update(keys);
        long productionId = keys.getKey().longValue();
        for (SlotRequest slot : slots) {
            int rank = artistGrowth.rankOf(slot.artistId(), slot.sessionId());
            jdbc.sql("INSERT INTO production_slot (production_id, session_id, artist_id, rank_snapshot) VALUES (?, ?, ?, ?)")
                    .params(productionId, slot.sessionId(), slot.artistId(), rank).update();
        }
        if (cost > 0) wallet.spend(agencyId, cost, "PRODUCTION_COST", new WalletService.Ref("production", productionId));
        return productionId;
    }

    /** Releases a finished production once. Revenue, experience, unlock and ending are all decided here. */
    @Transactional
    public ReleaseResult release(long agencyId, long productionId) {
        lockAgency(agencyId);
        Row production = jdbc.sql("""
                        SELECT p.id, p.agency_id, p.genre_id, g.code, p.target_song_id, p.status, p.ends_at
                        FROM production p JOIN genre g ON g.id = p.genre_id
                        WHERE p.id = ? AND p.agency_id = ? FOR UPDATE
                        """)
                .params(productionId, agencyId)
                .query((rs, n) -> new Row(rs.getLong(1), rs.getLong(2), rs.getLong(3), rs.getString(4), rs.getLong(5),
                        rs.getString(6), rs.getTimestamp(7).toInstant()))
                .optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "PRODUCTION_NOT_FOUND", "제작 기록을 찾을 수 없습니다."));
        if ("RELEASED".equals(production.status())) throw conflict("ALREADY_RELEASED", "이미 발매한 곡입니다.");
        if ("CANCELLED".equals(production.status())) throw conflict("PRODUCTION_CANCELLED", "취소한 제작은 발매할 수 없어요.");
        Instant now = clock.now();
        if (production.endsAt().isAfter(now)) {
            // A clock adjustment cannot undo a completion already committed by a read or the scheduler.
            if (!"DONE".equals(production.status())) throw conflict("PRODUCTION_NOT_DONE", "아직 제작 중입니다.");
            now = production.endsAt();
        }

        List<Slot> slots = jdbc.sql("SELECT session_id, artist_id, rank_snapshot FROM production_slot WHERE production_id = ?")
                .param(productionId)
                .query((rs, n) -> new Slot(rs.getLong(1), rs.getLong(2), rs.getInt(3)))
                .list();
        Target target = target(production.songId());
        int score = rules.score(slots.stream().map(Slot::rank).toList());
        long revenue = rules.revenue(score, agencyGrowth.revenueMultiplier(agencyId));
        boolean passed = slots.size() == 4 && score >= target.requiredScore() && revenue >= target.requiredRevenue();
        long releaseCount = jdbc.sql("SELECT COUNT(*) FROM `release` WHERE agency_id = ?").param(agencyId)
                .query(Long.class).single();
        String cover = "cover/" + production.genreCode().toLowerCase() + "/" + (releaseCount % rules.coverCount() + 1);

        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO `release` (production_id, agency_id, genre_id, cover_key, filled_sessions, score, revenue,
                                               streak_penalty_percent, unlock_passed, released_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                        """)
                .params(productionId, agencyId, production.genreId(), cover, slots.size(), score, revenue,
                        0, passed, Timestamp.from(now))
                .update(keys);
        long releaseId = keys.getKey().longValue();
        int changed = jdbc.sql("UPDATE production SET status = 'RELEASED' WHERE id = ? AND status IN ('IN_PROGRESS', 'DONE')")
                .param(productionId).update();
        if (changed != 1) throw conflict("ALREADY_RELEASED", "이미 발매한 곡입니다.");
        // A release at the deadline can beat the scheduler. The locked row tells us whether finish already notified.
        if ("IN_PROGRESS".equals(production.status())) notifyCompletion(agencyId);

        // The server can verify the full band from the recording snapshot. Never trust client fan totals.
        if (slots.size() == 4) {
            int award = 60 + 2 * slots.stream().mapToInt(Slot::rank).sum();
            jdbc.sql("""
                    INSERT INTO encore_ticket(release_id,agency_id,fan_award)
                    SELECT ?,agency_id,? FROM production WHERE id=? AND cost>0
                    """).params(releaseId, award, productionId).update();
        }
        long balance = revenue > 0
                ? wallet.earn(agencyId, revenue, "RELEASE_REVENUE", new WalletService.Ref("release", releaseId))
                : wallet.balance(agencyId);
        for (Slot slot : slots) {
            artistGrowth.addExp(slot.artistId(), slot.sessionId(), rules.releaseArtistExp());
            artistLock.free(slot.artistId());
        }
        agencyGrowth.addExp(agencyId, score);

        UnlockedSong unlocked = null;
        boolean ending = false;
        if (passed) {
            int inserted = jdbc.sql("""
                            INSERT IGNORE INTO unlocked_song (agency_id, song_id, release_id, unlocked_at) VALUES (?, ?, ?, ?)
                            """)
                    .params(agencyId, target.songId(), releaseId, Timestamp.from(now)).update();
            if (inserted == 1) {
                unlocked = new UnlockedSong(target.songId(), target.title(), target.unlockOrder(), target.flagship(),
                        target.fullMixKey(), target.rewardVideoKey());
                ending = reachEnding(agencyId, now);
            }
        }
        String genreName = jdbc.sql("SELECT name FROM genre WHERE id = ?").param(production.genreId())
                .query(String.class).single();
        return new ReleaseResult(releaseId, productionId, genreName, target.title(), slots.size(), score, revenue,
                0, balance, target.requiredScore(), target.requiredRevenue(), score,
                passed, passed && unlocked == null, unlocked, ending, cover);
    }

    public record Cancelled(long productionId, long refund, long balance) {}

    /**
     * Cancels a production that is still running (D-11): half the cost back (production.cancel.refund), the
     * artists return to the lounge, the booth frees up. A finished production cannot be cancelled, only released.
     */
    @Transactional
    public Cancelled cancel(long agencyId, long productionId) {
        lockAgency(agencyId);
        record Head(String status, long cost, Instant endsAt) {}
        Head head = jdbc.sql("SELECT status, cost, ends_at FROM production WHERE id = ? AND agency_id = ? FOR UPDATE")
                .params(productionId, agencyId)
                .query((rs, n) -> new Head(rs.getString(1), rs.getLong(2), rs.getTimestamp(3).toInstant()))
                .optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "PRODUCTION_NOT_FOUND", "제작 기록을 찾을 수 없습니다."));
        if (!"IN_PROGRESS".equals(head.status()) || !head.endsAt().isAfter(clock.now()))
            throw conflict("CANNOT_CANCEL", "끝난 제작은 취소할 수 없어요. 발매해 주세요.");
        jdbc.sql("UPDATE production SET status = 'CANCELLED' WHERE id = ? AND status = 'IN_PROGRESS'").param(productionId).update();
        for (long artistId : jdbc.sql("SELECT artist_id FROM production_slot WHERE production_id = ?")
                .param(productionId).query(Long.class).list())
            artistLock.free(artistId);
        long refund = rules.cancelRefund(head.cost());
        long balance = refund > 0
                ? wallet.earn(agencyId, refund, "PRODUCTION_REFUND", new WalletService.Ref("production", productionId))
                : wallet.balance(agencyId);
        return new Cancelled(productionId, refund, balance);
    }

    /** Settle due recordings before reading the timer or checking booth capacity. Artists stay until release. */
    @Transactional
    public Instant completeDueForAgency(long agencyId) {
        // Production timestamps have whole-second precision. Use this same cutoff for the countdown.
        Instant checkedAt = clock.now().truncatedTo(ChronoUnit.SECONDS);
        jdbc.sql("""
                        SELECT id FROM production
                        WHERE agency_id = ? AND status = 'IN_PROGRESS' AND ends_at <= ?
                        """)
                .params(agencyId, Timestamp.from(checkedAt)).query(Long.class).list()
                .forEach(id -> finish(id, agencyId));
        return checkedAt;
    }

    /** Marks finished productions DONE (frees the booth) and notifies once. Called by the scheduler. */
    @Transactional
    public int completeDue() {
        Instant now = clock.now();
        List<Map.Entry<Long, Long>> due = jdbc.sql("""
                        SELECT id, agency_id FROM production WHERE status = 'IN_PROGRESS' AND ends_at <= ?
                        ORDER BY ends_at LIMIT 200
                        """)
                .param(Timestamp.from(now))
                .query((rs, n) -> Map.entry(rs.getLong(1), rs.getLong(2)))
                .list();
        int done = 0;
        // A batch can span multiple agencies. Take their locks in a consistent order.
        due.sort(Map.Entry.comparingByValue());
        for (Map.Entry<Long, Long> row : due)
            if (finish(row.getKey(), row.getValue())) done++;
        return done;
    }

    private boolean finish(long id, long agencyId) {
        // Match release/cancel and avoid taking the notification FK's agency lock after production.
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(agencyId).query(Long.class).single();
        if (jdbc.sql("UPDATE production SET status = 'DONE' WHERE id = ? AND status = 'IN_PROGRESS'")
                .param(id).update() != 1) return false;
        notifyCompletion(agencyId);
        return true;
    }

    private void notifyCompletion(long agencyId) {
        notifications.push(agencyId, "PRODUCTION_DONE", "Production");
    }

    /** True when every song of every released genre is unlocked; records the moment once (FR-010). */
    private boolean reachEnding(long agencyId, Instant now) {
        long missing = jdbc.sql("""
                        SELECT COUNT(*) FROM song s JOIN genre g ON g.id = s.genre_id AND g.released = TRUE
                        WHERE NOT EXISTS (SELECT 1 FROM unlocked_song u WHERE u.agency_id = ? AND u.song_id = s.id)
                        """).param(agencyId).query(Long.class).single();
        if (missing > 0) return false;
        return jdbc.sql("UPDATE agency SET true_ending_at = ? WHERE id = ? AND true_ending_at IS NULL")
                .params(Timestamp.from(now), agencyId).update() == 1;
    }

    /** The first song of the genre this agency has not unlocked yet; the flagship again once all are unlocked. */
    private Target nextTarget(long agencyId, long genreId) {
        long songId = jdbc.sql("""
                        SELECT s.id FROM song s
                        WHERE s.genre_id = ? AND NOT EXISTS (
                            SELECT 1 FROM unlocked_song u WHERE u.agency_id = ? AND u.song_id = s.id)
                        ORDER BY s.unlock_order LIMIT 1
                        """)
                .params(genreId, agencyId).query(Long.class).optional()
                .orElseGet(() -> jdbc.sql("SELECT id FROM song WHERE genre_id = ? ORDER BY is_flagship DESC, unlock_order DESC LIMIT 1")
                        .param(genreId).query(Long.class).optional()
                        .orElseThrow(() -> bad("GENRE_UNAVAILABLE", "이 장르에는 곡이 없습니다.")));
        return target(songId);
    }

    private Target target(long songId) {
        return jdbc.sql("""
                        SELECT id, title, unlock_order, is_flagship, required_score, required_revenue, full_mix_key,
                               reward_video_key FROM song WHERE id = ?
                        """)
                .param(songId)
                .query((rs, n) -> new Target(rs.getLong(1), rs.getString(2), rs.getInt(3), rs.getBoolean(4), rs.getInt(5),
                        rs.getLong(6), rs.getString(7), rs.getString(8)))
                .single();
    }

    /**
     * Locks the agency row for this transaction.
     * @return true for the tutorial production: the first one, before the tutorial is finished. A cancelled
     *         production does not count, so cancelling the tutorial song keeps the short tutorial timer.
     */
    private boolean lockAgency(long agencyId) {
        List<Timestamp> tutorialDone = jdbc.sql("SELECT tutorial_done_at FROM agency WHERE id = ? FOR UPDATE")
                .param(agencyId)
                .query((rs, n) -> rs.getTimestamp(1))
                .list();
        if (tutorialDone.isEmpty()) throw new ApiException(HttpStatus.FORBIDDEN, "NO_AGENCY", "기획사가 없습니다.");
        if (tutorialDone.get(0) != null) return false;
        return jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ? AND status <> 'CANCELLED'")
                .param(agencyId).query(Long.class).single() == 0;
    }

    private static String placeholders(int n) {
        return String.join(", ", java.util.Collections.nCopies(n, "?"));
    }

    private static Object[] concat(long first, Set<Long> rest) {
        List<Object> values = new ArrayList<>();
        values.add(first);
        values.addAll(rest);
        return values.toArray();
    }

    private static ApiException bad(String code, String message) {
        return new ApiException(HttpStatus.BAD_REQUEST, code, message);
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
