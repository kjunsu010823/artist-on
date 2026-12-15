package com.musictycoon.artist;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Supplier;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

class TrainingTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/trainings";
    @Autowired TrainingCompletionJob job;

    @Test
    void onlyOwnSignedArtistsAndRealSkillsCanBeAssigned() {
        assertThat(get(ROOT, null).status()).isEqualTo(401);
        String token = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(get(ROOT, token).code()).isEqualTo("NO_AGENCY");

        Player p = newPlayer(600);
        long foreign = createArtist(createAgency(createUser(), 0), Map.of());
        long discarded = createArtist(p.agencyId(), Map.of());
        jdbc.sql("UPDATE artist SET status = 'DISCARDED' WHERE id = ?").param(discarded).update();
        assertThat(board(p).get("artists").size()).isZero();
        assertThat(start(p, foreign).code()).isEqualTo("ARTIST_NOT_OWNED");
        assertThat(start(p, discarded).code()).isEqualTo("ARTIST_NOT_OWNED");

        long artist = createArtist(p.agencyId(), Map.of());
        assertThat(post(ROOT, p.token(), "{}").code()).isEqualTo("INVALID_REQUEST");
        assertThat(enroll(p, artist, Long.MAX_VALUE, 50).code()).isEqualTo("TRAINING_SESSION_INVALID");
        assertThat(enroll(p, artist, sessionId("VOCAL"), 49).code()).isEqualTo("TRAINING_PRICE_CHANGED");
        assertThat(board(p).get("active").size()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(600);
        assertThat(charges(p)).isZero();
    }

    @Test
    void oneTrainingChargesOnceAndFinishesAtTheExactDeadlineWithARankNotification() {
        Player p = newPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 40));
        JsonNode before = board(p);
        assertThat(before.get("practiceLevel").asInt()).isEqualTo(1);
        assertThat(before.get("seatCapacity").asInt()).isEqualTo(2);
        assertThat(before.get("durationSeconds").asInt()).isEqualTo(300);
        assertThat(before.get("expGain").asInt()).isEqualTo(80);
        assertThat(before.get("cost").asInt()).isEqualTo(50);
        assertThat(before.get("artists").get(0).get("skills").size()).isEqualTo(6);
        assertThat(before.get("artists").get(0).get("potentialGrade").asString()).isEqualTo("A");
        assertThat(before.get("artists").get(0).get("remainingSeconds").asInt()).isZero();
        assertThat(vocal(before).get("nextRankExp").asInt()).isEqualTo(120);
        assertThat(before.toString()).doesNotContain("limitRank", "limit_rank", "nextRankPossible");

        JsonNode enrolled = ok(start(p, artist));
        assertThat(enrolled.get("balance").asLong()).isEqualTo(550);
        assertThat(enrolled.get("artists").get(0).get("status").asString()).isEqualTo("TRAINING");
        assertThat(enrolled.get("artists").get(0).get("remainingSeconds").asInt()).isEqualTo(300);
        JsonNode active = enrolled.get("active").get(0);
        assertThat(active.get("remainingSeconds").asInt()).isEqualTo(300);
        assertThat(active.get("expGain").asInt()).isEqualTo(80);
        assertThat(active.get("sessionName").asString()).isEqualTo("보컬");
        assertThat(jdbc.sql("""
                        SELECT ref_id FROM currency_ledger WHERE agency_id = ? AND reason = 'TRAINING_COST'
                        AND ref_type = 'training' AND delta = -50 AND balance_after = 550
                        """).param(p.agencyId()).query(Long.class).single()).isEqualTo(active.get("id").asLong());

        clock.advance(Duration.ofSeconds(299));
        Player back = relogin(p);
        JsonNode waiting = board(back);
        assertThat(waiting.get("active").get(0).get("remainingSeconds").asInt()).isEqualTo(1);
        assertThat(waiting.get("artists").get(0).get("remainingSeconds").asInt()).isEqualTo(1);
        assertThat(vocal(waiting).get("exp").asInt()).isEqualTo(40);
        assertThat(waiting.get("recent").size()).isZero();
        clock.advance(Duration.ofSeconds(1));
        JsonNode done = board(back);
        assertThat(done.get("active").size()).isZero();
        assertThat(done.get("artists").get(0).get("status").asString()).isEqualTo("IDLE");
        assertThat(vocal(done).get("exp").asInt()).isEqualTo(120);
        assertThat(vocal(done).get("rank").asInt()).isEqualTo(1);
        JsonNode result = done.get("recent").get(0);
        assertThat(result.get("beforeExp").asInt()).isEqualTo(40);
        assertThat(result.get("afterExp").asInt()).isEqualTo(120);
        assertThat(result.get("beforeRank").asInt()).isZero();
        assertThat(result.get("afterRank").asInt()).isEqualTo(1);
        assertThat(result.get("nextRankPossible").asBoolean()).isTrue();
        assertThat(notices(p)).containsExactly("TRAINING_DONE", "RANK_UP");
        assertThat(board(back)).isEqualTo(done);
        assertThat(charges(p)).isEqualTo(1);
        assertThat(start(back, artist).status()).isEqualTo(200);
    }

    @Test
    void theJobAndTwoDevicesNeverSettleTheSameEnrollmentTwice() throws Exception {
        Player p = newPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of());
        assertThat(start(p, artist).status()).isEqualTo(200);
        clock.advance(Duration.ofMinutes(6));
        List<Reply> readers = race(() -> {
            job.run();
            return get(ROOT, p.token());
        }, () -> get(ROOT, p.token()));
        assertThat(ok(readers.getFirst())).isEqualTo(ok(readers.getLast()));
        job.run();
        assertThat(notices(p)).containsExactly("TRAINING_DONE");
        JsonNode done = board(relogin(p));
        assertThat(done.get("recent").size()).isEqualTo(1);
        assertThat(done.get("recent").get(0).has("nextRankPossible")).isFalse();
        assertThat(vocal(done).get("exp").asInt()).isEqualTo(80);
        assertThat(balance(p.agencyId())).isEqualTo(550);
    }

    @Test
    void duplicateEnrollmentAndCompetitionForTheLastSeatAreSerialized() throws Exception {
        Player p = newPlayer(600);
        long a = createArtist(p.agencyId(), Map.of());
        long b = createArtist(p.agencyId(), Map.of());
        long c = createArtist(p.agencyId(), Map.of());
        List<Reply> same = race(() -> start(p, a), () -> start(p, a));
        assertThat(same).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(same).extracting(Reply::code).contains("ARTIST_BUSY");
        List<Reply> last = race(() -> start(p, b), () -> start(p, c));
        assertThat(last).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(last).extracting(Reply::code).contains("TRAINING_FULL");
        JsonNode full = board(p);
        assertThat(full.get("active").size()).isEqualTo(2);
        assertThat(full.get("artists").valueStream().map(row -> row.get("status").asString()).toList())
                .containsExactlyInAnyOrder("TRAINING", "TRAINING", "IDLE");
        assertThat(charges(p)).isEqualTo(2);
        assertThat(balance(p.agencyId())).isEqualTo(500);
        Player other = newPlayer(600);
        assertThat(start(other, createArtist(other.agencyId(), Map.of())).status()).isEqualTo(200);

        clock.advance(Duration.ofMinutes(5));
        JsonNode again = ok(start(p, a));
        assertThat(again.get("active").size()).isEqualTo(1);
        assertThat(again.get("recent").size()).isEqualTo(2);
        assertThat(again.get("balance").asLong()).isEqualTo(450);
    }

    @Test
    void exhaustedSkillsAreBlockedWithoutRevealingTheHiddenRankOrChargingAgain() {
        Player p = newPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 450));
        jdbc.sql("UPDATE artist_skill SET limit_rank = 1 WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId("VOCAL")).update();
        assertThat(vocal(board(p)).get("capped").asBoolean()).isFalse();
        JsonNode enrolled = ok(start(p, artist));
        assertThat(enrolled.get("active").get(0).get("expGain").asInt()).isEqualTo(80);
        clock.advance(Duration.ofMinutes(5));
        job.run();
        JsonNode done = board(p);
        assertThat(vocal(done).get("capped").asBoolean()).isTrue();
        assertThat(vocal(done).get("exp").asInt()).isEqualTo(479);
        assertThat(done.get("recent").get(0).get("afterExp").asInt()).isEqualTo(479);
        assertThat(done.toString()).doesNotContain("limitRank", "limit_rank", "nextRankPossible");
        assertThat(start(p, artist).code()).isEqualTo("TRAINING_CAPPED");
        assertThat(charges(p)).isEqualTo(1);
        assertThat(notices(p)).containsExactly("TRAINING_DONE");
    }

    @Test
    void offlineTrainingKeepsItsInitialEfficiencyAndOnlyRevealsOneRankAtPromotion() {
        Player p = newPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 30));
        jdbc.sql("UPDATE artist_skill SET limit_rank = 1 WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId("VOCAL")).update();
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'PRACTICE', 2)").param(p.agencyId()).update();
        JsonNode enrolled = ok(start(p, artist));
        assertThat(enrolled.get("seatCapacity").asInt()).isEqualTo(3);
        assertThat(enrolled.get("expGain").asInt()).isEqualTo(100);
        // An operator changes the facility while the player is away. The stored gain must not be recomputed.
        jdbc.sql("UPDATE facility SET level = 3 WHERE agency_id = ?").param(p.agencyId()).update();
        JsonNode running = board(p);
        assertThat(running.get("expGain").asInt()).isEqualTo(120);
        assertThat(running.get("active").get(0).get("expGain").asInt()).isEqualTo(100);
        clock.advance(Duration.ofHours(2));
        job.run();
        assertThat(notices(p)).containsExactly("TRAINING_DONE", "RANK_UP");
        assertThat(jdbc.sql("SELECT message FROM notification WHERE agency_id = ? AND type = 'RANK_UP'")
                .param(p.agencyId()).query(String.class).single()).contains("보컬", "마지막 랭크");
        JsonNode done = board(relogin(p));
        assertThat(done.get("recent").get(0).get("nextRankPossible").asBoolean()).isFalse();
        assertThat(vocal(done).get("exp").asInt()).isEqualTo(130);
        assertThat(vocal(done).get("capped").asBoolean()).isFalse();
        assertThat(done.get("seatCapacity").asInt()).isEqualTo(4);
    }

    @Test
    void failedPaymentAndAlreadyAssignedArtistsLeaveNoTrainingOrCharge() {
        Player p = newPlayer(49);
        long artist = createArtist(p.agencyId(), Map.of());
        assertThat(start(p, artist).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(board(p).get("artists").get(0).get("status").asString()).isEqualTo("IDLE");
        for (String busy : List.of("PRODUCING", "ON_GIG")) {
            jdbc.sql("UPDATE artist SET status = ? WHERE id = ?").params(busy, artist).update();
            assertThat(start(p, artist).code()).isEqualTo("ARTIST_BUSY");
            assertThat(board(p).get("artists").get(0).get("status").asString()).isEqualTo(busy);
        }
        assertThat(jdbc.sql("SELECT COUNT(*) FROM training WHERE artist_id = ?").param(artist)
                .query(Long.class).single()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(49);
        assertThat(charges(p)).isZero();
    }

    @Test
    void studioCanUseNewlyTrainedArtistsAtDeadlineEvenBeforeJobOrTrainingBoardRefresh() {
        for (boolean openBoard : new boolean[]{true, false}) {
            Player p = newPlayer(600);
            long singer = createArtist(p.agencyId(), Map.of("VOCAL", 40));
            ok(start(p, singer));
            clock.advance(Duration.ofSeconds(300));
            if (openBoard) {
                JsonNode member = ok(get("/api/v1/productions/board", p.token())).get("artists").get(0);
                assertThat(member.get("status").asString()).isEqualTo("IDLE");
            }
            Reply production = post("/api/v1/productions", p.token(), """
                    {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d}]}
                    """.formatted(genreId("BALLAD"), sessionId("VOCAL"), singer));
            assertThat(production.status()).as("start after training %s", production.body()).isEqualTo(201);
            assertThat(jdbc.sql("SELECT rank_snapshot FROM production_slot WHERE artist_id = ?")
                    .param(singer).query(Integer.class).single()).isEqualTo(1);
            assertThat(notices(p)).containsExactly("TRAINING_DONE", "RANK_UP");
        }
    }

    @Test
    void fourConcurrentSessionsAllRemainInHistoryAtMaxPracticeLevel() {
        Player p = newPlayer(600);
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'PRACTICE', 3)")
                .param(p.agencyId()).update();
        for (int i = 0; i < 4; i++) ok(start(p, createArtist(p.agencyId(), Map.of())));
        clock.advance(Duration.ofMinutes(5));
        JsonNode report = board(p);
        assertThat(report.get("active").size()).isZero();
        assertThat(report.get("recent").size()).isEqualTo(4);
        assertThat(report.get("balance").asLong()).isEqualTo(400);
        assertThat(charges(p)).isEqualTo(4);
    }

    private JsonNode board(Player p) {
        return ok(get(ROOT, p.token()));
    }

    private Reply start(Player p, long artist) {
        return enroll(p, artist, sessionId("VOCAL"), 50);
    }

    private Reply enroll(Player p, long artist, long session, long cost) {
        return post(ROOT, p.token(), """
                {"artistId":%d,"sessionId":%d,"expectedCost":%d}
                """.formatted(artist, session, cost));
    }

    private JsonNode vocal(JsonNode board) {
        return board.get("artists").get(0).get("skills").valueStream()
                .filter(s -> s.get("name").asString().equals("보컬")).findFirst().orElseThrow();
    }

    private long charges(Player p) {
        return jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id = ? AND reason = 'TRAINING_COST'")
                .param(p.agencyId()).query(Long.class).single();
    }

    private List<String> notices(Player p) {
        return jdbc.sql("SELECT type FROM notification WHERE agency_id = ? AND link_target = 'Training' ORDER BY id")
                .param(p.agencyId()).query(String.class).list();
    }

    private static JsonNode ok(Reply response) {
        assertThat(response.status()).as("Training response %s", response.body()).isEqualTo(200);
        return response.body();
    }

    private static List<Reply> race(Supplier<Reply> first, Supplier<Reply> second) throws Exception {
        var gate = new CyclicBarrier(2);
        try (var executor = Executors.newFixedThreadPool(2)) {
            var a = executor.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return first.get();
            });
            var b = executor.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return second.get();
            });
            return List.of(a.get(20, TimeUnit.SECONDS), b.get(20, TimeUnit.SECONDS));
        }
    }
}
