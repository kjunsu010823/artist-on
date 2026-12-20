package com.musictycoon.production;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.LinkedHashMap;
import java.util.Map;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

/** FR-021 server side: advice equals the real release (T-S02) and the stored streak penalty (T-S08). */
class ProductionAdviceTest extends IntegrationTest {

    @Test
    void recommendedLineupReleasesWithExactlyThePredictedScoreAndRevenue() {
        Player p = newPlayer(5000);
        finishTutorial(p);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 480, "PIANO", 120));
        long piano = createArtist(p.agencyId(), Map.of("PIANO", 480, "VOCAL", 120));
        long strings = createArtist(p.agencyId(), Map.of("STRINGS", 120));
        long drum = createArtist(p.agencyId(), Map.of("DRUM", 1200));
        createArtist(p.agencyId(), Map.of());

        for (int round = 0; round < 3; round++) { // the third round already carries a 20% streak penalty
            JsonNode advice = get("/api/v1/productions/advice?genreId=" + genreId("BALLAD"), p.token()).body();
            JsonNode now = advice.get("now");
            assertThat(now.get("slots")).hasSize(4);
            assertThat(now.get("streakPenaltyPercent").asInt()).isEqualTo(round * 10);

            Map<Long, Long> slots = new LinkedHashMap<>();
            now.get("slots").forEach(s -> slots.put(s.get("sessionId").asLong(), s.get("artistId").asLong()));
            long id = startAndFinish(p, "BALLAD", slots, Duration.ofMinutes(6));
            JsonNode released = post("/api/v1/productions/" + id + "/release", p.token(), null).body();
            assertThat(released.get("score").asInt()).isEqualTo(now.get("score").asInt());
            assertThat(released.get("revenue").asLong()).isEqualTo(now.get("revenue").asLong());
        }
        assertThat(java.util.List.of(vocal, piano, strings, drum)).isNotEmpty();
    }

    @Test
    void busyMembersAreLeftOutOfNowButCountedInIfAllFree() {
        Player p = newPlayer(5000);
        finishTutorial(p);
        long star = createArtist(p.agencyId(), Map.of("VOCAL", 1200));
        createArtist(p.agencyId(), Map.of("VOCAL", 0));
        jdbc.sql("UPDATE artist SET status = 'TRAINING' WHERE id = ?").param(star).update();

        JsonNode advice = get("/api/v1/productions/advice?genreId=" + genreId("BALLAD"), p.token()).body();
        assertThat(advice.get("now").get("score").asInt()).isEqualTo(15);
        assertThat(advice.get("ifAllFree").get("score").asInt()).isEqualTo(25 + 15);
        assertThat(advice.get("ifAllFree").get("busyArtists").get(0).asString()).startsWith("아티스트");
        assertThat(advice.get("now").get("passes").asBoolean()).isFalse();
    }

    @Test
    void unknownGenreIsNotFound() {
        Player p = newPlayer(600);
        assertThat(get("/api/v1/productions/advice?genreId=999", p.token()).code()).isEqualTo("GENRE_UNAVAILABLE");
    }

    @Test
    void releasesKeepTheStreakPenaltyThatApplied() {
        Player p = newPlayer(5000);
        finishTutorial(p);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        for (int i = 0; i < 5; i++) {
            long id = startAndFinish(p, "BALLAD", Map.of(sessionId("VOCAL"), vocal), Duration.ofMinutes(3));
            post("/api/v1/productions/" + id + "/release", p.token(), null);
        }
        JsonNode items = get("/api/v1/productions/releases?limit=5", p.token()).body().get("items");
        assertThat(items).hasSize(5);
        int[] newestFirst = new int[5];
        for (int i = 0; i < 5; i++) newestFirst[i] = items.get(i).get("streakPenaltyPercent").asInt();
        assertThat(newestFirst).containsExactly(30, 30, 20, 10, 0);
        assertThat(items.get(0).get("songTitle").asString()).isNotBlank();

        // The backfill in V20261220_1000 computes the same values from released_at for rows saved before the column.
        jdbc.sql("UPDATE `release` SET streak_penalty_percent = 0 WHERE agency_id = ?").param(p.agencyId()).update();
        jdbc.sql("""
                UPDATE `release` r
                JOIN (
                    SELECT r1.id,
                           LEAST(COUNT(r2.id) * CAST((SELECT `value` FROM game_config WHERE `key` = 'streak.step') AS DECIMAL(6, 4)),
                                 CAST((SELECT `value` FROM game_config WHERE `key` = 'streak.max') AS DECIMAL(6, 4))) * 100 AS pct
                    FROM `release` r1
                    LEFT JOIN `release` r2
                           ON r2.agency_id = r1.agency_id AND r2.genre_id = r1.genre_id
                          AND (r2.released_at < r1.released_at OR (r2.released_at = r1.released_at AND r2.id < r1.id))
                          AND r2.released_at > r1.released_at - INTERVAL CAST((SELECT `value` FROM game_config
                                                                WHERE `key` = 'streak.window.minutes') AS UNSIGNED) MINUTE
                    WHERE r1.agency_id = ?
                    GROUP BY r1.id
                ) x ON x.id = r.id
                SET r.streak_penalty_percent = ROUND(x.pct)
                """).param(p.agencyId()).update();
        JsonNode again = get("/api/v1/productions/releases?limit=5", p.token()).body().get("items");
        for (int i = 0; i < 5; i++) assertThat(again.get(i).get("streakPenaltyPercent").asInt()).isEqualTo(newestFirst[i]);
    }

    private void finishTutorial(Player p) {
        jdbc.sql("UPDATE agency SET tutorial_done_at = CURRENT_TIMESTAMP WHERE id = ?").param(p.agencyId()).update();
    }

    private long startAndFinish(Player p, String genre, Map<Long, Long> slots, Duration wait) {
        StringBuilder json = new StringBuilder("{\"genreId\":" + genreId(genre) + ",\"slots\":[");
        slots.forEach((session, artist) -> json.append("{\"sessionId\":").append(session)
                .append(",\"artistId\":").append(artist).append("},"));
        json.setLength(json.length() - 1);
        Reply started = post("/api/v1/productions", p.token(), json.append("]}").toString());
        assertThat(started.status()).as(String.valueOf(started.body())).isEqualTo(201);
        clock.advance(wait);
        return started.body().get("productionId").asLong();
    }
}
