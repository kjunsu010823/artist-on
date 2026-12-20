package com.musictycoon.production;

import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/**
 * Read-only advice for the AI manager (FR-021): the best lineup for one genre and the latest release results.
 * Every number comes from the same rules the release uses (ProductionRules, agency multiplier, streak penalty), so
 * what the AI says matches what the player would get if they released now.
 */
@Service
public class ProductionAdvice {
    static final int PARTS = 4;

    /** rank: 0 입문 · 1 실무 · 2 숙련 · 3 전문 (the AI service adds the names). */
    public record Pick(long sessionId, String session, long artistId, String artistName, int rank) {}

    public record Gap(int score, long revenue) {}

    public record Lineup(List<Pick> slots, int score, long revenue, int streakPenaltyPercent, long cost, boolean passes,
                         Gap shortBy) {}

    public record IfAllFree(List<Pick> slots, int score, long revenue, boolean passes, List<String> busyArtists) {}

    /** allUnlocked: every song of this genre is unlocked; the target is the flagship again and passes means nothing new. */
    public record Advice(long genreId, String genreName, String songTitle, int unlockOrder, boolean flagship,
                         boolean allUnlocked, int requiredScore, long requiredRevenue, BigDecimal agencyMultiplier,
                         Lineup now, IfAllFree ifAllFree) {}

    public record Release(long id, String genreName, String songTitle, int filledSessions, int score, long revenue,
                          int streakPenaltyPercent, boolean unlockPassed, Instant releasedAt) {}

    /** best score, and for each part the index of the member placed there (-1 = empty). */
    record Assignment(int score, int[] memberOfPart) {}

    private record Session(long id, String name, int part) {}

    private record Member(long id, String name, boolean free, int[] ranks) {}

    private record Target(String title, int unlockOrder, boolean flagship, int score, long revenue, boolean allUnlocked) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final ProductionRules rules;
    private final AgencyGrowth agencyGrowth;

