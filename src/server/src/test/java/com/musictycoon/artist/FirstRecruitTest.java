package com.musictycoon.artist;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.concurrent.Callable;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Supplier;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class FirstRecruitTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/artists/first-recruit/";

    @Test
    void rerollsKeepAllChoicesAndTheSameHiddenGrowthLimitsAcrossLogins() {
        Player p = newPlayer(600);
        JsonNode state = open(p);
        long artistId = state.get("artistId").asLong();
        List<Integer> limits = limits(artistId);
        assertThat(limits).containsExactlyInAnyOrder(1, 1, 2, 2, 3, 3);
        for (int count = 1; count <= 4; count++) {
            assertThat(state.get("status").asString()).isEqualTo("AVAILABLE");
            assertThat(state.get("name").asString()).isEqualTo("하람");
            assertThat(state.get("potentialGrade").asString()).isEqualTo("A");
            assertThat(state.get("artistId").asLong()).isEqualTo(artistId);
            assertThat(state.get("remainingRerolls").asInt()).isEqualTo(4 - count);
            assertThat(state.toString()).doesNotContain("limitRank", "limit_rank");
            assertThat(limits(artistId)).isEqualTo(limits);
            JsonNode rolls = state.get("rolls");
            assertThat(rolls.size()).isEqualTo(count);
            JsonNode roll = rolls.get(count - 1);
            assertThat(roll.get("rollNumber").asInt()).isEqualTo(count);
            assertStarterSkills(roll.get("skills"));
            if (count == 4) break;
            Reply next = reroll(p, count);
            assertThat(next.status()).isEqualTo(200);
            state = next.body();
            assertThat(state.get("rolls").valueStream().limit(count).toList()).isEqualTo(rolls.valueStream().toList());
        }
        assertThat(reroll(p, 4).code()).isEqualTo("REROLL_LIMIT");
        p = relogin(p);
        assertThat(open(p)).isEqualTo(state);

        // Select the second result after generating all four.
        JsonNode recruited = confirm(p, 2).body();
        assertThat(recruited.get("status").asString()).isEqualTo("RECRUITED");
        assertThat(recruited.get("selectedRollNumber").asInt()).isEqualTo(2);
        assertThat(recruited.toString()).doesNotContain("limitRank", "limit_rank");
        assertThat(limits(artistId)).isEqualTo(limits);
        for (JsonNode skill : state.get("rolls").get(1).get("skills")) {
            int exp = jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                    .params(artistId, sessionId(skill.get("code").asString())).query(Integer.class).single();
            assertThat(exp).isEqualTo(skill.get("exp").asInt());
        }
        assertThat(open(relogin(p))).isEqualTo(recruited);
        assertThat(reroll(p, 4).code()).isEqualTo("ALREADY_RECRUITED");
        assertThat(confirm(p, 3).code()).isEqualTo("ALREADY_RECRUITED");
    }

    @Test
    void freeRecruitStaysOffThePaidBoardAndEarnsTheFirstRelease() {
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        String token = guest.get("accessToken").asString();
        long userId = guest.get("userId").asLong();
        Reply agency = post("/api/v1/agency", token, "{\"name\":\"첫영입" + userId + "\"}");
        assertThat(agency.status()).isEqualTo(201);
        Player p = new Player(userId, agency.body().get("agencyId").asLong(), token, guest.get("guestKey").asString());
        long id = open(p).get("artistId").asLong();
        String slot = """
                {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d}]}
                """.formatted(genreId("BALLAD"), sessionId("VOCAL"), id);
        assertThat(get("/api/v1/hub/recruit-candidates", p.token()).body().get("items").size()).isZero();
        assertThat(artists(p).size()).isZero();
        assertThat(post("/api/v1/productions", p.token(), slot).code()).isEqualTo("ARTIST_NOT_OWNED");

        assertThat(confirm(p, 1).status()).isEqualTo(200);
        assertThat(get("/api/v1/hub/recruit-candidates", p.token()).body().get("items").size()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(600);
        assertThat(jdbc.sql("SELECT reason FROM currency_ledger WHERE agency_id = ?")
                .param(p.agencyId()).query(String.class).list()).containsExactly("START_FUNDS");
        JsonNode members = artists(p);
        assertThat(members.size()).isEqualTo(1);
        assertThat(members.get(0).get("id").asLong()).isEqualTo(id);
        assertThat(members.get(0).get("status").asString()).isEqualTo("IDLE");
        Reply started = post("/api/v1/productions", p.token(), slot);
        assertThat(started.status()).isEqualTo(201);
        assertThat(started.body().get("current").get("secondsLeft").asLong()).isEqualTo(10);
        clock.advance(Duration.ofSeconds(10));
        long productionId = started.body().get("productionId").asLong();
        Reply release = post("/api/v1/productions/" + productionId + "/release", p.token(), null);
        assertThat(release.status()).isEqualTo(200);
        assertThat(release.body().get("score").asInt()).isEqualTo(18);
        assertThat(release.body().get("balance").asLong()).isEqualTo(780);
        // Retrying confirmation must not reset the 20 experience gained on release.
        assertThat(confirm(p, 1).status()).isEqualTo(200);
        assertThat(jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                .params(id, sessionId("VOCAL")).query(Integer.class).single()).isEqualTo(140);
    }

    @Test
    void onlyTheCurrentAgencyCanChooseItsOwnGeneratedRolls() {
        assertThat(post(ROOT + "open", null, null).status()).isEqualTo(401);
        String token = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(post(ROOT + "open", token, null).code()).isEqualTo("NO_AGENCY");

        Player p = newPlayer(600);
        Player other = newPlayer(600);
        JsonNode original = open(p);
        assertThat(confirm(other, 1).code()).isEqualTo("FIRST_RECRUIT_NOT_OPEN");
        assertThat(reroll(other, 1).code()).isEqualTo("FIRST_RECRUIT_NOT_OPEN");
        assertThat(open(other).get("artistId")).isNotEqualTo(original.get("artistId"));
        assertThat(reroll(other, 1).status()).isEqualTo(200);
        assertThat(confirm(p, 2).code()).isEqualTo("INVALID_ROLL");
        assertThat(confirm(other, 2).status()).isEqualTo(200);
        assertThat(open(p)).isEqualTo(original);
        assertThat(artists(p).size()).isZero();
    }

    @Test
    void anExistingTestBandCannotClaimAnExtraStarter() {
        Player p = newPlayer(600);
        assertThat(post("/api/v1/dev/agency?full=true", p.token(), null).status()).isEqualTo(201);
        assertThat(open(p).get("status").asString()).isEqualTo("INELIGIBLE");
        assertThat(confirm(p, 1).code()).isEqualTo("FIRST_RECRUIT_INELIGIBLE");
        assertThat(reroll(p, 1).code()).isEqualTo("FIRST_RECRUIT_INELIGIBLE");
        assertThat(artists(p).size()).isEqualTo(6);
    }

    @Test
    void theFreeRecruitCannotBeClaimedAgainAfterTheArtistLeaves() {
        Player p = newPlayer(600);
        long id = open(p).get("artistId").asLong();
        assertThat(confirm(p, 1).status()).isEqualTo(200);
        jdbc.sql("UPDATE artist SET owner_agency_id = NULL, status = 'DISCARDED' WHERE id = ?").param(id).update();
        assertThat(open(p).get("status").asString()).isEqualTo("RECRUITED");
        assertThat(confirm(p, 1).body().get("artistId").asLong()).isEqualTo(id);
        assertThat(artists(p).size()).isZero();
    }

    @Test
    void duplicateRequestsCreateOneCandidateUseOneRerollAndRecruitOnce() throws Exception {
        Player p = newPlayer(600);
        List<Reply> opens = simultaneously(() -> post(ROOT + "open", p.token(), null));
        assertThat(opens).extracting(Reply::status).containsOnly(200);
        assertThat(opens.getFirst().body()).isEqualTo(opens.getLast().body());
        List<Reply> rerolls = simultaneously(() -> reroll(p, 1));
        assertThat(rerolls).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(rerolls).extracting(Reply::code).contains("STALE_ROLL_COUNT");
        assertThat(open(p).get("remainingRerolls").asInt()).isEqualTo(2);
        List<Reply> confirmations = simultaneously(() -> confirm(p, 1));
        assertThat(confirmations).extracting(Reply::status).containsOnly(200);
        assertThat(confirmations.getFirst().body()).isEqualTo(confirmations.getLast().body());
        assertThat(artists(p).size()).isEqualTo(1);
        assertThat(balance(p.agencyId())).isEqualTo(600);
    }

    private static List<Reply> simultaneously(Supplier<Reply> call) throws Exception {
        CyclicBarrier start = new CyclicBarrier(2);
        Callable<Reply> request = () -> {
            start.await(5, TimeUnit.SECONDS);
            return call.get();
        };
        try (var pool = Executors.newFixedThreadPool(2)) {
            var first = pool.submit(request);
            var second = pool.submit(request);
            return List.of(first.get(15, TimeUnit.SECONDS), second.get(15, TimeUnit.SECONDS));
        }
    }

    private static void assertStarterSkills(JsonNode skills) {
        assertThat(skills.valueStream().map(s -> s.get("code").asString()).toList())
                .containsExactlyInAnyOrder("VOCAL", "PIANO", "STRINGS", "DRUM", "SYNTH_PAD", "BASS");
        assertThat(skills.valueStream().mapToInt(s -> s.get("exp").asInt()).sum()).isEqualTo(210);
        for (JsonNode skill : skills) {
            assertThat(skill.propertyNames()).containsExactlyInAnyOrder("code", "name", "exp", "rank");
            boolean vocal = skill.get("code").asString().equals("VOCAL");
            assertThat(skill.get("rank").asInt()).isEqualTo(vocal ? 1 : 0);
            if (vocal) assertThat(skill.get("exp").asInt()).isEqualTo(120);
            else assertThat(skill.get("exp").asInt()).isBetween(0, 90);
        }
    }

    private List<Integer> limits(long artistId) {
        return jdbc.sql("SELECT limit_rank FROM artist_skill WHERE artist_id = ? ORDER BY session_id")
                .param(artistId).query(Integer.class).list();
    }

    private JsonNode artists(Player p) {
        return get("/api/v1/productions/board", p.token()).body().get("artists");
    }

    private JsonNode open(Player p) {
        Reply reply = post(ROOT + "open", p.token(), null);
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        return reply.body();
    }

    private Reply reroll(Player p, int count) {
        return post(ROOT + "reroll", p.token(), "{\"expectedRollCount\":" + count + "}");
    }

    private Reply confirm(Player p, int number) {
        return post(ROOT + "confirm", p.token(), "{\"rollNumber\":" + number + "}");
    }
}
