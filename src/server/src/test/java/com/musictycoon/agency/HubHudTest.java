package com.musictycoon.agency;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

/** Agency card, running work and the next goal on GET /api/v1/hub/hud. */
class HubHudTest extends IntegrationTest {
    private static final Map<String, Integer> PRACTICAL = Map.of("VOCAL", 120, "PIANO", 120, "STRINGS", 120, "DRUM", 120);

    @Test
    void agencyCardShowsTheLevelRangeAndAnOpenEndAtTheTop() {
        Player p = newPlayer(600);
        JsonNode hud = hud(p);
        assertThat(hud.get("agencyName").asString()).startsWith("테스트");
        assertThat(hud.get("agencyLevel").asInt()).isEqualTo(1);
        assertThat(hud.get("levelStartExp").asInt()).isZero();
        assertThat(hud.get("nextLevelExp").asInt()).isEqualTo(100);
        assertThat(hud.get("artistCount").asInt()).isZero();
        assertThat(hud.get("artistCapacity").asInt()).isEqualTo(3);
        assertThat(hud.get("activities").size()).isZero();

        level(p, 5, 1234);
        hud = hud(p);
        assertThat(hud.get("agencyExp").asInt()).isEqualTo(1234);
        assertThat(hud.get("levelStartExp").asInt()).isEqualTo(1000);
        assertThat(hud.has("nextLevelExp")).isFalse(); // empty values are left out of every response
    }

    @Test
    void goalStaysHiddenDuringTheGuideAndFollowsTheFirstReleaseAfterSkipping() {
        Player p = newPlayer(0);
        assertThat(hud(p).has("goal")).isFalse();
        assertThat(post("/api/v1/tutorial/skip", p.token(), null).status()).isEqualTo(200);
        assertGoal(p, "FIRST_RECRUIT", 0, 4, 0);

        long singer = createArtist(p.agencyId(), Map.of());
        assertGoal(p, "FIRST_SONG", 0, 0, 0);
        long song = start(p, "BALLAD", Map.of("VOCAL", singer));
        JsonNode goal = assertGoal(p, "RECORDING", 1, 4, 0);
        assertThat(goal.get("genreName").asString()).isEqualTo("발라드");
        assertThat(goal.get("unlockOrder").asInt()).isEqualTo(1);
        JsonNode work = hud(p).get("activities").get(0);
        assertThat(work.get("kind").asString()).isEqualTo("PRODUCTION");
        assertThat(work.has("artistName")).isFalse();
        assertThat(work.get("title").asString()).isEqualTo("발라드");
        assertThat(work.get("totalSeconds").asLong()).isEqualTo(10);
        assertThat(work.get("remainingSeconds").asLong()).isEqualTo(10);
        assertThat(work.get("done").asBoolean()).isFalse();

        clock.advance(Duration.ofSeconds(10));
        assertGoal(p, "RELEASE", 1, 4, 0);
        work = hud(p).get("activities").get(0);
        assertThat(work.get("remainingSeconds").asLong()).isZero();
        assertThat(work.get("done").asBoolean()).isTrue();

        assertThat(post("/api/v1/productions/" + song + "/release", p.token(), null).status()).isEqualTo(200);
        JsonNode hud = hud(p);
        assertThat(hud.get("activities").size()).isZero();
        assertThat(hud.get("agencyExp").asInt()).isEqualTo(15);
        assertGoal(p, "EARN", 150, 250, 250); // one part sells for 150, the cheapest member costs 250
    }

    @Test
    void fullOfficeNeedsALevelThenMoneyThenTheUpgrade() {
        Player p = releasedPlayer(600);
        createArtist(p.agencyId(), Map.of());
        assertGoal(p, "RECRUIT", 1, 4, 250);
        for (int i = 0; i < 2; i++) createArtist(p.agencyId(), Map.of());
        money(p, 0); // experience is free, so a poor agency still sees the level goal
        assertGoal(p, "AGENCY_LEVEL", 15, 100, 0);
        level(p, 2, 100);
        assertGoal(p, "EARN", 0, 600, 600);
        money(p, 600);
        assertGoal(p, "UPGRADE_OFFICE", 3, 4, 600);
        assertThat(post("/api/v1/facilities/upgrade", p.token(),
                "{\"type\":\"OFFICE\",\"expectedLevel\":1,\"expectedCost\":600}").status()).isEqualTo(200);
        assertThat(hud(p).get("artistCapacity").asInt()).isEqualTo(4);
        assertGoal(p, "EARN", 0, 350, 350);
        money(p, 350);
        assertGoal(p, "RECRUIT", 3, 4, 350);
        long cheapest = Long.MAX_VALUE;
        for (JsonNode offer : post("/api/v1/artists/recruit/open", p.token(), null).body().get("items"))
            cheapest = Math.min(cheapest, offer.get("cost").asLong());
        assertThat(cheapest).isEqualTo(350); // the card and the recruitment board quote the same price
    }