    ProductionAdvice(JdbcClient jdbc, GameClock clock, GameConfig config, ProductionRules rules, AgencyGrowth agencyGrowth) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.rules = rules;
        this.agencyGrowth = agencyGrowth;
    }

    public Advice advise(long agencyId, long genreId) {
        String genreName = jdbc.sql("SELECT name FROM genre WHERE id = ? AND released = TRUE").param(genreId)
                .query(String.class).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "GENRE_UNAVAILABLE", "고를 수 없는 장르입니다."));
        List<Session> sessions = jdbc.sql("""
                        SELECT s.id, s.name, gs.slot_order FROM genre_session gs JOIN session s ON s.id = gs.session_id
                        WHERE gs.genre_id = ? ORDER BY gs.slot_order
                        """).param(genreId)
                .query((r, n) -> new Session(r.getLong(1), r.getString(2), r.getInt(3))).list();
        List<Member> members = members(agencyId, sessions);
        Target target = target(agencyId, genreId);

        BigDecimal multiplier = agencyGrowth.revenueMultiplier(agencyId);
        Instant now = clock.now();
        long recent = jdbc.sql("SELECT COUNT(*) FROM `release` WHERE agency_id = ? AND genre_id = ? AND released_at > ?")
                .params(agencyId, genreId, Timestamp.from(now.minus(rules.streakWindow())))
                .query(Long.class).single();
        BigDecimal penalty = rules.streakPenalty(recent);
        int penaltyPercent = penalty.movePointRight(2).intValue();

        List<Member> free = members.stream().filter(Member::free).toList();
        List<Pick> nowSlots = picks(free, sessions);
        int nowScore = rules.score(nowSlots.stream().map(Pick::rank).toList());
        long nowRevenue = rules.revenue(nowScore, multiplier, penalty);
        boolean nowPasses = passes(nowSlots.size(), nowScore, nowRevenue, target);
        Gap gap = new Gap(Math.max(0, target.score() - nowScore), Math.max(0, target.revenue() - nowRevenue));
        long cost = nowSlots.isEmpty() ? 0 : rules.cost(nowSlots.size());

        List<Pick> allSlots = picks(members, sessions);
        int allScore = rules.score(allSlots.stream().map(Pick::rank).toList());
        long allRevenue = rules.revenue(allScore, multiplier, penalty);
        List<String> busy = members.stream().filter(m -> !m.free()).map(Member::name).toList();

        return new Advice(genreId, genreName, target.title(), target.unlockOrder(), target.flagship(), target.allUnlocked(),
                target.score(), target.revenue(), multiplier,
                new Lineup(nowSlots, nowScore, nowRevenue, penaltyPercent, cost, nowPasses, gap),
                new IfAllFree(allSlots, allScore, allRevenue, passes(allSlots.size(), allScore, allRevenue, target), busy));
    }

    public List<Release> recent(long agencyId, int limit) {
        return jdbc.sql("""
                        SELECT r.id, g.name, s.title, r.filled_sessions, r.score, r.revenue, r.streak_penalty_percent,
                               r.unlock_passed, r.released_at
                        FROM `release` r JOIN genre g ON g.id = r.genre_id
                        JOIN production p ON p.id = r.production_id JOIN song s ON s.id = p.target_song_id
                        WHERE r.agency_id = ? ORDER BY r.released_at DESC, r.id DESC LIMIT ?
                        """).params(agencyId, Math.max(1, Math.min(limit, 10)))
                .query((r, n) -> new Release(r.getLong(1), r.getString(2), r.getString(3), r.getInt(4), r.getInt(5),
                        r.getLong(6), r.getInt(7), r.getBoolean(8), r.getTimestamp(9).toInstant()))
                .list();
    }

    private static boolean passes(int parts, int score, long revenue, Target target) {
        return !target.allUnlocked() && parts == PARTS && score >= target.score() && revenue >= target.revenue();
    }

    private List<Member> members(long agencyId, List<Session> sessions) {
        ArtistRanks ranks = ArtistRanks.load(config);
        Map<Long, Member> members = new LinkedHashMap<>();
        jdbc.sql("""
                        SELECT a.id, a.name, a.status FROM artist a
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED' ORDER BY a.id
                        """).param(agencyId)
                .query(r -> {
                    members.put(r.getLong(1), new Member(r.getLong(1), r.getString(2), "IDLE".equals(r.getString(3)),
                            new int[sessions.size()]));
                });
        if (members.isEmpty()) return List.of();
        Map<Long, Integer> partOf = new LinkedHashMap<>();
        for (int i = 0; i < sessions.size(); i++) partOf.put(sessions.get(i).id(), i);
        jdbc.sql("""
                        SELECT sk.artist_id, sk.session_id, sk.exp FROM artist_skill sk JOIN artist a ON a.id = sk.artist_id
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED'
                        """).param(agencyId)
                .query(r -> {
                    Member m = members.get(r.getLong(1));
                    Integer part = partOf.get(r.getLong(2));
                    if (m != null && part != null) m.ranks()[part] = ranks.rankOf(r.getInt(3));
                });
        return List.copyOf(members.values());
    }

    private List<Pick> picks(List<Member> members, List<Session> sessions) {
        List<Integer> bonus = rules.rankBonus();
        int base = rules.scoreBase();
        List<int[]> scores = new ArrayList<>();
        for (Member m : members) {
            int[] s = new int[sessions.size()];
            for (int p = 0; p < s.length; p++) s[p] = base + bonus.get(m.ranks()[p]);
            scores.add(s);
        }
        Assignment best = assign(scores, sessions.size());
        List<Pick> picks = new ArrayList<>();
        for (int p = 0; p < sessions.size(); p++) {
            int i = best.memberOfPart()[p];
            if (i < 0) continue;
            Member m = members.get(i);
            Session s = sessions.get(p);
            picks.add(new Pick(s.id(), s.name(), m.id(), m.name(), m.ranks()[p]));
        }
        return picks;
    }

    /**
     * Exact best assignment: one member per part, each member at most once. DP over members with a bitmask of
     * filled parts (2^parts states), remembering the choice so the lineup can be read back. Every part score is
     * positive, so the best result fills as many parts as there are members.
     */
    static Assignment assign(List<int[]> members, int parts) {
        int states = 1 << parts;
        int n = members.size();
        int[][] best = new int[n + 1][states];
        int[][] choice = new int[n + 1][states]; // part given to member i-1, or -1 for none
        for (int[] row : best) Arrays.fill(row, Integer.MIN_VALUE);
        best[0][0] = 0;
        for (int i = 1; i <= n; i++) {
            int[] member = members.get(i - 1);
            for (int mask = 0; mask < states; mask++) {
                if (best[i - 1][mask] == Integer.MIN_VALUE) continue;
                if (best[i - 1][mask] > best[i][mask]) {
                    best[i][mask] = best[i - 1][mask];
                    choice[i][mask] = -1;
                }
                for (int part = 0; part < parts; part++) {
                    if ((mask & 1 << part) != 0) continue;
                    int next = mask | 1 << part;
                    int value = best[i - 1][mask] + member[part];
                    if (value > best[i][next]) {
                        best[i][next] = value;
                        choice[i][next] = part;
                    }
                }
            }
        }
        int bestMask = 0;
        for (int mask = 0; mask < states; mask++) if (best[n][mask] > best[n][bestMask]) bestMask = mask;
        int[] memberOfPart = new int[parts];
        Arrays.fill(memberOfPart, -1);
        int mask = bestMask;
        for (int i = n; i >= 1; i--) {
            int part = choice[i][mask];
            if (part >= 0) {
                memberOfPart[part] = i - 1;
                mask &= ~(1 << part);
            }
        }
        return new Assignment(best[n][bestMask], memberOfPart);
    }

    private Target target(long agencyId, long genreId) {
        record Song(String title, int order, boolean flagship, int score, long revenue) {}
        var next = jdbc.sql("""
                        SELECT s.title, s.unlock_order, s.is_flagship, s.required_score, s.required_revenue FROM song s
                        WHERE s.genre_id = ? AND NOT EXISTS (
                            SELECT 1 FROM unlocked_song u WHERE u.agency_id = ? AND u.song_id = s.id)
                        ORDER BY s.unlock_order LIMIT 1
                        """).params(genreId, agencyId)
                .query((r, n) -> new Song(r.getString(1), r.getInt(2), r.getBoolean(3), r.getInt(4), r.getLong(5)))
                .optional();
        if (next.isPresent()) {
            Song s = next.get();
            return new Target(s.title(), s.order(), s.flagship(), s.score(), s.revenue(), false);
        }
        Song s = jdbc.sql("""
                        SELECT title, unlock_order, is_flagship, required_score, required_revenue FROM song
                        WHERE genre_id = ? ORDER BY is_flagship DESC, unlock_order DESC LIMIT 1
                        """).param(genreId)
                .query((r, n) -> new Song(r.getString(1), r.getInt(2), r.getBoolean(3), r.getInt(4), r.getLong(5)))
                .single();
        return new Target(s.title(), s.order(), s.flagship(), s.score(), s.revenue(), true);
    }
}
