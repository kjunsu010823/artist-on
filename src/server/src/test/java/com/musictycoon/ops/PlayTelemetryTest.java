package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.UUID;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.BeforeEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

/** What the app reports, and the pages made from it: traffic, flows, sessions and client health. */
class PlayTelemetryTest extends IntegrationTest {
    private static final String OPS = "/admin/api/ops";
    private static final String REPORT = "/api/v1/telemetry";

    @Autowired
    private Telemetry telemetry;
    @Autowired
    private Traffic traffic;
    @Autowired
    private PlayTracking tracking;
    @Autowired
    private Metrics metrics;
    @Autowired
    private Gate gate;

    @BeforeEach
    void forgetEarlierPlay() {
        jdbc.sql("DELETE FROM play_session").update();
    }

    @Test
    void aReportIsStoredOnceHoweverOftenItIsSent() {
        Player p = newPlayer(1000);
        String session = key();
        String report = report(session, 20_000, "Production",
                event(1, 20_000, "START", "", "", 1800, 0, 0, ""),
                event(2, 20_000, "SCREEN", "Hub", "", 0, 0, 0, ""),
                event(3, 5_000, "TAP", "Studio", "Hub", 0, 0, 0, "곡 제작"),
                event(4, 5_000, "SCREEN", "Production", "Hub", 15_000, 0, 0, ""));
        assertThat(send(p, "android/1.0", report).get("stored").asInt()).isEqualTo(4);
        assertThat(send(p, "android/1.0", report).get("stored").asInt()).isZero();

        JsonNode row = get(OPS + "/sessions?userId=" + p.userId(), createOperator("VIEWER")).body().get(0);
        assertThat(row.get("platform").asString()).isEqualTo("android");
        assertThat(row.get("version").asString()).isEqualTo("1.0");
        assertThat(row.get("screens").asInt()).isEqualTo(2);
        assertThat(row.get("taps").asInt()).isEqualTo(1);
        assertThat(row.get("startMs").asInt()).isEqualTo(1800);
        assertThat(row.get("live").asBoolean()).isTrue();
        assertThat(row.get("screen").asString()).isEqualTo("곡 제작");
        Instant started = Instant.parse(row.get("startedAt").asString());
        assertThat(Duration.between(started, clock.instant())).isBetween(Duration.ofSeconds(19), Duration.ofSeconds(25));
    }

    @Test
    void nobodyWritesIntoAnotherPlayersSession() {
        Player mine = newPlayer(0);
        Player other = newPlayer(0);
        String session = key();
        send(mine, "android/1.0", report(session, 0, "Hub", event(1, 0, "SCREEN", "Hub", "", 0, 0, 0, "")));
        assertThat(send(other, "android/1.0", report(session, 0, "Mail", event(2, 0, "SCREEN", "Mail", "Hub", 0, 0, 0, "")))
                .get("stored").asInt()).isZero();
        assertThat(jdbc.sql("SELECT screen FROM play_session WHERE client_key = ?").param(session).query(String.class).single()).isEqualTo("Hub");
        assertThat(post(REPORT, null, report(session, 0, "Hub")).status()).isEqualTo(401);
        assertThat(post(REPORT, mine.token(), report("not-a-key", 0, "Hub")).status()).isEqualTo(400);
        assertThat(post(REPORT, mine.token(), report(key(), 0, "Hub", event(1, 0, "TYPED_TEXT", "", "", 0, 0, 0, ""))).status()).isEqualTo(400);
    }

