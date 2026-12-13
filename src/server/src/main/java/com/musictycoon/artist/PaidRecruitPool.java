package com.musictycoon.artist;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Collections;
import java.util.HashSet;
import java.util.List;
import java.util.Set;
import java.util.concurrent.ThreadLocalRandom;

import com.musictycoon.artist.FirstRecruitService.Skill;
import com.musictycoon.artist.PaidRecruitService.Agency;
import com.musictycoon.artist.PaidRecruitService.Batch;
import com.musictycoon.artist.PaidRecruitService.Item;
import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Component;

/** D-32 and D-33. Called only in the transaction holding this agency's lock. */
@Component
class PaidRecruitPool {
    private record Profile(String name, String main) {}

    // Prefer artists with confirmed artwork, then fill the remaining slots with temporary profiles.
    private static final List<Profile> FEATURED = List.of(
            new Profile("세이지", "PIANO"), new Profile("플럼", "DRUM"), new Profile("네이비", "STRINGS"));
    private static final List<Profile> RESERVES = List.of(
            new Profile("루미", "SYNTH_PAD"), new Profile("모리", "BASS"), new Profile("라온", "VOCAL"),
            new Profile("소율", "PIANO"), new Profile("하진", "DRUM"), new Profile("유리", "STRINGS"),
            new Profile("다온", "SYNTH_PAD"), new Profile("주원", "BASS"), new Profile("겨울", "VOCAL"),
            new Profile("이솔", "PIANO"), new Profile("여름", "DRUM"), new Profile("은재", "STRINGS"),
            new Profile("지안", "SYNTH_PAD"), new Profile("수현", "BASS"), new Profile("연우", "VOCAL"));
    private static final List<String> SESSIONS = List.of("VOCAL", "PIANO", "STRINGS", "DRUM", "SYNTH_PAD", "BASS");
    private static final int SIZE = 3;

    private final JdbcClient jdbc;
    private final GameConfig config;

