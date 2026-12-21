package com.musictycoon.production;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

import com.musictycoon.mail.MailService;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

class ProductionFlowTest extends IntegrationTest {
    @Autowired
    ProductionService productions;
    @Autowired MailService mail;

    @Test
    void tutorialCountdownDoesNotExceedPlanWhenStartingBetweenSeconds() {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        clock.advance(Duration.ofMillis(750));
        Reply started = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal)));
        clock.advance(Duration.ofMillis(250));
        assertThat(started.body().get("current").get("secondsLeft").asLong()).isEqualTo(10);
    }

    @Test
    void countdownDoesNotSignalDoneBeforeReleaseIsAllowed() {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long id = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal), Duration.ofMillis(9_500));

        JsonNode pending = get("/api/v1/productions/current", p.token()).body();
        assertThat(pending.get("secondsLeft").asLong()).isEqualTo(1);
        assertThat(pending.get("status").asString()).isEqualTo("IN_PROGRESS");
        assertThat(post("/api/v1/productions/" + id + "/release", p.token(), null).code()).isEqualTo("PRODUCTION_NOT_DONE");
        assertThat(completionNotifications(p)).isZero();

        clock.advance(Duration.ofMillis(500));
        JsonNode done = get("/api/v1/productions/current", p.token()).body();
        assertThat(done.get("secondsLeft").asLong()).isZero();
        assertThat(done.get("status").asString()).isEqualTo("DONE");
        release(p, id);
    }

    @ParameterizedTest
    @ValueSource(strings = {"current", "board", "scheduler"})
    void confirmedCompletionSurvivesClockRollbackAndPaysOnce(String firstObserver) {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long id = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal), Duration.ofSeconds(10));
        String path = "/api/v1/productions/" + id;
        if (firstObserver.equals("scheduler")) productions.completeDue();
        else assertCompleted(p, firstObserver, id);

        // The server clock moves back between completion and the player's tap.
        clock.advance(Duration.ofSeconds(-2));
        assertCompleted(p, "current", id);
        assertCompleted(p, "board", id);
        JsonNode activity = get("/api/v1/hub/hud", p.token()).body().get("activities").get(0);
        assertThat(activity.get("kind").asString()).isEqualTo("PRODUCTION");
        assertThat(activity.get("done").asBoolean()).isTrue();
        assertThat(activity.get("remainingSeconds").asLong()).isZero();
        assertThat(post(path + "/cancel", p.token(), null).code()).isEqualTo("CANNOT_CANCEL");
        assertThat(release(p, id).get("revenue").asLong()).isEqualTo(180);
        Reply duplicate = post(path + "/release", p.token(), null);
        assertThat(duplicate.status()).isEqualTo(409);
        assertThat(duplicate.code()).isEqualTo("ALREADY_RELEASED");
        assertThat(balance(p.agencyId())).isEqualTo(780);
        assertThat(completionNotifications(p)).isOne();
        assertThat(jdbc.sql("""
                        SELECT COUNT(*) FROM `release` r JOIN production p ON p.id = r.production_id
                        WHERE p.id = ? AND r.released_at >= p.ends_at
                        """).param(id).query(Long.class).single()).isOne();
        assertThat(jdbc.sql("SELECT delta FROM currency_ledger WHERE agency_id = ? AND reason = 'RELEASE_REVENUE'")
                .param(p.agencyId()).query(Long.class).list()).containsExactly(180L);
    }

    private void assertCompleted(Player p, String endpoint, long id) {
        Reply reply = get("/api/v1/productions/" + endpoint, p.token());
        assertThat(reply.status()).isEqualTo(200);
        JsonNode current = endpoint.equals("board") ? reply.body().get("current") : reply.body();
        assertThat(current.get("id").asLong()).isEqualTo(id);
        assertThat(current.get("status").asString()).isEqualTo("DONE");
        assertThat(current.get("secondsLeft").asLong()).isZero();
    }

    @Test
    void tutorialProductionIsFreeShortAndReleasedOnce() {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120)); // 실무

        JsonNode board = get("/api/v1/productions/board", p.token()).body();
        assertThat(board.get("tutorial").asBoolean()).isTrue();
        assertThat(board.get("plans").get(0).get("cost").asLong()).isZero();
        assertThat(board.get("genres").size()).isEqualTo(2);
        assertThat(board.get("genres").get(0).get("stems").size()).isEqualTo(4);
        assertThat(board.get("genres").get(0).get("target").get("bpm").asDouble()).isEqualTo(74.85);
        assertThat(board.get("genres").get(1).get("target").get("bpm").asDouble()).isEqualTo(98.0);
        assertThat(board.get("genres").get(1).get("target").get("firstBeatMs").asInt()).isEqualTo(1065);
        assertThat(board.get("artists").get(0).get("skills").size()).isEqualTo(6);
        assertThat(board.get("scoring").get("base").asInt()).isEqualTo(15);
        assertThat(board.get("scoring").get("rankBonus").get(3).asInt()).isEqualTo(10);
        assertThat(board.get("scoring").get("agencyMultiplier").asDouble()).isEqualTo(1.0);
        assertThat(board.get("genres").get(0).get("streakPenaltyPercent").asInt()).isZero();

        Reply started = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal)));
        assertThat(started.status()).isEqualTo(201);
        long id = started.body().get("productionId").asLong();
        JsonNode current = started.body().get("current");
        assertThat(current.get("secondsLeft").asLong()).isEqualTo(10);
        assertThat(current.get("stems").get(0).get("audioKey").asString()).isEqualTo("stems/ballad/1/vocal_2");
        assertThat(current.get("bpm").asDouble()).isEqualTo(74.85);
        assertThat(artistStatus(vocal)).isEqualTo("PRODUCING");
        assertThat(balance(p.agencyId())).isEqualTo(600);

        assertThat(post("/api/v1/productions/" + id + "/release", p.token(), null).code()).isEqualTo("PRODUCTION_NOT_DONE");
        clock.advance(Duration.ofSeconds(11));
        Reply released = post("/api/v1/productions/" + id + "/release", p.token(), null);
        assertThat(released.status()).isEqualTo(200);
        assertThat(released.body().get("score").asInt()).isEqualTo(18);      // 15 + 실무 3
        assertThat(released.body().get("revenue").asLong()).isEqualTo(180);  // 18 x 10
        assertThat(released.body().get("balance").asLong()).isEqualTo(780);
        assertThat(released.body().get("unlockPassed").asBoolean()).isFalse();
        assertThat(released.body().get("songTitle").asString()).isEqualTo("첫눈에");
        assertThat(released.body().get("genreName").asString()).isEqualTo("발라드");
        assertThat(released.body().get("requiredScore").asInt()).isEqualTo(66);
        assertThat(released.body().get("requiredRevenue").asLong()).isEqualTo(650);
        assertThat(released.body().get("agencyExp").asInt()).isEqualTo(18);
        assertThat(released.body().get("alreadyUnlocked").asBoolean()).isFalse();
        assertThat(artistStatus(vocal)).isEqualTo("IDLE");
        assertThat(exp(vocal, "VOCAL")).isEqualTo(140);
        assertThat(jdbc.sql("SELECT exp FROM agency WHERE id = ?").param(p.agencyId()).query(Integer.class).single()).isEqualTo(18);

        assertThat(post("/api/v1/productions/" + id + "/release", p.token(), null).code()).isEqualTo("ALREADY_RELEASED");
        assertThat(get("/api/v1/productions/current", p.token()).status()).isEqualTo(404);
    }

    @Test
    void paidProductionCostsAndSameGenreStreakCutsRevenue() {
        Player p = fundedPlayer(1000);
        finishTutorial(p);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long piano = createArtist(p.agencyId(), Map.of());

        long first = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal, "PIANO", piano), Duration.ofMinutes(4));
        assertThat(balance(p.agencyId())).isEqualTo(1000 - 180);
        JsonNode one = release(p, first);
        assertThat(one.get("revenue").asLong()).isEqualTo(330);                // (18 + 15) x 10
        assertThat(one.get("streakPenaltyPercent").asInt()).isZero();

        long second = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal, "PIANO", piano), Duration.ofMinutes(4));
        assertThat(get("/api/v1/productions/board", p.token()).body().get("genres").get(0)
                .get("streakPenaltyPercent").asInt()).isEqualTo(10);
        JsonNode two = release(p, second);
        assertThat(two.get("streakPenaltyPercent").asInt()).isEqualTo(10);
        assertThat(two.get("revenue").asLong()).isEqualTo(297);

        clock.advance(Duration.ofMinutes(21));
        long third = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal), Duration.ofMinutes(3));
        assertThat(release(p, third).get("streakPenaltyPercent").asInt()).isZero();
    }

    @Test
    void songsUnlockInOrderAndTheLastOneReachesTheEnding() {
        Player p = fundedPlayer(10_000);
        finishTutorial(p);
        jdbc.sql("UPDATE agency SET level = 5 WHERE id = ?").param(p.agencyId()).update(); // the highest level, revenue x1.20
        List<Long> band = new ArrayList<>();
        for (String code : List.of("VOCAL", "PIANO", "STRINGS", "DRUM", "SYNTH_PAD", "BASS"))
            band.add(createArtist(p.agencyId(), Map.of(code, 1200))); // 전문

        assertThat(put("/api/v1/songs/bgm", p.token(), "{\"songId\":" + songId("그대 눈에 눈이 와요") + "}").code())
                .isEqualTo("SONG_LOCKED");
        JsonNode before = get("/api/v1/songs", p.token()).body().get("songs");
        assertThat(before.get(0).get("next").asBoolean()).isTrue();          // ballad 1: next to unlock, hint shown
        assertThat(before.get(0).get("requiredScore").asInt()).isEqualTo(66);
        assertThat(before.get(1).get("next").asBoolean()).isFalse();
        assertThat(before.get(3).get("next").asBoolean()).isTrue();          // R&B 1

        List<String> unlocked = new ArrayList<>();
        boolean ending = false;
        for (String genre : List.of("BALLAD", "RNB")) {
            Map<String, Long> slots = genre.equals("BALLAD")
                    ? Map.of("VOCAL", band.get(0), "PIANO", band.get(1), "STRINGS", band.get(2), "DRUM", band.get(3))
                    : Map.of("VOCAL", band.get(0), "SYNTH_PAD", band.get(4), "BASS", band.get(5), "DRUM", band.get(3));
            for (int i = 0; i < 3; i++) {
                p = relogin(p);
                long id = startAndFinish(p, genre, slots, Duration.ofMinutes(30));
                JsonNode result = release(p, id);
                assertThat(result.get("score").asInt()).isEqualTo(100);
                assertThat(result.get("unlockPassed").asBoolean()).isTrue();
                unlocked.add(result.get("unlockedSong").get("title").asString());
                ending = result.get("trueEnding").asBoolean();
            }
        }
        assertThat(unlocked).containsExactly("첫눈에", "안녕 그대 안녕", "그대 눈에 눈이 와요",
                "얼어 죽어도 아이스", "Just Right", "불 꺼진 방");
        assertThat(ending).isTrue();

        p = relogin(p);
        JsonNode showcase = get("/api/v1/songs", p.token()).body();
        assertThat(showcase.get("unlockedCount").asInt()).isEqualTo(6);
        assertThat(showcase.get("trueEnding").asBoolean()).isTrue();
        assertThat(showcase.get("songs").get(5).get("rewardVideoKey").asString()).isEqualTo("video/rnb/3");

        long flagship = songId("그대 눈에 눈이 와요");
        assertThat(put("/api/v1/songs/bgm", p.token(), "{\"songId\":" + flagship + "}").body()
                .get("currentBgmSongId").asLong()).isEqualTo(flagship);

        // all unlocked: the board offers the flagship again and a release gives no second reward
        JsonNode board = get("/api/v1/productions/board", p.token()).body();
        assertThat(board.get("genres").get(0).get("target").get("allUnlocked").asBoolean()).isTrue();
        long again = startAndFinish(p, "BALLAD",
                Map.of("VOCAL", band.get(0), "PIANO", band.get(1), "STRINGS", band.get(2), "DRUM", band.get(3)),
                Duration.ofMinutes(30));
        p = relogin(p);
        JsonNode replay = release(p, again);
        assertThat(replay.has("unlockedSong")).isFalse();
        assertThat(replay.get("alreadyUnlocked").asBoolean()).isTrue();
        p = relogin(p);
        assertThat(get("/api/v1/settings", p.token()).body().get("currentBgmTitle").asString()).isEqualTo("그대 눈에 눈이 와요");
    }

    /** economy.md D-18: two experts and two skilled players are enough for a flagship from agency level 4. */
    @Test
    void flagshipUnlocksAtLevelFourWithTwoExpertsAndTwoSkilled() {
        Player p = fundedPlayer(10_000);
        finishTutorial(p);
        jdbc.sql("UPDATE agency SET level = 4 WHERE id = ?").param(p.agencyId()).update();
        Map<String, Long> slots = Map.of("VOCAL", createArtist(p.agencyId(), Map.of("VOCAL", 1200)),
                "PIANO", createArtist(p.agencyId(), Map.of("PIANO", 1200)),
                "STRINGS", createArtist(p.agencyId(), Map.of("STRINGS", 480)),
                "DRUM", createArtist(p.agencyId(), Map.of("DRUM", 480)));
        JsonNode result = null;
        for (int i = 0; i < 3; i++) {
            p = relogin(p);
            result = release(p, startAndFinish(p, "BALLAD", slots, Duration.ofMinutes(30)));
        }
        assertThat(result.get("score").asInt()).isEqualTo(92);
        assertThat(result.get("revenue").asLong()).isEqualTo(1058);
        assertThat(result.get("requiredRevenue").asLong()).isEqualTo(1050);
        assertThat(result.get("unlockedSong").get("title").asString()).isEqualTo("그대 눈에 눈이 와요");
    }

    @Test
    void rulesRefuseBadStartsAndLeaveNothingBehind() {
        Player p = fundedPlayer(100);
        finishTutorial(p);
        long mine = createArtist(p.agencyId(), Map.of("VOCAL", 0));
        long theirs = createArtist(newPlayer(0).agencyId(), Map.of());
        long ballad = genreId("BALLAD");

        assertThat(post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", theirs))).code())
                .isEqualTo("ARTIST_NOT_OWNED");
        assertThat(post("/api/v1/productions", p.token(), start("BALLAD", Map.of("BASS", mine))).code())
                .isEqualTo("SLOTS_INVALID");
        assertThat(post("/api/v1/productions", p.token(),
                "{\"genreId\":" + ballad + ",\"slots\":[{\"sessionId\":" + sessionId("VOCAL") + ",\"artistId\":" + mine
                        + "},{\"sessionId\":" + sessionId("PIANO") + ",\"artistId\":" + mine + "}]}").code())
                .isEqualTo("SLOTS_INVALID");

        // 2 parts cost 180 > 100: refused, and the artist is not left PRODUCING
        long other = createArtist(p.agencyId(), Map.of());
        assertThat(post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", mine, "PIANO", other))).code())
                .isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(artistStatus(mine)).isEqualTo("IDLE");
        assertThat(jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ?").param(p.agencyId())
                .query(Long.class).single()).isZero();

        assertThat(post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", mine))).status()).isEqualTo(201);
        assertThat(post("/api/v1/productions", p.token(), start("RNB", Map.of("DRUM", other))).code())
                .isEqualTo("PRODUCTION_ACTIVE");
    }

    @Test
    void runningProductionCanBeCancelledForHalfTheCost() {
        Player p = fundedPlayer(1000);
        finishTutorial(p);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long piano = createArtist(p.agencyId(), Map.of());
        long id = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal, "PIANO", piano)))
                .body().get("productionId").asLong();
        assertThat(balance(p.agencyId())).isEqualTo(820);

        Reply cancelled = post("/api/v1/productions/" + id + "/cancel", p.token(), null);
        assertThat(cancelled.status()).isEqualTo(200);
        assertThat(cancelled.body().get("refund").asLong()).isEqualTo(90);
        assertThat(balance(p.agencyId())).isEqualTo(910);
        assertThat(artistStatus(vocal)).isEqualTo("IDLE");
        assertThat(post("/api/v1/productions/" + id + "/cancel", p.token(), null).code()).isEqualTo("CANNOT_CANCEL");
        clock.advance(Duration.ofMinutes(5));       // even after its end time a cancelled one never releases
        assertThat(post("/api/v1/productions/" + id + "/release", p.token(), null).code()).isEqualTo("PRODUCTION_CANCELLED");
        productions.completeDue();
        assertThat(completionNotifications(p)).isZero();

        // a new one can start right away, and a finished one cannot be cancelled
        long next = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal))).body()
                .get("productionId").asLong();
        clock.advance(Duration.ofMinutes(4));
        assertThat(post("/api/v1/productions/" + next + "/cancel", p.token(), null).code()).isEqualTo("CANNOT_CANCEL");
    }

    @Test
    void cancellingTheTutorialSongKeepsTheTutorialTimer() {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long first = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal))).body()
                .get("productionId").asLong();
        Reply cancelled = post("/api/v1/productions/" + first + "/cancel", p.token(), null);
        assertThat(cancelled.body().get("refund").asLong()).isZero();      // it was free

        assertThat(get("/api/v1/productions/board", p.token()).body().get("tutorial").asBoolean()).isTrue();
        Reply again = post("/api/v1/productions", p.token(), start("BALLAD", Map.of("VOCAL", vocal)));
        assertThat(again.body().get("current").get("secondsLeft").asLong()).isEqualTo(10);
        assertThat(balance(p.agencyId())).isEqualTo(600);
    }

    @Test
    void releaseAtTheDeadlineBeforeTheSchedulerNotifiesExactlyOnce() {
        Player p = newPlayer(600);
        long vocal = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        long id = startAndFinish(p, "BALLAD", Map.of("VOCAL", vocal), Duration.ofSeconds(10));

        release(p, id);
        assertThat(completionNotifications(p)).isOne();

        productions.completeDue();
        assertThat(post("/api/v1/productions/" + id + "/release", p.token(), null).code()).isEqualTo("ALREADY_RELEASED");
        assertThat(completionNotifications(p)).isOne();
    }

    @Test
    void finishedProductionsNotifyAndShowInTheAwaySummary() {
        Player p = fundedPlayer(1000);
        finishTutorial(p);
        long vocal = createArtist(p.agencyId(), Map.of());
        java.time.Instant since = clock.instant();
        long id = post("/api/v1/productions", p.token(), start("RNB", Map.of("VOCAL", vocal)))
                .body().get("productionId").asLong();
        assertThat(get("/api/v1/summary?since=" + since, p.token()).body().get("show").asBoolean()).isFalse();

        clock.advance(Duration.ofMinutes(4));
        productions.completeDue();
        productions.completeDue(); // once only
        assertThat(completionNotifications(p)).isOne();
        mail.send(p.agencyId(), MailService.MailType.REWARD, 10, "TEST", p.agencyId());

        JsonNode summary = get("/api/v1/summary?since=" + since, p.token()).body();
        assertThat(summary.get("show").asBoolean()).isTrue();
        List<String> kinds = new ArrayList<>();
        summary.get("items").forEach(item -> kinds.add(item.get("kind").asString() + ":" + item.get("count").asLong()));
        assertThat(kinds).containsExactly("PRODUCTION:1", "MAIL:1");
        assertThat(summary.get("items").get(0).get("detail").asString()).isEqualTo("R&B 곡 제작이 끝났어요");
        assertThat(summary.get("items").get(0).get("action").asString()).isEqualTo("발매하기");
        assertThat(summary.get("awayMinutes").asLong()).isEqualTo(4);

        release(p, id);
        assertThat(completionNotifications(p)).isOne();
    }

    private long completionNotifications(Player p) {
        return jdbc.sql("SELECT COUNT(*) FROM notification WHERE agency_id = ? AND type = 'PRODUCTION_DONE'")
                .param(p.agencyId()).query(Long.class).single();
    }

    private void finishTutorial(Player p) {
        jdbc.sql("UPDATE agency SET tutorial_done_at = CURRENT_TIMESTAMP WHERE id = ?").param(p.agencyId()).update();
    }

    private long startAndFinish(Player p, String genre, Map<String, Long> slots, Duration wait) {
        Reply started = post("/api/v1/productions", p.token(), start(genre, slots));
        assertThat(started.status()).as(String.valueOf(started.body())).isEqualTo(201);
        clock.advance(wait);
        return started.body().get("productionId").asLong();
    }

    private JsonNode release(Player p, long productionId) {
        Reply reply = post("/api/v1/productions/" + productionId + "/release", p.token(), null);
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        return reply.body();
    }

    private String start(String genre, Map<String, Long> slots) {
        StringBuilder json = new StringBuilder("{\"genreId\":" + genreId(genre) + ",\"slots\":[");
        slots.forEach((code, artist) -> json.append("{\"sessionId\":").append(sessionId(code))
                .append(",\"artistId\":").append(artist).append("},"));
        json.setLength(json.length() - 1);
        return json.append("]}").toString();
    }

    private String artistStatus(long artistId) {
        return jdbc.sql("SELECT status FROM artist WHERE id = ?").param(artistId).query(String.class).single();
    }

    private int exp(long artistId, String session) {
        return jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                .params(artistId, sessionId(session)).query(Integer.class).single();
    }

    private long songId(String title) {
        return jdbc.sql("SELECT id FROM song WHERE title = ?").param(title).query(Long.class).single();
    }
}
