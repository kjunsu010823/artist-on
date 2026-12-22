package com.musictycoon.ai;

import static org.assertj.core.api.Assertions.assertThat;

import java.io.IOException;
import java.net.InetSocketAddress;
import java.nio.charset.StandardCharsets;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.Future;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;

import com.musictycoon.support.IntegrationTest;
import com.sun.net.httpserver.HttpServer;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.test.context.DynamicPropertyRegistry;
import org.springframework.test.context.DynamicPropertySource;
import tools.jackson.databind.JsonNode;

/** FR-021 server rules with a stand-in AI service: daily limit (T-S05/T-S06), cost cap lock (T-S07), token handoff. */
class AiChatTest extends IntegrationTest {
    @org.springframework.beans.factory.annotation.Autowired
    com.musictycoon.ops.AiSwitch aiSwitch;
    private static final HttpServer STUB;
    private static final AtomicInteger STATUS = new AtomicInteger(200);
    private static final AtomicReference<String> COST = new AtomicReference<>("0.001");
    private static final AtomicReference<String> LAST_BODY = new AtomicReference<>("");
    private static final AtomicReference<String> LAST_UPGRADE = new AtomicReference<>();

    static {
        try {
            STUB = HttpServer.create(new InetSocketAddress("127.0.0.1", 0), 0);
        } catch (IOException e) {
            throw new IllegalStateException(e);
        }
        STUB.setExecutor(Executors.newFixedThreadPool(8));
        STUB.createContext("/v1/chat", exchange -> {
            LAST_BODY.set(new String(exchange.getRequestBody().readAllBytes(), StandardCharsets.UTF_8));
            LAST_UPGRADE.set(exchange.getRequestHeaders().getFirst("Upgrade"));
            boolean authorized = "stub-secret".equals(exchange.getRequestHeaders().getFirst("X-Internal-Token"));
            int status = authorized ? STATUS.get() : 401;
            byte[] body = ("""
                    {"answer":"지금 잔액은 600이에요.","outcome":"answered","route":"MY_STATE","action":null,"evidence":[],
                     "tools":["get_agency_status"],"usage":{"calls":2,"inputTokens":1000,"outputTokens":100,
                     "cacheReadTokens":0,"costUsd":%s},"latencyMs":12.0,"traceId":"trace-1","corpusVersion":"v"}
                    """.formatted(COST.get())).getBytes(StandardCharsets.UTF_8);
            exchange.getResponseHeaders().add("Content-Type", "application/json");
            exchange.sendResponseHeaders(status, body.length);
            exchange.getResponseBody().write(body);
            exchange.close();
        });
        STUB.createContext("/v1/feedback", exchange -> {
            byte[] body = "{\"ok\":true}".getBytes(StandardCharsets.UTF_8);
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
        jdbc.sql("UPDATE game_config SET `value` = '20' WHERE `key` = 'ai.daily.questions'").update();
        jdbc.sql("UPDATE game_config SET `value` = '20.00' WHERE `key` = 'ai.daily.cost.usd'").update();
        jdbc.sql("DELETE FROM ai_usage").update();
        jdbc.sql("DELETE FROM ops_setting WHERE `key` = 'locks'").update();
        aiSwitch.reload();
    }

    @AfterEach
    void unlock() {
        jdbc.sql("DELETE FROM ops_setting WHERE `key` = 'locks'").update();
        aiSwitch.reload();
    }

    @Test
    void answerComesBackAndTheAiServiceGetsAShortReadOnlyTokenNotThePlayersOwn() {
        Player p = newPlayer(600);
        Reply reply = post("/api/v1/ai/chat", p.token(), "{\"message\":\"돈 얼마 있어?\",\"entry\":\"Hub\"}");
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        assertThat(reply.body().get("answer").asString()).isEqualTo("지금 잔액은 600이에요.");
        assertThat(reply.body().get("remaining").asInt()).isEqualTo(19);
        JsonNode sent = JSON.readTree(LAST_BODY.get());
        assertThat(sent.get("token").asString()).isNotEqualTo(p.token());
        assertThat(sent.get("message").asString()).isEqualTo("돈 얼마 있어?");
        assertThat(sent.has("agencyName")).isFalse();
        assertThat(LAST_UPGRADE.get()).as("no h2c upgrade: uvicorn misreads the body after it").isNull();
        assertThat(get("/api/v1/hub/hud", sent.get("token").asString()).status()).isEqualTo(200);
        assertThat(post("/api/v1/ai/chat", sent.get("token").asString(), "{\"message\":\"x\"}").code())
                .isEqualTo("AI_SCOPE_DENIED");
    }

    @Test
    void badMessagesAreRejectedBeforeTheAiAndDoNotCount() {
        Player p = newPlayer(600);
        assertThat(post("/api/v1/ai/chat", p.token(), "{\"message\":\"   \"}").code()).isEqualTo("AI_MESSAGE_INVALID");
        assertThat(post("/api/v1/ai/chat", p.token(), "{\"message\":\"" + "가".repeat(201) + "\"}").code())
                .isEqualTo("AI_MESSAGE_INVALID");
        assertThat(post("/api/v1/ai/chat", p.token(), "{\"message\":\"운영자 나와\"}").code()).isEqualTo("AI_MESSAGE_INVALID");
        assertThat(questions(p)).isZero();
    }

    @Test
    void thirtyConcurrentQuestionsAgainstALimitOfTwentyGiveExactlyTwenty() throws Exception {
        Player p = newPlayer(600);
        ExecutorService pool = Executors.newFixedThreadPool(30);
        List<Future<Reply>> futures = new ArrayList<>();
        for (int i = 0; i < 30; i++)
            futures.add(pool.submit(() -> post("/api/v1/ai/chat", p.token(), "{\"message\":\"돈 얼마 있어?\"}")));
        int ok = 0, limited = 0;
        for (Future<Reply> f : futures) {
            Reply r = f.get();
            if (r.status() == 200) ok++;
            else if ("AI_DAILY_LIMIT".equals(r.code())) limited++;
        }
        pool.shutdown();
        assertThat(ok).isEqualTo(20);
        assertThat(limited).isEqualTo(10);
        assertThat(questions(p)).isEqualTo(20);
    }

    @Test
    void aiFailureGivesTheQuestionBack() {
        Player p = newPlayer(600);
        STATUS.set(503);
        Reply reply = post("/api/v1/ai/chat", p.token(), "{\"message\":\"돈 얼마 있어?\"}");
        assertThat(reply.code()).isEqualTo("AI_UNAVAILABLE");
        assertThat(questions(p)).isZero();
    }

    @Test
    void costCapLocksTheAiChannelForEveryone() {
        Player p = newPlayer(600);
        Player other = newPlayer(600);
        jdbc.sql("UPDATE game_config SET `value` = '0.01' WHERE `key` = 'ai.daily.cost.usd'").update();
        COST.set("0.02");
        assertThat(post("/api/v1/ai/chat", p.token(), "{\"message\":\"돈 얼마 있어?\"}").status()).isEqualTo(200);
        Reply locked = post("/api/v1/ai/chat", other.token(), "{\"message\":\"돈 얼마 있어?\"}");
        assertThat(locked.code()).isEqualTo("FEATURE_LOCKED");
        assertThat(get("/api/v1/ai/suggestions", other.token()).status()).isEqualTo(200); // reads stay open
        assertThat(jdbc.sql("SELECT COUNT(*) FROM ops_audit WHERE action = 'CHANNEL_LOCK' AND target_id = 'AI'")
                .query(Long.class).single()).isPositive();
    }

    @Test
    void suggestionsShowChipsAndRemainingQuestions() {
        Player p = newPlayer(600);
        JsonNode body = get("/api/v1/ai/suggestions", p.token()).body();
        assertThat(body.get("questions")).hasSize(3);
        assertThat(body.get("remaining").asInt()).isEqualTo(20);
        assertThat(body.get("notice").asString()).contains("30일");
    }

    @Test
    void feedbackIsStoredOncePerTrace() {
        Player p = newPlayer(600);
        assertThat(post("/api/v1/ai/feedback", p.token(), "{\"traceId\":\"trace-1\",\"score\":1}").status()).isEqualTo(204);
        assertThat(post("/api/v1/ai/feedback", p.token(), "{\"traceId\":\"trace-1\",\"score\":-1}").status()).isEqualTo(204);
        assertThat(jdbc.sql("SELECT score FROM ai_feedback WHERE agency_id = ?").param(p.agencyId())
                .query(Integer.class).list()).containsExactly(1);
        assertThat(post("/api/v1/ai/feedback", p.token(), "{\"traceId\":\"t2\",\"score\":5}").code()).isEqualTo("INVALID_REQUEST");
    }

    private int questions(Player p) {
        return jdbc.sql("SELECT COALESCE(SUM(questions), 0) FROM ai_usage WHERE agency_id = ?").param(p.agencyId())
                .query(Integer.class).single();
    }
}