    @Test
    void reportsAreNotTrafficAndKeepWorkingDuringMaintenance() {
        Player p = newPlayer(0);
        long before = telemetry.total.window(Instant.now().getEpochSecond(), 300).count;
        send(p, "ios/1.1", report(key(), 0, "Hub"));
        assertThat(telemetry.total.window(Instant.now().getEpochSecond(), 300).count).isEqualTo(before);
        assertThat(telemetry.lastSeen(p.userId())).isNotNull();

        gate.save(Gate.MAINTENANCE, new Gate.Maintenance(true, null, null, "점검", List.of()), adminId());
        gate.refresh();
        try {
            assertThat(get("/api/v1/settings", p.token()).status()).isEqualTo(503);
            assertThat(post(REPORT, p.token(), report(key(), 0, "Hub")).status()).isEqualTo(200);
        } finally {
            jdbc.sql("DELETE FROM ops_setting").update();
            gate.refresh();
        }
    }

    @Test
    void flowsShowWhereSessionsWent() {
        String viewer = createOperator("VIEWER");
        for (int i = 0; i < 3; i++) walk("Hub", "Production", "Hub", "Mail");
        walk("Hub", "Production");
        walk("Hub", "Auction");

        JsonNode overview = get(OPS + "/flows?days=1", viewer).body();
        assertThat(overview.get("sessions").asLong()).isEqualTo(5);
        JsonNode production = row(overview.get("screens"), "id", "Production");
        assertThat(production.get("visits").asLong()).isEqualTo(4);
        assertThat(production.get("exits").asLong()).isEqualTo(1);
        assertThat(production.get("dwell").asDouble()).isEqualTo(10);
        assertThat(production.get("label").asString()).isEqualTo("곡 제작");

        JsonNode path = get(OPS + "/flows/path?days=1&steps=2", viewer).body();
        assertThat(path.get("sessions").asLong()).isEqualTo(5);
        assertThat(link(path, 0, "Hub", "Production")).isEqualTo(4);
        assertThat(link(path, 1, "Production", "(종료)")).isEqualTo(1);
        JsonNode back = get(OPS + "/flows/path?days=1&steps=3&forward=false&start=Mail", viewer).body();
        assertThat(back.get("sessions").asLong()).isEqualTo(3);
        assertThat(link(back, -1, "Hub", "Production")).isEqualTo(3);

        JsonNode funnel = get(OPS + "/flows/funnel?days=1&step=SCREEN:Hub&step=SCREEN:Production&step=SCREEN:Mail", viewer).body();
        assertThat(funnel.get(0).get("sessions").asLong()).isEqualTo(5);
        assertThat(funnel.get(1).get("sessions").asLong()).isEqualTo(4);
        assertThat(funnel.get(2).get("sessions").asLong()).isEqualTo(3);
        assertThat(funnel.get(2).get("medianSeconds").asDouble()).isEqualTo(20);
        assertThat(funnel.get(0).get("lostAt").get(0).get("to").asString()).isEqualTo("FA 경매");
        assertThat(get(OPS + "/flows/funnel?step=SCREEN:Hub", viewer).code()).isEqualTo("BAD_FUNNEL");

        // The database stamps the sign-up itself, while other tests may have moved the game clock.
        jdbc.sql("UPDATE user_account SET created_at = ? WHERE id IN (SELECT user_id FROM play_session)")
                .param(Timestamp.from(clock.instant().minusSeconds(60))).update();
        assertThat(get(OPS + "/flows?days=1&who=NEW", viewer).body().get("sessions").asLong()).isEqualTo(5);
        assertThat(get(OPS + "/flows?days=1&who=RETURNING", viewer).body().get("sessions").asLong()).isZero();
        assertThat(get(OPS + "/flows?days=1&platform=ios", viewer).body().get("sessions").asLong()).isZero();
    }

    @Test
    void quickRepeatedTapsAreSeenAsFrustration() {
        Player p = newPlayer(0);
        send(p, "android/1.0", report(key(), 0, "Gig",
                event(1, 9000, "TAP", "Assign", "Gig", 0, 0, 0, "배정"), event(2, 8700, "TAP", "Assign", "Gig", 0, 0, 0, "배정"),
                event(3, 8400, "TAP", "Assign", "Gig", 0, 0, 0, "배정"), event(4, 1000, "TAP", "Assign", "Gig", 0, 0, 0, "배정")));
        JsonNode button = get(OPS + "/flows?days=1", createOperator("VIEWER")).body().get("buttons").get(0);
        assertThat(button.get("taps").asLong()).isEqualTo(4);
        assertThat(button.get("rage").asLong()).isEqualTo(1);
        assertThat(button.get("caption").asString()).isEqualTo("배정");
    }