    PaidRecruitPool(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    Batch replace(Agency agency, Batch previous, Instant now) {
        Set<String> excluded = new HashSet<>();
        agency.roster().forEach(m -> excluded.add(m.name()));
        if (previous != null) {
            excluded.addAll(jdbc.sql("""
                            SELECT a.name FROM recruit_candidate c JOIN artist a ON a.id = c.artist_id
                            WHERE c.agency_id = ? AND c.board_id = ?
                            """).params(agency.id(), previous.id()).query(String.class).list());
            clearUnsigned(agency.id(), previous.id());
        }

        List<Profile> available = new ArrayList<>(FEATURED);
        List<Profile> reserves = new ArrayList<>(RESERVES);
        Collections.shuffle(reserves);
        available.addAll(reserves);
        List<Profile> lineup = available.stream().filter(p -> !excluded.contains(p.name())).limit(SIZE).toList();
        if (lineup.size() < SIZE) throw new IllegalStateException("Not enough recruit profiles");

        int bLevel = config.getInt("artist.recruit.b.level");
        int bSlot = agency.level() >= bLevel ? ThreadLocalRandom.current().nextInt(SIZE) : -1;
        Instant expiresAt = now.plus(config.getInt("artist.recruit.minutes"), ChronoUnit.MINUTES);
        long boardId = 0;
        for (int i = 0; i < SIZE; i++) {
            boolean higher = i == bSlot;
            String grade = higher ? "B" : "C";
            long artistId = createArtist(lineup.get(i), grade);
            // The first new artist ID is unique and strictly increasing between rotations in this agency.
            if (i == 0) boardId = artistId;
            jdbc.sql("""
                            INSERT INTO recruit_candidate (agency_id, artist_id, cost, required_level, board_id, expires_at)
                            VALUES (?, ?, ?, ?, ?, ?)
                            """).params(agency.id(), artistId, price(grade, agency.roster().size()),
                            higher ? bLevel : 1, boardId, Timestamp.from(expiresAt)).update();
        }
        return new Batch(boardId, expiresAt);
    }

    private long createArtist(Profile profile, String grade) {
        var key = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO artist (name, origin, potential_grade) VALUES (?, 'RECRUIT', ?)")
                .params(profile.name(), grade).update(key);
        long artistId = key.getKey().longValue();

        boolean higher = grade.equals("B");
        List<String> secondary = new ArrayList<>(SESSIONS);
        secondary.remove(profile.main());
        Collections.shuffle(secondary);
        int mainExp = config.getInt(higher ? "artist.recruit.b.exp" : "artist.recruit.c.exp");
        int skills = jdbc.sql("""
                        INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank)
                        SELECT :id, id, IF(code = :main, :exp, 0),
                            CASE WHEN code = :main THEN :mainLimit
                                 WHEN :higher AND code IN (:secondary) THEN 2 ELSE 1 END
                        FROM session WHERE code IN (:sessions)
                        """).param("id", artistId).param("main", profile.main()).param("exp", mainExp)
                .param("mainLimit", higher ? 3 : 2).param("higher", higher)
                .param("secondary", secondary.subList(0, 2)).param("sessions", SESSIONS).update();
        if (skills != SESSIONS.size()) throw new IllegalStateException("Missing recruit sessions");
        return artistId;
    }

    /** Only untouched, unowned offers are disposable. Contracts and first-recruit rolls stay intact. */
    private void clearUnsigned(long agencyId, long boardId) {
        List<Long> ids = jdbc.sql("""
                        SELECT a.id FROM recruit_candidate c JOIN artist a ON a.id = c.artist_id
                        WHERE c.agency_id = ? AND c.board_id = ? AND c.status = 'OPEN'
                            AND a.owner_agency_id IS NULL FOR UPDATE
                        """).params(agencyId, boardId).query(Long.class).list();
        if (ids.isEmpty()) return;
        jdbc.sql("DELETE FROM recruit_candidate WHERE artist_id IN (:ids)").param("ids", ids).update();
        jdbc.sql("DELETE FROM artist_skill WHERE artist_id IN (:ids)").param("ids", ids).update();
        jdbc.sql("DELETE FROM artist WHERE id IN (:ids) AND owner_agency_id IS NULL").param("ids", ids).update();
    }

    /** The first price is for the second member. An already full roster displays the highest tier. */
    int price(String grade, int owned) {
        String key = switch (grade) {
            case "C" -> "artist.recruit.c.cost";
            case "B" -> "artist.recruit.b.cost";
            default -> throw new IllegalStateException("Unsupported recruit grade");
        };
        int[] prices = PaidRecruitService.values(config.get(key));
        return prices[Math.clamp(owned - 1, 0, prices.length - 1)];
    }

    List<Item> items(Agency agency, Batch batch) {
        // Keep the legacy read-only hub query in sync too. Signed cards retain their original prices.
        jdbc.sql("""
                        UPDATE recruit_candidate c JOIN artist a ON c.artist_id = a.id
                        SET c.cost = CASE a.potential_grade WHEN 'C' THEN ? WHEN 'B' THEN ? ELSE c.cost END
                        WHERE c.agency_id = ? AND c.board_id = ? AND c.status = 'OPEN'
                        """).params(price("C", agency.roster().size()), price("B", agency.roster().size()),
                        agency.id(), batch.id()).update();

        int[] rankExp = PaidRecruitService.values(config.get("artist.rank.exp"));
        List<Item> result = new ArrayList<>();
        jdbc.sql("""
                        SELECT c.id, a.id, a.name, a.potential_grade, c.required_level, c.cost,
                               c.status = 'RECRUITED', s.code, s.name, sk.exp
                        FROM recruit_candidate c JOIN artist a ON a.id = c.artist_id
                        JOIN artist_skill sk ON sk.artist_id = a.id JOIN session s ON s.id = sk.session_id
                        WHERE c.agency_id = ? AND c.board_id = ? AND c.status IN ('OPEN', 'RECRUITED')
                        ORDER BY c.id, s.id
                        """).params(agency.id(), batch.id()).query(r -> {
                    if (result.isEmpty() || result.getLast().id() != r.getLong(1)) {
                        result.add(new Item(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4),
                                r.getInt(5), r.getInt(6), r.getBoolean(7), new ArrayList<>()));
                    }
                    int exp = r.getInt(10), rank = 0;
                    while (rank + 1 < rankExp.length && exp >= rankExp[rank + 1]) rank++;
                    result.getLast().skills().add(new Skill(r.getString(8), r.getString(9), exp, rank));
                });
        return result;
    }
}
