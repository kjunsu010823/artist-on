package com.musictycoon.ai;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.time.Instant;
import java.util.List;
import java.util.Map;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.concurrent.atomic.AtomicReference;

import com.musictycoon.common.time.GameClock;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/**
 * Calls the Python AI service (src/ai). Only this server talks to it, with a shared internal token. A small circuit
 * breaker stops calling for a while after repeated failures so players get a quick "try later" instead of waiting.
 */
@Component
public class AiClient {
    private static final Logger log = LoggerFactory.getLogger(AiClient.class);
    static final int OPEN_AFTER = 5;
    static final Duration OPEN_FOR = Duration.ofSeconds(30);

    /** @param game musictycoon or artiston; @param snapshot ARTIST ON state summary from the app (null otherwise) */
    public record Chat(String conversationId, String message, String token, String userKey, String entry, String game,
                       Object snapshot) {
        public Chat(String conversationId, String message, String token, String userKey, String entry) {
            this(conversationId, message, token, userKey, entry, "musictycoon", null);
        }
    }

    public record Evidence(String id, String section) {}

    public record Usage(int calls, long inputTokens, long outputTokens, long cacheReadTokens, double costUsd) {}

    public record Reply(String answer, String outcome, String route, Map<String, String> action, List<Evidence> evidence,
                        List<String> tools, Usage usage, double latencyMs, String traceId, String corpusVersion) {}

    public static class Unavailable extends RuntimeException {
        public Unavailable(String reason) {
            super(reason);
        }
    }

    /** The AI service refused this request's content (422). Not a service failure: the circuit does not count it. */
    public static class Rejected extends Unavailable {
        public Rejected(String reason) {
            super(reason);
        }
    }

    private final URI base;
    private final String internalToken;
    private final Duration timeout;
    private final JsonMapper json;
    private final GameClock clock;
    // HTTP/1.1 only: the JDK default (HTTP/2) adds an h2c Upgrade header on plain http, and uvicorn then reads the
    // request body, sent separately, as a new request (QA-D-011). The AI service is plain http on a private network.
    private final HttpClient http = HttpClient.newBuilder().version(HttpClient.Version.HTTP_1_1)
            .connectTimeout(Duration.ofSeconds(2)).build();
    private final AtomicInteger failures = new AtomicInteger();
    private final AtomicReference<Instant> openUntil = new AtomicReference<>(Instant.MIN);

    AiClient(@Value("${musictycoon.ai.base-url:}") String baseUrl,
             @Value("${musictycoon.ai.internal-token:}") String internalToken,
             @Value("${musictycoon.ai.timeout-seconds:25}") int timeoutSeconds, JsonMapper json, GameClock clock) {
        this.base = baseUrl.isBlank() ? null : URI.create(baseUrl.strip().replaceAll("/+$", "") + "/");
        this.internalToken = internalToken;
        this.timeout = Duration.ofSeconds(timeoutSeconds);
        this.json = json;
        this.clock = clock;
    }

    public boolean configured() {
        return base != null && !internalToken.isBlank();
    }

    public Reply chat(Chat chat) {
        return post("v1/chat", chat, Reply.class);
    }

    public void feedback(String traceId, int score, String reason) {
        try {
            post("v1/feedback", Map.of("traceId", traceId, "score", score, "reason", reason == null ? "" : reason), Map.class);
        } catch (Unavailable e) {
            log.debug("AI feedback not delivered: {}", e.getMessage());
        }
    }

    private <T> T post(String path, Object body, Class<T> type) {
        if (!configured()) throw new Unavailable("not configured");
        if (clock.now().isBefore(openUntil.get())) throw new Unavailable("circuit open");
        HttpRequest request = HttpRequest.newBuilder(base.resolve(path)).timeout(timeout)
                .header("Content-Type", "application/json")
                .header("X-Internal-Token", internalToken)
                .POST(HttpRequest.BodyPublishers.ofString(json.writeValueAsString(body))).build();
        try {
            HttpResponse<String> response = http.send(request, HttpResponse.BodyHandlers.ofString());
            if (response.statusCode() == 422) throw new Rejected("status 422");
            if (response.statusCode() != 200) throw new Unavailable("status " + response.statusCode());
            T value = json.readValue(response.body(), type);
            failures.set(0);
            return value;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
            throw failed("interrupted");
        } catch (Rejected e) {
            throw e;
        } catch (Unavailable e) {
            throw failed(e.getMessage());
        } catch (Exception e) {
            throw failed(e.getClass().getSimpleName());
        }
    }

    private Unavailable failed(String reason) {
        if (failures.incrementAndGet() >= OPEN_AFTER) {
            openUntil.set(clock.now().plus(OPEN_FOR));
            failures.set(0);
            log.warn("AI service failing ({}), pausing calls for {}s", reason, OPEN_FOR.toSeconds());
        }
        return new Unavailable(reason);
    }
}