    @Test
    void aSessionCanBeReplayedAndACrashIsFoundOnTheNextStart() {
        String viewer = createOperator("VIEWER");
        Player p = newPlayer(1000);
        String first = key();
        send(p, "android/1.0", report(first, 60_000, "Auction", event(1, 60_000, "SCREEN", "Auction", "Hub", 0, 0, 0, ""),
                event(2, 100, "EXCEPTION", "NullReferenceException: x", "Auction", 0, 0, 0, "at AuctionView.Draw")));
        send(p, "android/1.0", report(key(), 0, "Hub", event(1, 0, "CRASH", "", "", 0, 0, 0, first),
                event(2, 0, "PERF", "Hub", "", 900, 24, 310, ""), event(3, 0, "NET", "api", "", 180, 12, 0, ""),
                event(4, 0, "API_ERROR", "GET /api/v1/hub", "Hub", 8000, 0, 0, "NETWORK")));

        long id = jdbc.sql("SELECT id FROM play_session WHERE client_key = ?").param(first).query(Long.class).single();
        JsonNode replay = get(OPS + "/sessions/" + id, viewer).body();
        assertThat(replay.get("session").get("crashed").asBoolean()).isTrue();
        assertThat(replay.get("events").size()).isEqualTo(2);
        assertThat(get(OPS + "/sessions/999999999", viewer).code()).isEqualTo("SESSION_NOT_FOUND");
        assertThat(get(OPS + "/sessions?kind=trouble", viewer).body().size()).isEqualTo(1);
        assertThat(get(OPS + "/sessions?kind=live", viewer).body().size()).isEqualTo(1);

        JsonNode health = get(OPS + "/client?days=1", viewer).body();
        assertThat(health.get("crashes").asLong()).isEqualTo(1);
        assertThat(health.get("crashFree").asDouble()).isEqualTo(50);
        assertThat(health.get("fpsMedian").asDouble()).isEqualTo(24);
        assertThat(health.get("frozenShare").asDouble()).isEqualTo(100);
        assertThat(health.get("problems").get(0).get("name").asString()).isEqualTo("NullReferenceException: x");
        assertThat(health.get("apiProblems").get(0).get("code").asString()).isEqualTo("NETWORK");
        assertThat(health.get("versions").get(0).get("name").asString()).isEqualTo("android 1.0");
        assertThat(metrics.value("client.exceptions_10m")).isEqualTo(1);
        assertThat(metrics.value("client.crash_free")).isEqualTo(100); // two sessions say nothing yet

        JsonNode summary = get(OPS + "/sessions/summary?days=1", viewer).body();
        assertThat(summary.get("sessions").asLong()).isEqualTo(2);
        assertThat(summary.get("users").asLong()).isEqualTo(1);
    }

