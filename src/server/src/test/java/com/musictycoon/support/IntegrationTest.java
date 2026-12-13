package com.musictycoon.support;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.util.concurrent.atomic.AtomicInteger;

import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.web.server.LocalServerPort;
import org.springframework.context.annotation.Import;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** Base for tests against the running server and the MySQL container. Rows are shared, so names stay unique. */
@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT)
@Import(TestInfra.class)
public abstract class IntegrationTest {
    private static final AtomicInteger SEQ = new AtomicInteger();
    protected static final JsonMapper JSON = JsonMapper.builder().build();

    @LocalServerPort
    protected int port;
    @Autowired
    protected JdbcClient jdbc;
    @Autowired
    protected TestInfra.MovableClock clock;

    private final HttpClient http = HttpClient.newHttpClient();

    public record Reply(int status, JsonNode body) {}

    protected Reply get(String path, String token) {
        return send(HttpRequest.newBuilder(uri(path)).GET(), token);
    }

    protected Reply post(String path, String token, String json) {
        HttpRequest.BodyPublisher body = json == null
                ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(json);
        return send(HttpRequest.newBuilder(uri(path)).header("Content-Type", "application/json").POST(body), token);
    }

    private Reply send(HttpRequest.Builder request, String token) {
        if (token != null) request.header("Authorization", "Bearer " + token);
        try {
            HttpResponse<String> response = http.send(request.build(), HttpResponse.BodyHandlers.ofString());
            String text = response.body();
            return new Reply(response.statusCode(), text == null || text.isBlank() ? null : JSON.readTree(text));
        } catch (java.io.IOException | InterruptedException e) {
            throw new IllegalStateException(e);
        }
    }

    private URI uri(String path) {
        return URI.create("http://127.0.0.1:" + port + path);
    }

    /** Agency rows belong to Seyoung's feature; tests insert them directly until agency creation exists. */
    protected long createAgency(long userId, long currency) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO agency (user_id, name, currency) VALUES (?, ?, ?)")
                .params(userId, "테스트" + SEQ.incrementAndGet(), currency)
                .update(keys);
        return keys.getKey().longValue();
    }

    protected long createUser() {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO user_account (provider, provider_uid) VALUES ('GUEST', ?)")
                .param("test-" + SEQ.incrementAndGet() + "-" + System.nanoTime())
                .update(keys);
        return keys.getKey().longValue();
    }
}
