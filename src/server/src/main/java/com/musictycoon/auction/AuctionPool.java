package com.musictycoon.auction;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.ThreadLocalRandom;

import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Component;

/** D-33, D-34 and D-37. Preview and live bidding share the same persisted artists. */
@Component
class AuctionPool {
    // Temporary profiles, including the three names from SCR-005.
    private static final List<String> NAMES = List.of(
            "류세아", "남도윤", "예서린", "김다율", "차은호", "최이현", "민서하", "문라희",
            "송준서", "진유나", "유시안", "강태오", "임나래", "신정우", "서이안", "윤가을");
    private final JdbcClient jdbc;
    private final GameConfig config;

    AuctionPool(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    void createLots(long roundId) {
        List<Long> sessions = new ArrayList<>(jdbc.sql("SELECT id FROM `session`").query(Long.class).list());
        if (sessions.size() != 6) throw new IllegalStateException("Auction requires six sessions");
        List<String> names = new ArrayList<>(NAMES);
        Collections.shuffle(sessions);
        Collections.shuffle(names);
        long vocal = jdbc.sql("SELECT id FROM session WHERE code = 'VOCAL'").query(Long.class).single();
        int[] weights = Arrays.stream(config.get("auction.grade.weights").split(",", -1))
                .map(String::trim).mapToInt(Integer::parseInt).toArray();
        if (weights.length != 3 || Arrays.stream(weights).anyMatch(w -> w < 0) || Arrays.stream(weights).sum() != 100)
            throw new IllegalStateException("Invalid auction grade weights");
        ArtistRanks ranks = ArtistRanks.load(config);
        for (int i = 0; i < 3; i++) {
            int roll = ThreadLocalRandom.current().nextInt(100);
            String grade = roll < weights[0] ? "S" : roll < weights[0] + weights[1] ? "A" : "B";
            long price = config.getLong("auction.start." + grade);
            // Feature the guest vocalist when the first slot rolls S. Keep three distinct sessions.
            if (i == 0 && grade.equals("S")) Collections.swap(sessions, 0, sessions.indexOf(vocal));
            String name = grade.equals("S") && sessions.get(i) == vocal ? "반박" : names.get(i);
            long artistId = createArtist(name, grade, sessions.get(i), sessions, ranks);
            jdbc.sql("""
                            INSERT INTO auction_lot (round_id, artist_id, main_session_id, start_price, current_price)
                            VALUES (?, ?, ?, ?, ?)
                            """).params(roundId, artistId, sessions.get(i), price, price).update();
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
