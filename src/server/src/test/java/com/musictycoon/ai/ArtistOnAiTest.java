package com.musictycoon.ai;

import static org.assertj.core.api.Assertions.assertThat;

import java.io.IOException;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.sql.Timestamp;
import java.time.Duration;
import java.util.UUID;
import java.util.concurrent.Executors;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;

import com.musictycoon.support.IntegrationTest;
import com.sun.net.httpserver.HttpServer;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import tools.jackson.databind.JsonNode;

/** ARTIST ON AI (ai-manager.md 15.6): install tokens, per-install limit, issue limit, snapshot checks, shared cost cap. */
class ArtistOnAiTest extends IntegrationTest {
    @Autowired
    com.musictycoon.ops.AiSwitch aiSwitch;
    @Autowired
    ArtistOnAiService artistOn;

    private static final HttpServer STUB;
    private static final AtomicInteger STATUS = new AtomicInteger(200);
    private static final AtomicReference<String> COST = new AtomicReference<>("0.001");
    private static final AtomicReference<String> LAST_BODY = new AtomicReference<>("");

    private static final AtomicReference<String> FEEDBACK_BODY = new AtomicReference<>("");
    private static final String SNAPSHOT = "{\"v\":1,\"agency\":{\"grade\":\"C\",\"money\":84200}}";