    @Test
    void bandTrainsUntilItsBestLineUpReachesTheTarget() {
        Player p = releasedPlayer(1000);
        // Everyone is best at vocals. The score must use each member once: 18 + 15 x 3, not 18 x 4.
        for (int i = 0; i < 4; i++) createArtist(p.agencyId(), Map.of("VOCAL", 120));
        JsonNode goal = assertGoal(p, "TRAIN", 63, 66, 0);
        assertThat(goal.get("genreName").asString()).isEqualTo("발라드");

        long pianist = jdbc.sql("SELECT MAX(id) FROM artist WHERE owner_agency_id = ?").param(p.agencyId())
                .query(Long.class).single();
        jdbc.sql("UPDATE artist_skill SET exp = 120 WHERE artist_id = ? AND session_id = ?")
                .params(pianist, sessionId("PIANO")).update();
        assertGoal(p, "CHALLENGE", 66, 66, 320);
        money(p, 319);
        assertGoal(p, "EARN", 319, 320, 320);

        // Both genres are at their first song. The one this band plays better comes first.
        jdbc.sql("UPDATE artist_skill SET exp = 480 WHERE artist_id = ? AND session_id = ?")
                .params(pianist, sessionId("BASS")).update();
        assertThat(goal(p).get("genreName").asString()).isEqualTo("R&B");
    }

    @Test
    void lowerUnlockOrderBeatsAStrongerGenre() {
        Player p = releasedPlayer(1000);
        for (int i = 0; i < 4; i++) createArtist(p.agencyId(), Map.of("PIANO", 1200));
        assertThat(goal(p).get("genreName").asString()).isEqualTo("발라드");

        // Unlock ballad 1 using the existing release. R&B 1 now comes before the stronger ballad 2.
        jdbc.sql("""
                        INSERT INTO unlocked_song (agency_id, song_id, release_id)
                        SELECT r.agency_id, pr.target_song_id, r.id
                        FROM `release` r JOIN production pr ON pr.id = r.production_id
                        WHERE r.agency_id = ?
                        """).param(p.agencyId()).update();
        JsonNode goal = assertGoal(p, "TRAIN", 60, 66, 0);
        assertThat(goal.get("genreName").asString()).isEqualTo("R&B");
        assertThat(goal.get("unlockOrder").asInt()).isEqualTo(1);
    }

    @Test
    void goalAsksForAHigherLevelWhenOnlyRevenueIsOutOfReachAndEndsAfterTheLastSong() {
        Player p = releasedPlayer(1000);
        for (int i = 0; i < 4; i++) createArtist(p.agencyId(),
                Map.of("VOCAL", 1200, "PIANO", 1200, "STRINGS", 1200, "DRUM", 1200, "SYNTH_PAD", 1200, "BASS", 1200));
        unlockUpTo(p, 2);
        long revenue = jdbc.sql("SELECT required_revenue FROM song WHERE unlock_order = 3 LIMIT 1").query(Long.class).single();
        assertThat(revenue).isGreaterThan(1000); // 100 points sell for 1,000 at level 1
        JsonNode goal = assertGoal(p, "AGENCY_LEVEL", 15, 100, 0);
        assertThat(goal.get("unlockOrder").asInt()).isEqualTo(3);
        level(p, 2, 100);
        assertGoal(p, "CHALLENGE", 100, 100, 320); // level 2 makes 100 points worth 1,050
        unlockUpTo(p, 3);
        assertThat(hud(p).has("goal")).isFalse();
    }

    @Test
    void finishingTheCatalogueTakesPrecedenceOverAnEmptyRoster() {
        Player p = releasedPlayer(1000);
        assertGoal(p, "FIRST_RECRUIT", 0, 4, 0);
        unlockUpTo(p, 3);
        assertThat(hud(p).has("goal")).isFalse();
    }

