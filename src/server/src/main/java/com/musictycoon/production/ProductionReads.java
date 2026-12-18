package com.musictycoon.production;

import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Optional;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.agency.FacilityQuery;
import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * What the recording-studio screens show (SCR-009 ~ 011). Artist rows belong to Seyoung's feature and are only read
 * here; ranks come through her ArtistGrowth contract. Unity's JsonUtility cannot read null objects, so optional
 * parts come with a flag ({@code hasCurrent}).
 */
@Component
class ProductionReads {
    record Board(boolean tutorial, boolean hasCurrent, Current current, List<Genre> genres, List<Artist> artists,
                 List<Plan> plans, Scoring scoring) {}

    /** Lets the slot board show the expected score and revenue (SCR-010) with the same formula as the server. */
    record Scoring(int base, List<Integer> rankBonus, long revenuePerPoint, BigDecimal agencyMultiplier) {}

    /** streakPenaltyPercent: the cut a release of this genre would get right now (D-13). */
    record Genre(long id, String code, String name, List<Session> sessions, Target target, List<Stem> stems,
                 int streakPenaltyPercent) {}

    record Session(long id, String code, String name, int slotOrder) {}

    /** bpm and firstBeatMs: the song's bar grid, where the board switches parts (NFR-007). */
    record Target(long songId, String title, int unlockOrder, boolean flagship, int requiredScore, long requiredRevenue,
                  boolean allUnlocked, BigDecimal bpm, int firstBeatMs) {}

    record Stem(long sessionId, int soundLevel, String audioKey) {}

    record Artist(long id, String name, String potentialGrade, String status, List<Skill> skills) {}

    record Skill(long sessionId, int rank) {}

    record Plan(int parts, long cost, long seconds) {}

    record Current(long id, long genreId, String genreName, String songTitle, String status, Instant startedAt,
                   Instant endsAt, long secondsLeft, long cost, List<CurrentSlot> slots, List<Stem> stems,
                   BigDecimal bpm, int firstBeatMs) {}

    record CurrentSlot(long sessionId, String sessionName, long artistId, String artistName, int rank) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final ProductionRules rules;
    private final ProductionService productions;
    private final GameConfig config;
    private final FacilityQuery facilities;
    private final AgencyGrowth agencyGrowth;

