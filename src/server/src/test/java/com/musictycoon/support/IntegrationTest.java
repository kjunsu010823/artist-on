package com.musictycoon.support;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.util.Map;
import java.util.concurrent.atomic.AtomicInteger;

import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.SpringBootTest;
import org.springframework.boot.test.web.server.LocalServerPort;
import org.springframework.context.annotation.Import;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.security.crypto.password.PasswordEncoder;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/** Base for tests against the running server and the MySQL container. Rows are shared, so names stay unique. */
@SpringBootTest(webEnvironment = SpringBootTest.WebEnvironment.RANDOM_PORT,
        properties = {"musictycoon.jobs.enabled=false", "musictycoon.dev.fixtures=true"})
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
    @Autowired
    protected PasswordEncoder passwords;

    private final HttpClient http = HttpClient.newHttpClient();

    public record Reply(int status, JsonNode body) {
        public String code() {
            return body == null || !body.has("code") ? null : body.get("code").asString();
        }
    }

    /** A logged-in guest with an agency. */
    public record Player(long userId, long agencyId, String token, String guestKey) {}

    protected Reply get(String path, String token) {
        return send(HttpRequest.newBuilder(uri(path)).GET(), token);
    }

    protected Reply post(String path, String token, String json) {
        return send(HttpRequest.newBuilder(uri(path)).header("Content-Type", "application/json")
                .POST(json == null ? HttpRequest.BodyPublishers.noBody() : HttpRequest.BodyPublishers.ofString(json)), token);
    }

    protected Reply put(String path, String token, String json) {
        return send(HttpRequest.newBuilder(uri(path)).header("Content-Type", "application/json")
                .PUT(HttpRequest.BodyPublishers.ofString(json)), token);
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

    protected Player newPlayer(long currency) {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        long userId = created.get("userId").asLong();
        return new Player(userId, createAgency(userId, currency), created.get("accessToken").asString(),
                created.get("guestKey").asString());
    }

    /** Completed onboarding requires a verifiable opening balance before any idle credit. */
    protected Player fundedPlayer(long currency) {
        Player p = newPlayer(currency);
        if (currency > 0) jdbc.sql("""
                INSERT INTO currency_ledger (agency_id,delta,balance_after,reason,ref_type,ref_id)
                VALUES (?, ?, ?, 'START_FUNDS', 'agency', ?)
                """).params(p.agencyId(), currency, currency, p.agencyId()).update();
        return p;
    }

    /** Logs the same guest in again: tests that move the clock past an hour need a fresh token. */
    protected Player relogin(Player p) {
        String token = post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"" + p.guestKey() + "\"}")
                .body().get("accessToken").asString();
        return new Player(p.userId(), p.agencyId(), token, p.guestKey());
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

    /** An owned artist with experience per session code; sessions not listed get 0. Limit rank 3 everywhere. */
    protected long createArtist(long agencyId, Map<String, Integer> exp) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO artist (owner_agency_id, name, origin, potential_grade) VALUES (?, ?, 'RECRUIT', 'A')")
                .params(agencyId, "아티스트" + SEQ.incrementAndGet()).update(keys);
        long artistId = keys.getKey().longValue();
        jdbc.sql("""
                        INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank)
                        SELECT ?, id, 0, 3 FROM session
                        """).param(artistId).update();
        exp.forEach((code, value) -> jdbc.sql("""
                        UPDATE artist_skill SET exp = ? WHERE artist_id = ? AND session_id = (SELECT id FROM session WHERE code = ?)
                        """).params(value, artistId, code).update());
        return artistId;
    }

    protected long sessionId(String code) {
        return jdbc.sql("SELECT id FROM session WHERE code = ?").param(code).query(Long.class).single();
    }

    protected long genreId(String code) {
        return jdbc.sql("SELECT id FROM genre WHERE code = ?").param(code).query(Long.class).single();
    }

    protected long balance(long agencyId) {
        return jdbc.sql("SELECT currency FROM agency WHERE id = ?").param(agencyId).query(Long.class).single();
    }

    protected String createOperator(String role) {
        String login = "op" + SEQ.incrementAndGet() + role.toLowerCase();
        jdbc.sql("INSERT INTO admin_user (login_id, password_hash, role) VALUES (?, ?, ?)")
                .params(login, passwords.encode("password-1234"), role).update();
        return post("/admin/api/auth/login", null,
                "{\"loginId\":\"" + login + "\",\"password\":\"password-1234\"}").body().get("accessToken").asString();
    }
}