    @Test
    void trafficIsSplitByChannelVersionAndAnswer() {
        jdbc.sql("DELETE FROM ops_traffic").update();
        jdbc.sql("DELETE FROM ops_minute").update();
        long now = Instant.now().getEpochSecond() / 60 * 60;
        for (int i = 1; i <= 60; i++) {
            minute(now - i * 60L, 600 + i, 50);
            minute(now - 86_400 - i * 60L, 300, 20);
            split(now - i * 60L, "CHANNEL", "STUDIO", 400, 0, 2000);
            split(now - i * 60L, "CHANNEL", "HUB", 200, 2, 1000);
            split(now - i * 60L, "CLIENT", "android 1.0", 600, 2, 3000);
            split(now - i * 60L, "STATUS", "200", 598, 0, 3000);
        }
        String viewer = createOperator("VIEWER");
        JsonNode t = get(OPS + "/traffic?hours=1&backHours=24", viewer).body();
        assertThat(t.get("at").size()).isEqualTo(60);
        assertThat(t.get("line").get("rps").size()).isEqualTo(60);
        assertThat(t.get("compared").get("rps").get(30).asDouble()).isEqualTo(5);
        assertThat(t.get("now").get("rps").get("value").asDouble()).isEqualTo(11);
        assertThat(t.get("now").get("online").get("value").asDouble()).isEqualTo(50);
        assertThat(t.get("before").get("requests").asLong()).isEqualTo(18_000);
        assertThat(t.get("channels").get(0).get("label").asString()).isEqualTo("제작·발매");
        assertThat(t.get("channels").get(1).get("errorRate").asDouble()).isEqualTo(1);
        assertThat(t.get("clients").get(0).get("requests").size()).isEqualTo(60);
        assertThat(t.get("load").size()).isEqualTo(10);
        assertThat(t.get("now").get("bytesOut").asLong()).isEqualTo(60 * 3000);
        for (int hours : new int[] {6, 24, 168, 720}) assertThat(get(OPS + "/traffic?hours=" + hours, viewer).status()).isEqualTo(200);
        assertThat(get(OPS + "/traffic/week", viewer).body().get("cells").size()).isGreaterThanOrEqualTo(1);
    }

    @Test
    void everyRequestIsCountedWithItsSizeAndVersion() throws Exception {
        Player p = newPlayer(0);
        HttpResponse<String> answer = HttpClient.newHttpClient().send(HttpRequest.newBuilder(URI.create("http://127.0.0.1:" + port + "/api/v1/settings"))
                .header("Authorization", "Bearer " + p.token()).header("X-App", "android/9.9").GET().build(), HttpResponse.BodyHandlers.ofString());
        RollingSeries.Totals counted = telemetry.clients().get("android 9.9").window(Instant.now().getEpochSecond(), 120);
        assertThat(counted.count).isEqualTo(1);
        assertThat(counted.bytesOut).isEqualTo(answer.body().getBytes(java.nio.charset.StandardCharsets.UTF_8).length);
        assertThat(TelemetryFilter.client("<script>")).isEqualTo(Telemetry.UNKNOWN_CLIENT);
        assertThat(TelemetryFilter.client(null)).isEqualTo(Telemetry.UNKNOWN_CLIENT);
        traffic.store();
    }

    @Test
    void theSnapshotSaysWhoIsWhere() {
        Player p = newPlayer(0);
        send(p, "android/1.0", report(key(), 0, "Room.Studio"));
        assertThat(flows().present()).anySatisfy(s -> {
            assertThat(s.room()).isEqualTo("STUDIO");
            assertThat(s.players()).isEqualTo(1);
        });
        clock.advance(Duration.ofSeconds(PlayTracking.LIVE_SECONDS + 5));
        assertThat(flows().present()).isEmpty();
    }