    ProductionReads(JdbcClient jdbc, GameClock clock, ProductionRules rules, GameConfig config,
                    FacilityQuery facilities, AgencyGrowth agencyGrowth, ProductionService productions) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.rules = rules;
        this.config = config;
        this.facilities = facilities;
        this.agencyGrowth = agencyGrowth;
        this.productions = productions;
    }

    Board board(long agencyId) {
        boolean tutorial = isTutorial(agencyId);
        Optional<Current> current = current(agencyId);
        BigDecimal studio = facilities.studio(agencyId).productionTimeMultiplier();
        List<Plan> plans = new ArrayList<>();
        for (int parts = 1; parts <= 4; parts++) {
            Duration duration = tutorial ? rules.tutorialDuration() : rules.duration(parts, studio);
            plans.add(new Plan(parts, tutorial ? 0 : rules.cost(parts), duration.toSeconds()));
        }
        Scoring scoring = new Scoring(rules.scoreBase(), rules.rankBonus(), rules.revenuePerPoint(),
                agencyGrowth.revenueMultiplier(agencyId));
        return new Board(tutorial, current.isPresent(), current.orElse(null), genres(agencyId), artists(agencyId), plans,
                scoring);
    }

    Optional<Current> current(long agencyId) {
        // Commit DONE before reporting it. A later request can see an earlier wall clock.
        Instant checkedAt = productions.completeDueForAgency(agencyId);
        record Head(long id, long genreId, String genreName, String songTitle, long songId, String status,
                    Instant startedAt, Instant endsAt, long cost, BigDecimal bpm, int firstBeatMs) {}
        Optional<Head> head = jdbc.sql("""
                        SELECT p.id, p.genre_id, g.name, s.title, s.id, p.status, p.started_at, p.ends_at, p.cost,
                               s.bpm, s.first_beat_ms
                        FROM production p JOIN genre g ON g.id = p.genre_id JOIN song s ON s.id = p.target_song_id
                        WHERE p.agency_id = ? AND p.status IN ('IN_PROGRESS', 'DONE')
                        """)
                .param(agencyId)
                .query((rs, n) -> new Head(rs.getLong(1), rs.getLong(2), rs.getString(3), rs.getString(4), rs.getLong(5),
                        rs.getString(6), rs.getTimestamp(7).toInstant(), rs.getTimestamp(8).toInstant(), rs.getLong(9),
                        rs.getBigDecimal(10), rs.getInt(11)))
                .optional();
        return head.map(h -> {
            List<CurrentSlot> slots = jdbc.sql("""
                            SELECT ps.session_id, se.name, ps.artist_id, a.name, ps.rank_snapshot
                            FROM production_slot ps JOIN session se ON se.id = ps.session_id JOIN artist a ON a.id = ps.artist_id
                            JOIN genre_session gs ON gs.session_id = ps.session_id AND gs.genre_id = ?
                            WHERE ps.production_id = ? ORDER BY gs.slot_order
                            """)
                    .params(h.genreId(), h.id())
                    .query((rs, n) -> new CurrentSlot(rs.getLong(1), rs.getString(2), rs.getLong(3), rs.getString(4), rs.getInt(5)))
                    .list();
            List<Stem> stems = new ArrayList<>();
            for (CurrentSlot slot : slots) {
                jdbc.sql("SELECT audio_key FROM song_stem WHERE song_id = ? AND session_id = ? AND sound_level = ?")
                        .params(h.songId(), slot.sessionId(), SKILLED).query(String.class).optional()
                        .ifPresent(key -> stems.add(new Stem(slot.sessionId(), SKILLED, key)));
            }
            long left = "DONE".equals(h.status()) ? 0 : Math.max(1, Duration.between(checkedAt, h.endsAt()).toSeconds());
            return new Current(h.id(), h.genreId(), h.genreName(), h.songTitle(), h.status(), h.startedAt(), h.endsAt(),
                    left, h.cost(), slots, stems, h.bpm(), h.firstBeatMs());
        });
    }

    /** Songs have one stem level, the skilled take, for every rank (D-42, 12/18). Rank still changes the score. */
    static final int SKILLED = 2;

    private List<Genre> genres(long agencyId) {
        List<Genre> genres = new ArrayList<>();
        record G(long id, String code, String name) {}
        for (G g : jdbc.sql("SELECT id, code, name FROM genre WHERE released = TRUE ORDER BY sort_order, id")
                .query((rs, n) -> new G(rs.getLong(1), rs.getString(2), rs.getString(3))).list()) {
            List<Session> sessions = jdbc.sql("""
                            SELECT s.id, s.code, s.name, gs.slot_order FROM genre_session gs JOIN session s ON s.id = gs.session_id
                            WHERE gs.genre_id = ? ORDER BY gs.slot_order
                            """)
                    .param(g.id())
                    .query((rs, n) -> new Session(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getInt(4)))
                    .list();
            Optional<Target> next = jdbc.sql("""
                            SELECT s.id, s.title, s.unlock_order, s.is_flagship, s.required_score, s.required_revenue,
                                   s.bpm, s.first_beat_ms
                            FROM song s WHERE s.genre_id = ? AND NOT EXISTS (
                                SELECT 1 FROM unlocked_song u WHERE u.agency_id = ? AND u.song_id = s.id)
                            ORDER BY s.unlock_order LIMIT 1
                            """)
                    .params(g.id(), agencyId)
                    .query((rs, n) -> new Target(rs.getLong(1), rs.getString(2), rs.getInt(3), rs.getBoolean(4),
                            rs.getInt(5), rs.getLong(6), false, rs.getBigDecimal(7), rs.getInt(8)))
                    .optional();
            Target target = next.orElseGet(() -> jdbc.sql("""
                            SELECT id, title, unlock_order, is_flagship, required_score, required_revenue, bpm, first_beat_ms
                            FROM song WHERE genre_id = ? ORDER BY is_flagship DESC, unlock_order DESC LIMIT 1
                            """)
                    .param(g.id())
                    .query((rs, n) -> new Target(rs.getLong(1), rs.getString(2), rs.getInt(3), rs.getBoolean(4),
                            rs.getInt(5), rs.getLong(6), true, rs.getBigDecimal(7), rs.getInt(8)))
                    .optional().orElse(null));
            List<Stem> stems = target == null ? List.of() : jdbc.sql("""
                            SELECT session_id, sound_level, audio_key FROM song_stem WHERE song_id = ?
                            ORDER BY session_id, sound_level
                            """)
                    .param(target.songId())
                    .query((rs, n) -> new Stem(rs.getLong(1), rs.getInt(2), rs.getString(3)))
                    .list();
            long recent = jdbc.sql("SELECT COUNT(*) FROM `release` WHERE agency_id = ? AND genre_id = ? AND released_at > ?")
                    .params(agencyId, g.id(), Timestamp.from(clock.now().minus(rules.streakWindow())))
                    .query(Long.class).single();
            int streak = rules.streakPenalty(recent).movePointRight(2).intValue();
            if (target != null) genres.add(new Genre(g.id(), g.code(), g.name(), sessions, target, stems, streak));
        }
        return genres;
    }

    private List<Artist> artists(long agencyId) {
        ArtistRanks ranks = ArtistRanks.load(config);
        List<Artist> artists = new ArrayList<>();
        // One query for the whole roster: the board is the most used screen (one row per artist and session).
        jdbc.sql("""
                        SELECT a.id, a.name, a.potential_grade, a.status, k.session_id, k.exp
                        FROM artist a LEFT JOIN artist_skill k ON k.artist_id = a.id
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED' ORDER BY a.id, k.session_id
                        """)
                .param(agencyId)
                .query(rs -> {
                    if (artists.isEmpty() || artists.getLast().id() != rs.getLong(1))
                        artists.add(new Artist(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getString(4), new ArrayList<>()));
                    long session = rs.getLong(5);
                    if (!rs.wasNull()) artists.getLast().skills().add(new Skill(session, ranks.rankOf(rs.getInt(6))));
                });
        return artists;
    }

    private boolean isTutorial(long agencyId) {
        List<Timestamp> done = jdbc.sql("SELECT tutorial_done_at FROM agency WHERE id = ?").param(agencyId)
                .query((rs, n) -> rs.getTimestamp(1)).list();
        if (done.isEmpty() || done.get(0) != null) return false;
        // Same rule as ProductionService.lockAgency: a cancelled tutorial song does not use up the tutorial.
        return jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ? AND status <> 'CANCELLED'")
                .param(agencyId).query(Long.class).single() == 0;
    }
}