    static {
        try {
            STUB = HttpServer.create(new InetSocketAddress("127.0.0.1", 0), 0);
        } catch (IOException e) {
            throw new IllegalStateException(e);
        }
        STUB.setExecutor(Executors.newFixedThreadPool(4));
        STUB.createContext("/v1/chat", exchange -> {
            LAST_BODY.set(new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8));
            byte[] body = ("""
                    {"answer":"지금 잔액은 84,200원이에요.","outcome":"answered","route":"MY_STATE","action":null,
                     "evidence":[],"tools":["ao_agency"],"usage":{"calls":2,"inputTokens":1000,"outputTokens":100,
                     "cacheReadTokens":0,"costUsd":%s},"latencyMs":12.0,"traceId":"trace-ao","corpusVersion":"v"}
                    """.formatted(COST.get())).getBytes(StandardCharsets.UTF_8);
            exchange.sendResponseHeaders(STATUS.get(), body.length);
            exchange.getResponseBody().write(body);
            exchange.close();
        });
        STUB.createContext("/v1/feedback", exchange -> {
            FEEDBACK_BODY.set(new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8));
            byte[] body = "{}".getBytes(StandardCharsets.UTF_8);
            exchange.sendResponseHeaders(200, body.length);
            exchange.getResponseBody().write(body);
            exchange.close();
        });
        STUB.start();
    }

    @DynamicPropertySource
    static void ai(DynamicPropertyRegistry registry) {
        registry.add("musictycoon.ai.base-url", () -> "http://127.0.0.1:" + STUB.getAddress().getPort());
        registry.add("musictycoon.ai.internal-token", () -> "stub-secret");
    }

    @BeforeEach
    void reset() {
        STATUS.set(200);
        COST.set("0.001");
        jdbc.sql("UPDATE game_config SET `value` = '10' WHERE `key` = 'ai.artiston.daily.questions'").update();
        jdbc.sql("UPDATE game_config SET `value` = '20' WHERE `key` = 'ai.artiston.session.per.ip.hour'").update();
        jdbc.sql("UPDATE game_config SET `value` = '20.00' WHERE `key` = 'ai.daily.cost.usd'").update();
        jdbc.sql("DELETE FROM ai_install_issue").update();
        jdbc.sql("DELETE FROM ai_install").update();
        jdbc.sql("DELETE FROM ai_usage").update();
        jdbc.sql("DELETE FROM ops_setting WHERE `key` = 'locks'").update();
        aiSwitch.reload();
    }

    @AfterEach
    void unlock() {
        jdbc.sql("DELETE FROM ops_setting WHERE `key` = 'locks'").update();
        aiSwitch.reload();
    }

    private String session(String installId) {
        Reply r = post("/api/v1/ai/artiston/session", null, "{\"installId\":\"" + installId + "\"}");
        assertThat(r.status()).as(String.valueOf(r.body())).isEqualTo(200);
        return r.body().get("token").asString();
    }

    private Reply chat(String token, String snapshot) {
        return post("/api/v1/ai/artiston/chat", token,
                "{\"message\":\"돈 얼마 있어?\",\"entry\":\"Home\"" + (snapshot == null ? "" : ",\"snapshot\":" + snapshot) + "}");
    }

    private int questions() {
        return jdbc.sql("SELECT COALESCE(SUM(questions), 0) FROM ai_install_usage").query(Integer.class).single();
    }

    @Test
    void sessionThenChatSendsTheSnapshotAndKeepsOnlyAHashOfTheInstallId() {
        String installId = UUID.randomUUID().toString();
        Reply s = post("/api/v1/ai/artiston/session", null, "{\"installId\":\"" + installId + "\"}");
        assertThat(s.body().get("dailyLimit").asInt()).isEqualTo(10);
        assertThat(s.body().get("remaining").asInt()).isEqualTo(10);
        Reply r = chat(s.body().get("token").asString(), SNAPSHOT);
        assertThat(r.status()).as(String.valueOf(r.body())).isEqualTo(200);
        assertThat(r.body().get("answer").asString()).contains("84,200");
        assertThat(r.body().get("remaining").asInt()).isEqualTo(9);
        JsonNode sent = JSON.readTree(LAST_BODY.get());
        assertThat(sent.get("game").asString()).isEqualTo("artiston");
        assertThat(sent.get("snapshot").get("agency").get("money").asLong()).isEqualTo(84200);
        assertThat(sent.get("token").asString()).isEmpty();
        assertThat(sent.get("userKey").asString()).startsWith("ao-").doesNotContain(installId);
        assertThat(jdbc.sql("SELECT install_hash FROM ai_install").query(String.class).single())
                .hasSize(64).isNotEqualTo(installId);
        // Same install again: same row, not a new one.
        session(installId);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM ai_install").query(Long.class).single()).isEqualTo(1);
    }

    @Test
    void installTokensAndPlayerTokensStayInTheirOwnApis() {
        String install = session(UUID.randomUUID().toString());
        Player p = newPlayer(600);
        assertThat(get("/api/v1/hub/hud", install).status()).isEqualTo(401);
        assertThat(post("/api/v1/ai/chat", install, "{\"message\":\"x\"}").status()).isEqualTo(401);
        assertThat(chat(p.token(), SNAPSHOT).status()).isEqualTo(401);
        assertThat(chat(null, SNAPSHOT).status()).isEqualTo(401);
    }

    @Test
    void elevenththQuestionOfTheDayIsRefused() {
        String token = session(UUID.randomUUID().toString());
        for (int i = 0; i < 10; i++) assertThat(chat(token, SNAPSHOT).status()).isEqualTo(200);
        assertThat(chat(token, SNAPSHOT).code()).isEqualTo("AI_DAILY_LIMIT");
        assertThat(questions()).isEqualTo(10);
    }

    @Test
    void tokenIssuesAreLimitedPerAddressPerHour() {
        jdbc.sql("UPDATE game_config SET `value` = '3' WHERE `key` = 'ai.artiston.session.per.ip.hour'").update();
        for (int i = 0; i < 3; i++) session(UUID.randomUUID().toString());
        Reply limited = post("/api/v1/ai/artiston/session", null, "{\"installId\":\"" + UUID.randomUUID() + "\"}");
        assertThat(limited.status()).isEqualTo(429);
        assertThat(limited.code()).isEqualTo("AI_SESSION_LIMIT");
        clock.advance(Duration.ofHours(1));
        session(UUID.randomUUID().toString());
    }

    @Test
    void badInstallIdsAndSnapshotsAreRefusedBeforeTheAiAndDoNotCount() {
        assertThat(post("/api/v1/ai/artiston/session", null, "{\"installId\":\"not a uuid\"}").code())
                .isEqualTo("AI_INSTALL_INVALID");
        String token = session(UUID.randomUUID().toString());
        assertThat(chat(token, "{\"v\":2}").code()).isEqualTo("AI_SNAPSHOT_INVALID");
        assertThat(chat(token, "[1,2]").code()).isEqualTo("AI_SNAPSHOT_INVALID");
        assertThat(chat(token, "{\"v\":1,\"pad\":\"" + "x".repeat(8200) + "\"}").code()).isEqualTo("AI_SNAPSHOT_INVALID");
        assertThat(questions()).isZero();
        assertThat(chat(token, null).status()).isEqualTo(200); // rule questions work without a snapshot
    }

    @Test
    void snapshotsTheAiServiceRejectsGiveTheQuestionBackAndDoNotTripTheCircuit() {
        String token = session(UUID.randomUUID().toString());
        STATUS.set(422);
        for (int i = 0; i < AiClient.OPEN_AFTER + 1; i++)
            assertThat(chat(token, SNAPSHOT).code()).isEqualTo("AI_SNAPSHOT_INVALID");
        assertThat(questions()).isZero();
        STATUS.set(200);
        assertThat(chat(token, SNAPSHOT).status()).isEqualTo(200);
    }

    @Test
    void costCapIsOneBudgetForBothGames() {
        jdbc.sql("UPDATE game_config SET `value` = '0.01' WHERE `key` = 'ai.daily.cost.usd'").update();
        COST.set("0.02");
        String token = session(UUID.randomUUID().toString());
        assertThat(chat(token, SNAPSHOT).status()).isEqualTo(200);
        Player p = newPlayer(600);
        assertThat(post("/api/v1/ai/chat", p.token(), "{\"message\":\"돈 얼마 있어?\"}").code()).isEqualTo("FEATURE_LOCKED");
        assertThat(chat(token, SNAPSHOT).code()).isEqualTo("FEATURE_LOCKED");
    }

    @Test
    void feedbackIsKeptOncePerAnswerAndReachesTheAiService() {
        String token = session(UUID.randomUUID().toString());
        Reply r = chat(token, SNAPSHOT);
        String trace = r.body().get("traceId").asString();
        assertThat(trace).isEqualTo("trace-ao");
        String body = "{\"traceId\":\"" + trace + "\",\"score\":-1,\"reason\":\"숫자가 달라요\"}";
        assertThat(post("/api/v1/ai/artiston/feedback", token, body).status()).isEqualTo(204);
        assertThat(post("/api/v1/ai/artiston/feedback", token, body).status()).isEqualTo(204); // second tap: no new row
        assertThat(jdbc.sql("SELECT COUNT(*) FROM ai_install_feedback WHERE score = -1").query(Long.class).single()).isEqualTo(1);
        assertThat(JSON.readTree(FEEDBACK_BODY.get()).get("traceId").asString()).isEqualTo(trace);
        assertThat(post("/api/v1/ai/artiston/feedback", token, "{\"traceId\":\"t\",\"score\":5}").status()).isEqualTo(400);
        assertThat(post("/api/v1/ai/artiston/feedback", null, body).status()).isEqualTo(401);
        assertThat(post("/api/v1/ai/artiston/feedback", newPlayer(600).token(), body).status()).isEqualTo(401);
    }

    @Test
    void cleanupForgetsInstallsInactiveForThirtyDays() {
        String token = session(UUID.randomUUID().toString());
        session(UUID.randomUUID().toString());
        chat(token, SNAPSHOT);
        long oldId = jdbc.sql("SELECT MIN(id) FROM ai_install").query(Long.class).single();
        jdbc.sql("UPDATE ai_install SET last_seen_at = ? WHERE id = ?")
                .params(Timestamp.from(clock.instant().minus(Duration.ofDays(31))), oldId).update();
        jdbc.sql("UPDATE ai_install SET last_seen_at = ? WHERE id <> ?").params(Timestamp.from(clock.instant()), oldId).update();
        artistOn.cleanup();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM ai_install").query(Long.class).single()).isEqualTo(1);
        assertThat(questions()).isZero(); // usage of the forgotten install went with it
        assertThat(chat(token, SNAPSHOT).code()).isEqualTo("AI_SESSION_EXPIRED");
    }
}
