package com.musictycoon.production;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Optional;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

@Repository
class JdbcProductionQuery implements ProductionQuery {
    private static final int PARTS = 4;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final ProductionRules rules;
    private final AgencyGrowth agencyGrowth;

    JdbcProductionQuery(JdbcClient jdbc, GameClock clock, GameConfig config, ProductionRules rules,
                        AgencyGrowth agencyGrowth) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.rules = rules;
        this.agencyGrowth = agencyGrowth;
    }

    @Override
    public long countBoothUse(long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ? AND status = 'IN_PROGRESS'")
                .param(agencyId)
                .query(Long.class)
                .single();
    }

    @Override
    public Optional<Active> active(long agencyId) {
        return jdbc.sql("""
                        SELECT g.name, IF(u.song_id IS NULL, s.unlock_order, 0), p.started_at, p.ends_at, p.status,
                               (SELECT COUNT(*) FROM production_slot ps WHERE ps.production_id = p.id)
                        FROM production p JOIN genre g ON g.id = p.genre_id JOIN song s ON s.id = p.target_song_id
                        LEFT JOIN unlocked_song u ON u.agency_id = p.agency_id AND u.song_id = s.id
                        WHERE p.agency_id = ? AND p.status IN ('IN_PROGRESS', 'DONE')
                        """)
                .param(agencyId)
                .query((rs, n) -> {
                    var endsAt = rs.getTimestamp(4).toInstant();
                    boolean done = "DONE".equals(rs.getString(5)) || !endsAt.isAfter(clock.now());
                    return new Active(rs.getString(1), rs.getInt(2), rs.getInt(6), rs.getTimestamp(3).toInstant(),
                            endsAt, done);
                }).optional();
    }

    @Override
    public boolean hasReleased(long agencyId) {
        return jdbc.sql("SELECT EXISTS(SELECT 1 FROM `release` WHERE agency_id = ?)")
                .param(agencyId).query(Boolean.class).single();
    }

    @Override
    public Optional<Challenge> nextChallenge(long agencyId) {
        record Song(long genreId, String genreName, int order, int score, long revenue) {}
        List<Song> locked = jdbc.sql("""
                        SELECT g.id, g.name, s.unlock_order, s.required_score, s.required_revenue
                        FROM song s JOIN genre g ON g.id = s.genre_id AND g.released = TRUE
                        WHERE NOT EXISTS (SELECT 1 FROM unlocked_song u WHERE u.agency_id = ? AND u.song_id = s.id)
                        ORDER BY s.unlock_order, g.sort_order, g.id
                        """)
                .param(agencyId)
                .query((rs, n) -> new Song(rs.getLong(1), rs.getString(2), rs.getInt(3), rs.getInt(4), rs.getLong(5)))
                .list();
        if (locked.isEmpty()) return Optional.empty();

        // The genre that is further behind comes first; between equals, the one this band already plays better.
        Map<Long, Integer> best = bestScores(agencyId);
        Song next = locked.get(0);
        for (Song song : locked)
            if (song.order() == next.order()
                    && best.getOrDefault(song.genreId(), 0) > best.getOrDefault(next.genreId(), 0)) next = song;

        BigDecimal perPoint = agencyGrowth.revenueMultiplier(agencyId)
                .multiply(BigDecimal.valueOf(rules.revenuePerPoint()));
        int forRevenue = BigDecimal.valueOf(next.revenue()).divide(perPoint, 0, RoundingMode.CEILING).intValueExact();
        int top = rules.score(Collections.nCopies(PARTS, rules.rankBonus().size() - 1));
        return Optional.of(new Challenge(next.genreName(), next.order(), best.getOrDefault(next.genreId(), 0),
                Math.max(next.score(), forRevenue), top, rules.cost(PARTS)));
    }

    /** One member per part. Four parts and a small roster keep the exact assignment cheap. */
    private Map<Long, Integer> bestScores(long agencyId) {
        record Skill(long genreId, long artistId, int part, int exp) {}
        ArtistRanks ranks = ArtistRanks.load(config);
        List<Integer> bonus = rules.rankBonus();
        int base = rules.scoreBase();
        Map<Long, Map<Long, int[]>> genres = new HashMap<>();
        for (Skill skill : jdbc.sql("""
                        SELECT gs.genre_id, a.id, gs.slot_order, COALESCE(sk.exp, 0)
                        FROM artist a JOIN genre g ON g.released = TRUE JOIN genre_session gs ON gs.genre_id = g.id
                        LEFT JOIN artist_skill sk ON sk.artist_id = a.id AND sk.session_id = gs.session_id
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED'
                        """)
                .param(agencyId)
                .query((rs, n) -> new Skill(rs.getLong(1), rs.getLong(2), rs.getInt(3), rs.getInt(4))).list())
            genres.computeIfAbsent(skill.genreId(), g -> new HashMap<>())
                    .computeIfAbsent(skill.artistId(), a -> new int[PARTS])[skill.part() - 1] =
                    base + bonus.get(ranks.rankOf(skill.exp()));

        Map<Long, Integer> scores = new HashMap<>();
        genres.forEach((genre, members) -> scores.put(genre, assign(new ArrayList<>(members.values()))));
        return scores;
    }

    private static int assign(List<int[]> members) {
        int[] best = new int[1 << PARTS];
        for (int[] member : members) {
            int[] before = best.clone();
            for (int filled = 0; filled < best.length; filled++)
                for (int part = 0; part < PARTS; part++)
                    if ((filled & 1 << part) == 0)
                        best[filled | 1 << part] = Math.max(best[filled | 1 << part], before[filled] + member[part]);
        }
        return Arrays.stream(best).max().orElse(0);
    }
}