    @Test
    void trainingIsVisibleWithoutAGigOrRecording() {
        Player p = releasedPlayer(600);
        long artist = createArtist(p.agencyId(), PRACTICAL);
        Reply training = post("/api/v1/trainings", p.token(), "{\"artistId\":" + artist + ",\"sessionId\":"
                + sessionId("VOCAL") + ",\"expectedCost\":50}");
        assertThat(training.status()).as("%s", training.body()).isBetween(200, 201);
        JsonNode activities = hud(p).get("activities");
        assertThat(kinds(activities)).isEqualTo("TRAINING");
        assertThat(activities.get(0).get("title").asString()).isEqualTo("보컬");
        assertThat(hud(newPlayer(600)).get("activities").size()).isZero();
    }

    @Test
    void concurrentFirstReadsBothSeeTheSameSinglePayout() throws Exception {
        Player p = newPlayer(0);
        long worker = createArtist(p.agencyId(), Map.of());
        long gig = jdbc.sql("SELECT id FROM gig WHERE code = 'PART_TIME'").query(Long.class).single();
        Reply assigned = post("/api/v1/gigs", p.token(), "{\"artistId\":" + worker + ",\"gigId\":" + gig
                + ",\"expectedPay\":80,\"expectedMinutes\":10}");
        assertThat(assigned.status()).as("%s", assigned.body()).isBetween(200, 201);
        clock.advance(Duration.ofMinutes(10));
        Player back = relogin(p);
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var first = pool.submit(() -> hud(back));
            var second = pool.submit(() -> hud(back));
            JsonNode paid = first.get(20, TimeUnit.SECONDS);
            assertThat(second.get(20, TimeUnit.SECONDS)).isEqualTo(paid);
            assertThat(paid.get("balance").asLong()).isEqualTo(80);
            assertThat(paid.get("notifications").asInt()).isEqualTo(1);
            assertThat(paid.get("activities").size()).isZero();
        }
        assertThat(jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id = ? AND reason = 'GIG_PAY'")
                .param(p.agencyId()).query(Integer.class).single()).isEqualTo(1);
    }

    @Test
    void activitiesListEveryKindSoonestFirstAndPaidGigsLeave() {
        Player p = releasedPlayer(1000);
        long worker = createArtist(p.agencyId(), Map.of());
        long trainee = createArtist(p.agencyId(), PRACTICAL);
        long singer = createArtist(p.agencyId(), PRACTICAL);
        long gig = jdbc.sql("SELECT id FROM gig WHERE code = 'PART_TIME'").query(Long.class).single();
        Reply assigned = post("/api/v1/gigs", p.token(), "{\"artistId\":" + worker + ",\"gigId\":" + gig
                + ",\"expectedPay\":80,\"expectedMinutes\":10}");
        assertThat(assigned.status()).as("%s", assigned.body()).isBetween(200, 201);
        Reply training = post("/api/v1/trainings", p.token(), "{\"artistId\":" + trainee + ",\"sessionId\":"
                + sessionId("VOCAL") + ",\"expectedCost\":50}");
        assertThat(training.status()).as("%s", training.body()).isBetween(200, 201);
        start(p, "BALLAD", Map.of("VOCAL", singer));

        JsonNode list = hud(p).get("activities");
        assertThat(list.size()).isEqualTo(3);
        assertThat(kinds(list)).isEqualTo("PRODUCTION TRAINING GIG"); // 3, 5 and 10 minutes
        assertThat(list.get(1).get("title").asString()).isEqualTo("보컬");
        assertThat(list.get(2).get("title").asString()).isEqualTo("알바");
        assertThat(list.get(2).get("artistName").asString()).startsWith("아티스트");
        long before = hud(p).get("balance").asLong();

        clock.advance(Duration.ofMinutes(10));
        JsonNode after = hud(p);
        assertThat(after.get("balance").asLong()).isEqualTo(before + 80 - 694); // gig once, 20 fixed-cost ticks
        assertThat(jdbc.sql("SELECT SUM(delta) FROM currency_ledger WHERE agency_id=? AND reason='GIG_PAY'")
                .param(p.agencyId()).query(Long.class).single()).isEqualTo(80);
        assertThat(kinds(after.get("activities"))).doesNotContain("GIG");
        assertThat(after.get("agencyExp").asInt()).isEqualTo(25);
        assertThat(after.get("notifications").asLong()).isPositive();
        JsonNode repeated = hud(p);
        assertThat(repeated.get("balance")).isEqualTo(after.get("balance"));
        assertThat(repeated.get("notifications")).isEqualTo(after.get("notifications"));
    }

    // ---------- helpers ----------

    private JsonNode hud(Player p) {
        Reply reply = get("/api/v1/hub/hud", p.token());
        assertThat(reply.status()).isEqualTo(200);
        return reply.body();
    }

    private JsonNode goal(Player p) {
        return hud(p).get("goal");
    }

    private JsonNode assertGoal(Player p, String code, long have, long need, long cost) {
        JsonNode goal = goal(p);
        assertThat(goal.get("code").asString() + " " + goal.get("have") + " " + goal.get("need") + " " + goal.get("cost"))
                .isEqualTo(code + " " + have + " " + need + " " + cost);
        return goal;
    }

    private static String kinds(JsonNode list) {
        StringBuilder text = new StringBuilder();
        for (JsonNode item : list) text.append(text.isEmpty() ? "" : " ").append(item.get("kind").asString());
        return text.toString();
    }

    private long start(Player p, String genre, Map<String, Long> slots) {
        StringBuilder json = new StringBuilder();
        slots.forEach((session, artist) -> json.append(json.isEmpty() ? "" : ",")
                .append("{\"sessionId\":").append(sessionId(session)).append(",\"artistId\":").append(artist).append("}"));
        Reply reply = post("/api/v1/productions", p.token(),
                "{\"genreId\":" + genreId(genre) + ",\"slots\":[" + json + "]}");
        assertThat(reply.status()).as("%s", reply.body()).isBetween(200, 201);
        return reply.body().get("productionId").asLong();
    }

    /** One release an hour ago by a member who has since left, 15 experience and the given balance. */
    private Player releasedPlayer(long currency) {
        Player p = newPlayer(0);
        long singer = createArtist(p.agencyId(), Map.of());
        long song = start(p, "BALLAD", Map.of("VOCAL", singer));
        clock.advance(Duration.ofSeconds(10));
        assertThat(post("/api/v1/productions/" + song + "/release", p.token(), null).status()).isEqualTo(200);
        // This legacy band lost its only member before the online contract became available.
        jdbc.sql("UPDATE artist SET status = 'DISCARDED' WHERE id = ?").param(singer).update();
        post("/api/v1/tutorial/open", p.token(), null);
        clock.advance(Duration.ofHours(1));
        money(p, currency);
        return relogin(p);
    }

    private void money(Player p, long currency) {
        long delta = currency - balance(p.agencyId());
        if (delta == 0) return;
        jdbc.sql("UPDATE agency SET currency = ? WHERE id = ?").params(currency, p.agencyId()).update();
        jdbc.sql("INSERT INTO currency_ledger(agency_id,delta,balance_after,reason) VALUES (?,?,?,'TEST_ADJUSTMENT')")
                .params(p.agencyId(), delta, currency).update();
    }

    private void level(Player p, int level, int exp) {
        jdbc.sql("UPDATE agency SET level = ?, exp = ? WHERE id = ?").params(level, exp, p.agencyId()).update();
    }

    /** Every unlock points at its own release. */
    private void unlockUpTo(Player p, int order) {
        for (long song : jdbc.sql("""
                        SELECT id FROM song WHERE unlock_order <= ? AND id NOT IN (
                            SELECT song_id FROM unlocked_song WHERE agency_id = ?)
                        """).params(order, p.agencyId()).query(Long.class).list()) {
            jdbc.sql("""
                            INSERT INTO production (agency_id, genre_id, target_song_id, status, cost, ends_at)
                            SELECT ?, genre_id, id, 'RELEASED', 0, CURRENT_TIMESTAMP + INTERVAL 1 SECOND FROM song WHERE id = ?
                            """).params(p.agencyId(), song).update();
            jdbc.sql("""
                            INSERT INTO `release` (production_id, agency_id, genre_id, cover_key, filled_sessions, score,
                                                   revenue, unlock_passed)
                            SELECT id, agency_id, genre_id, 'cover/test', 4, 100, 1000, TRUE FROM production
                            WHERE agency_id = ? ORDER BY id DESC LIMIT 1
                            """).param(p.agencyId()).update();
            jdbc.sql("""
                            INSERT INTO unlocked_song (agency_id, song_id, release_id)
                            SELECT agency_id, ?, id FROM `release` WHERE agency_id = ? ORDER BY id DESC LIMIT 1
                            """).params(song, p.agencyId()).update();
        }
    }
}
