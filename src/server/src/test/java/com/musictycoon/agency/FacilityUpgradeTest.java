package com.musictycoon.agency;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class FacilityUpgradeTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/facilities";

    @Test
    void authenticatedAgencySeesCurrentEffectsAndNextPricesWithoutSpending() {
        assertThat(get(ROOT, null).status()).isEqualTo(401);
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        String token = guest.get("accessToken").asString();
        assertThat(get(ROOT, token).code()).isEqualTo("NO_AGENCY");
        Reply created = post("/api/v1/agency", token, "{\"name\":\"시설" + guest.get("userId").asLong() + "\"}");
        assertThat(created.status()).isEqualTo(201);
        JsonNode board = ok(get(ROOT, token));
        assertThat(board.get("balance").asLong()).isEqualTo(600);
        assertThat(board.get("agencyLevel").asInt()).isEqualTo(1);
        assertThat(board.get("facilities").size()).isEqualTo(3);
        assertQuote(board, "OFFICE", 2, 600, 3, 4, 1.0);
        assertQuote(board, "PRACTICE", 3, 900, 2, 3, 1.25);
        assertQuote(board, "STUDIO", 3, 1000, 1, 1, 0.8);
        assertThat(post(ROOT + "/upgrade", token, """
                {"type":"OFFICE","expectedLevel":1,"expectedCost":600}
                """).code()).isEqualTo("FACILITY_LEVEL_REQUIRED");
        assertThat(ok(get(ROOT, token))).isEqualTo(board);
    }

    @Test
    void staleOrUnaffordableQuotesCannotChangeTheBalanceOrFacility() {
        Player p = player(4, 599);
        assertThat(upgrade(p, "LOBBY", 1, 600).code()).isEqualTo("INVALID_REQUEST");
        assertThat(upgrade(p, "OFFICE", 1, 0).code()).isEqualTo("INVALID_REQUEST");
        assertThat(upgrade(p, "OFFICE", 2, 1800).code()).isEqualTo("FACILITY_LEVEL_CHANGED");
        assertThat(upgrade(p, "OFFICE", 1, 599).code()).isEqualTo("FACILITY_PRICE_CHANGED");
        assertThat(upgrade(p, "OFFICE", 1, 600).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(card(board(p), "OFFICE").get("level").asInt()).isEqualTo(1);
        assertThat(balance(p.agencyId())).isEqualTo(599);
        assertThat(charges(p)).isEmpty();
    }

    @Test
    void repeatedConcurrentConfirmationChargesOnceAndRecruitmentUsesTheNewCapacity() throws Exception {
        Player p = player(3, 3000);
        createArtist(p.agencyId(), Map.of());
        assertThat(recruitCapacity(p)).isEqualTo(3);
        var start = new CyclicBarrier(2);
        Callable<Reply> confirm = () -> {
            start.await(5, TimeUnit.SECONDS);
            return upgrade(p, "OFFICE", 1, 600);
        };
        try (var pool = Executors.newFixedThreadPool(2)) {
            var first = pool.submit(confirm);
            var second = pool.submit(confirm);
            List<Reply> pair = List.of(first.get(15, TimeUnit.SECONDS), second.get(15, TimeUnit.SECONDS));
            assertThat(pair).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
            assertThat(pair.stream().filter(reply -> reply.status() == 409).findFirst().orElseThrow().code())
                    .isEqualTo("FACILITY_LEVEL_CHANGED");
        }
        assertThat(recruitCapacity(relogin(p))).isEqualTo(4);
        assertThat(balance(p.agencyId())).isEqualTo(2400);
        assertThat(charges(p)).containsExactly(-600L);

        JsonNode office = card(ok(upgrade(p, "OFFICE", 2, 1800)), "OFFICE");
        assertThat(office.get("level").asInt()).isEqualTo(3);
        assertThat(office.get("cost").asLong()).isZero();
        assertThat(office.has("next")).isFalse();
        assertThat(upgrade(p, "OFFICE", 3, 1800).code()).isEqualTo("FACILITY_MAX_LEVEL");
        assertThat(recruitCapacity(p)).isEqualTo(6);
        assertThat(charges(p)).containsExactly(-600L, -1800L);
        assertThat(card(board(player(3, 3000)), "OFFICE").get("level").asInt()).isEqualTo(1);
    }

    @Test
    void onlyPracticeIsBlockedUntilTheLastTrainingEndsAndNewSessionsUseTheUpgrade() {
        Player p = player(4, 6000);
        long first = createArtist(p.agencyId(), Map.of());
        long second = createArtist(p.agencyId(), Map.of());
        train(p, first);
        clock.advance(Duration.ofSeconds(5));
        train(p, second);
        JsonNode busy = board(p);
        assertThat(card(busy, "PRACTICE").get("trainingBlocked").asBoolean()).isTrue();
        assertThat(card(busy, "OFFICE").get("trainingBlocked").asBoolean()).isFalse();
        assertThat(card(busy, "STUDIO").get("trainingBlocked").asBoolean()).isFalse();
        ok(upgrade(p, "OFFICE", 1, 600));
        ok(upgrade(p, "STUDIO", 1, 1000));
        ok(upgrade(player(3, 900), "PRACTICE", 1, 900));

        clock.advance(Duration.ofSeconds(299));
        assertThat(card(board(p), "PRACTICE").get("trainingBlocked").asBoolean()).isTrue();
        assertThat(upgrade(p, "PRACTICE", 1, 900).code()).isEqualTo("TRAINING_IN_PROGRESS");
        assertThat(balance(p.agencyId())).isEqualTo(4300 - 347); // 10 training ticks with only fixed costs
        clock.advance(Duration.ofSeconds(1));
        JsonNode upgraded = ok(upgrade(p, "PRACTICE", 1, 900));
        assertThat(card(upgraded, "PRACTICE").get("trainingBlocked").asBoolean()).isFalse();
        assertThat(upgraded.get("balance").asLong()).isEqualTo(3400 - 347);
        assertThat(jdbc.sql("""
                        SELECT after_exp FROM training WHERE artist_id IN (?, ?) AND status = 'COMPLETED'
                        """).params(first, second).query(Integer.class).list()).containsExactly(80, 80);
        JsonNode practice = ok(get("/api/v1/trainings", p.token()));
        assertThat(practice.get("seatCapacity").asInt()).isEqualTo(3);
        assertThat(practice.get("expGain").asInt()).isEqualTo(100);
        ok(upgrade(p, "PRACTICE", 2, 2200));
        JsonNode next = train(p, first);
        assertThat(next.get("seatCapacity").asInt()).isEqualTo(4);
        assertThat(next.get("active").get(0).get("expGain").asInt()).isEqualTo(120);
        assertThat(charges(p)).containsExactly(-600L, -1000L, -900L, -2200L);
    }

    @Test
    void liveProductionKeepsItsDeadlineWhileNewRecordingsUseTheNewTimeAndBoothCount() {
        Player p = player(4, 5000);
        long vocal = createArtist(p.agencyId(), Map.of());
        String request = """
                {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d}]}
                """.formatted(genreId("BALLAD"), sessionId("VOCAL"), vocal);
        Reply started = post("/api/v1/productions", p.token(), request);
        assertThat(started.status()).isEqualTo(201);
        JsonNode before = started.body().get("current");
        assertThat(before.get("secondsLeft").asLong()).isEqualTo(180);
        ok(upgrade(p, "STUDIO", 1, 1000));
        JsonNode plans = ok(get("/api/v1/productions/board", p.token())).get("plans");
        assertThat(plans.get(0).get("seconds").asLong()).isEqualTo(144);
        JsonNode max = card(ok(upgrade(p, "STUDIO", 2, 2500)), "STUDIO");
        assertThat(max.get("current").get("capacity").asInt()).isEqualTo(2);
        assertThat(ok(get("/api/v1/productions/current", p.token())).get("endsAt")).isEqualTo(before.get("endsAt"));
        ok(post("/api/v1/productions/" + before.get("id").asLong() + "/cancel", p.token(), null));
        Reply next = post("/api/v1/productions", p.token(), request);
        assertThat(next.status()).isEqualTo(201);
        assertThat(next.body().get("current").get("secondsLeft").asLong()).isEqualTo(108);
        ok(post("/api/v1/productions/" + next.body().get("productionId").asLong() + "/cancel", p.token(), null));
    }

    private Player player(int level, long balance) {
        Player p = fundedPlayer(balance);
        jdbc.sql("UPDATE agency SET level = ?, tutorial_done_at = CURRENT_TIMESTAMP WHERE id = ?")
                .params(level, p.agencyId()).update();
        jdbc.sql("INSERT INTO facility (agency_id, type) VALUES (?, 'OFFICE'), (?, 'STUDIO'), (?, 'PRACTICE')")
                .params(p.agencyId(), p.agencyId(), p.agencyId()).update();
        return p;
    }

    private JsonNode train(Player p, long artist) {
        return ok(post("/api/v1/trainings", p.token(), """
                {"artistId":%d,"sessionId":%d,"expectedCost":50}
                """.formatted(artist, sessionId("VOCAL"))));
    }

    private Reply upgrade(Player p, String type, int level, int cost) {
        return post(ROOT + "/upgrade", p.token(), """
                {"type":"%s","expectedLevel":%d,"expectedCost":%d}
                """.formatted(type, level, cost));
    }

    private JsonNode board(Player p) {
        return ok(get(ROOT, p.token()));
    }

    private int recruitCapacity(Player p) {
        return ok(post("/api/v1/artists/recruit/open", p.token(), "{}")).get("capacity").asInt();
    }

    private List<Long> charges(Player p) {
        return jdbc.sql("""
                        SELECT l.delta FROM currency_ledger l JOIN facility f ON f.id = l.ref_id
                        WHERE l.reason = 'FACILITY_UPGRADE' AND l.ref_type = 'facility'
                          AND f.agency_id = l.agency_id AND l.agency_id = ? ORDER BY l.id
                        """).param(p.agencyId()).query(Long.class).list();
    }

    private static JsonNode ok(Reply reply) {
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        return reply.body();
    }

    private static JsonNode card(JsonNode board, String type) {
        return board.get("facilities").valueStream().filter(f -> f.get("type").asString().equals(type))
                .findFirst().orElseThrow();
    }

    private static void assertQuote(JsonNode board, String type, int required, int cost, int capacity,
                                    int nextCapacity, double multiplier) {
        JsonNode room = card(board, type);
        assertThat(room.get("maxLevel").asInt()).isEqualTo(3);
        assertThat(room.get("requiredLevel").asInt()).isEqualTo(required);
        assertThat(room.get("cost").asLong()).isEqualTo(cost);
        assertThat(room.get("current").get("capacity").asInt()).isEqualTo(capacity);
        assertThat(room.get("next").get("capacity").asInt()).isEqualTo(nextCapacity);
        assertThat(room.get("next").get("multiplier").asDouble()).isEqualTo(multiplier);
    }
}
