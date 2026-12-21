package com.musictycoon.auction;

import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Component;

/** D-33, D-34 and D-37. Preview and live bidding share the same persisted artists. */
@Component
class AuctionPool {
    private final JdbcClient jdbc;
    private final GameConfig config;

    AuctionPool(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    void createLots(long roundId) {
        List<Long> sessions = new ArrayList<>(jdbc.sql("SELECT id FROM `session`").query(Long.class).list());
        if (sessions.size() != 6) throw new IllegalStateException("Auction requires six sessions");
        ArtistRanks ranks = ArtistRanks.load(config);
        record Candidate(String name, String session) {}
        for (Candidate candidate : List.of(new Candidate("반박", "VOCAL"), new Candidate("강다온", "BASS"))) {
            long main = jdbc.sql("SELECT id FROM session WHERE code = ?").param(candidate.session()).query(Long.class).single();
            long price = config.getLong("auction.start.S");
            long artistId = createArtist(candidate.name(), "S", main, sessions, ranks);
            jdbc.sql("""
                            INSERT INTO auction_lot (round_id, artist_id, main_session_id, start_price, current_price)
                            VALUES (?, ?, ?, ?, ?)
                            """).params(roundId, artistId, main, price, price).update();
        }
    }

    private long createArtist(String name, String grade, long main, List<Long> sessions, ArtistRanks ranks) {
        var key = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO artist (name, origin, potential_grade) VALUES (?, 'AUCTION', ?)")
                .params(name, grade).update(key);
        long id = key.getKey().longValue();

        // The primary session can reach expert. Randomize the five remaining hidden caps independently.
        List<Long> other = new ArrayList<>(sessions);
        other.remove(Long.valueOf(main));
        Collections.shuffle(other);
        List<Integer> caps = switch (grade) {
            case "S" -> List.of(3, 3, 2, 2, 2);
            case "A" -> List.of(3, 2, 2, 1, 1);
            case "B" -> List.of(2, 2, 1, 1, 1);
            default -> throw new IllegalArgumentException("Unsupported auction grade");
        };
        int exp = grade.equals("S") ? ranks.skilled() : ranks.practical();
        jdbc.sql("""
                        INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank)
                        VALUES (?, ?, ?, 3), (?, ?, 0, ?), (?, ?, 0, ?), (?, ?, 0, ?), (?, ?, 0, ?), (?, ?, 0, ?)
                        """).params(id, main, exp, id, other.get(0), caps.get(0), id, other.get(1), caps.get(1),
                        id, other.get(2), caps.get(2), id, other.get(3), caps.get(3), id, other.get(4), caps.get(4))
                .update();
        return id;
    }
}
