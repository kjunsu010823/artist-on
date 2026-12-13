package com.musictycoon.artist;

import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

@Service
class JdbcArtistGrowth implements ArtistGrowth {
    private final JdbcClient jdbc;
    private final GameConfig config;

    JdbcArtistGrowth(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    @Override
    public int rankOf(long artistId, long sessionId) {
        int exp = jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                .params(artistId, sessionId).query(Integer.class).optional().orElse(0);
        return ArtistRanks.load(config).rankOf(exp);
    }

    @Override
    public void addExp(long artistId, long sessionId, int exp) {
        if (exp < 0) throw new IllegalArgumentException("Artist experience gain cannot be negative");
        if (exp == 0) return;
        ArtistRanks ranks = ArtistRanks.load(config);
        // Apply the cap to the current row atomically. Lowering a cutoff never takes earned XP away.
        jdbc.sql("""
                        UPDATE artist_skill s JOIN artist a ON a.id = s.artist_id
                        SET s.exp = GREATEST(s.exp, LEAST(s.exp + ?, CASE s.limit_rank
                            WHEN 0 THEN ? WHEN 1 THEN ? WHEN 2 THEN ? ELSE ? END))
                        WHERE s.artist_id = ? AND s.session_id = ?
                            AND a.owner_agency_id IS NOT NULL AND a.status <> 'DISCARDED'
                        """).params((long) exp, ranks.practical() - 1, ranks.skilled() - 1, ranks.expert() - 1,
                        Integer.MAX_VALUE, artistId, sessionId).update();
    }
}