    @Test
    void oldPlayIsDeleted() {
        Player p = newPlayer(0);
        String session = key();
        send(p, "android/1.0", report(session, 0, "Hub", event(1, 0, "SCREEN", "Hub", "", 0, 0, 0, "")));
        jdbc.sql("UPDATE play_event SET `at` = ?").param(Timestamp.from(clock.instant().minus(Duration.ofDays(31)))).update();
        tracking.clean();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM play_event").query(Long.class).single()).isZero();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM play_session").query(Long.class).single()).isEqualTo(1);
    }

    @Test
    void theWeekIsMadeOfNewStayingAndReturningPlayers() {
        LocalDate d = LocalDate.of(2026, 12, 20);
        Map<LocalDate, Set<Long>> logins = new HashMap<>();
        logins.put(d, Set.of(1L, 2L, 3L));          // this week
        logins.put(d.minusDays(8), Set.of(2L, 4L)); // the week before
        logins.put(d.minusDays(15), Set.of(3L));
        Analytics.Growth g = Analytics.growth(logins, Map.of(1L, d.minusDays(1)), d, d).get(0);
        assertThat(g).isEqualTo(new Analytics.Growth(d, 1, 1, 1, 1));
    }

    @Autowired
    private Flows flows;

    private Flows flows() {
        return flows;
    }

    /** A session of ten seconds per screen. */
    private void walk(String... screens) {
        List<String> events = new ArrayList<>();
        for (int i = 0; i < screens.length; i++)
            events.add(event(i + 1, (screens.length - i) * 10_000L, "SCREEN", screens[i], i == 0 ? "" : screens[i - 1], 0, 0, 0, ""));
        send(newPlayer(0), "android/1.0", report(key(), 0, screens[screens.length - 1], events.toArray(String[]::new)));
    }

    private void minute(long second, int requests, int online) {
        jdbc.sql("""
                        INSERT INTO ops_minute (minute_at, instance, requests, client_errors, server_errors, p50_ms, p95_ms, p99_ms, sql_count,
                                                online, heap_mb, cpu, db_active) VALUES (?, 'test', ?, 0, 0, 5, 20, 40, 0, ?, 0, 0, 0)
                        """).params(Timestamp.from(Instant.ofEpochSecond(second)), requests, online).update();
    }

    private void split(long second, String dim, String name, int requests, int errors, int bytes) {
        jdbc.sql("INSERT INTO ops_traffic VALUES (?, 'test', ?, ?, ?, 0, ?, 20, 0, ?)")
                .params(Timestamp.from(Instant.ofEpochSecond(second)), dim, name, requests, errors, bytes).update();
    }

    private long adminId() {
        createOperator("ADMIN");
        return jdbc.sql("SELECT MAX(id) FROM admin_user").query(Long.class).single();
    }

    private JsonNode send(Player p, String app, String report) {
        try {
            HttpResponse<String> answer = HttpClient.newHttpClient().send(HttpRequest.newBuilder(URI.create("http://127.0.0.1:" + port + REPORT))
                    .header("Authorization", "Bearer " + p.token()).header("X-App", app).header("Content-Type", "application/json")
                    .POST(HttpRequest.BodyPublishers.ofString(report)).build(), HttpResponse.BodyHandlers.ofString());
            assertThat(answer.statusCode()).as(answer.body()).isEqualTo(200);
            return new tools.jackson.databind.ObjectMapper().readTree(answer.body());
        } catch (java.io.IOException | InterruptedException e) {
            throw new IllegalStateException(e);
        }
    }

    private static String key() {
        return UUID.randomUUID().toString().replace("-", "");
    }

    private static String report(String session, long playMs, String screen, String... events) {
        return """
                {"session":"%s","playMs":%d,"foreground":true,"screen":"%s","device":"Galaxy S23+","os":"Android 16","events":[%s]}"""
                .formatted(session, playMs, screen, String.join(",", events));
    }

    private static String event(int seq, long ago, String kind, String name, String prev, int ms, double value, int extra, String detail) {
        return "{\"seq\":%d,\"ago\":%d,\"kind\":\"%s\",\"name\":\"%s\",\"prev\":\"%s\",\"ms\":%d,\"value\":%s,\"extra\":%d,\"detail\":\"%s\"}"
                .formatted(seq, ago, kind, name, prev, ms, value, extra, detail);
    }

    private static long link(JsonNode path, int step, String from, String to) {
        for (JsonNode l : path.get("links"))
            if (l.get("step").asInt() == step && l.get("from").asString().equals(from) && l.get("to").asString().equals(to))
                return l.get("count").asLong();
        return 0;
    }

    private static JsonNode row(JsonNode rows, String key, String value) {
        for (JsonNode r : rows) if (r.get(key).asString().equals(value)) return r;
        throw new AssertionError(value + " is not in " + rows);
    }
}
