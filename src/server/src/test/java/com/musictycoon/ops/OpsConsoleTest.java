package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;

import java.io.BufferedReader;
import java.io.InputStreamReader;
import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.nio.charset.StandardCharsets;
import java.sql.Timestamp;
import java.time.Duration;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

class OpsConsoleTest extends IntegrationTest {
    private static final String OPS = "/admin/api/ops";

    @Autowired
    private Gate gate;
    @Autowired
    private BalancePatches patches;
    @Autowired
    private Campaigns campaigns;
    @Autowired
    private RiskDetector risks;
    @Autowired
    private Alerts alerts;
    @Autowired
    private OpsAudit audit;
    @Autowired
    private MinuteHistory history;
    @Autowired
    private LiveHub live;
    @Autowired
    private Metrics metrics;

    @AfterEach
    void openTheGameAgain() {
        jdbc.sql("DELETE FROM ops_setting").update();
        gate.refresh();
    }

    // ---- watching ----

    @Test
    void measuresEveryPlayerRequestWithItsSql() {
        String viewer = createOperator("VIEWER");
        Player p = newPlayer(1000);
        for (int i = 0; i < 5; i++) assertThat(get("/api/v1/settings", p.token()).status()).isEqualTo(200);
        assertThat(post("/api/v1/mail/999999/claim", p.token(), "{}").status()).isEqualTo(404);

        JsonNode snapshot = get(OPS + "/snapshot", viewer).body();
        assertThat(snapshot.get("onlineNow").asLong()).isGreaterThanOrEqualTo(1);
        assertThat(snapshot.get("channels").size()).isEqualTo(10); // nine game channels + AI (FR-021)
        assertThat(snapshot.get("server").get("dbMax").asInt()).isGreaterThan(0);
        assertThat(snapshot.get("game").get("supply").asLong()).isGreaterThanOrEqualTo(1000);

        JsonNode settings = row(get(OPS + "/apm?minutes=5", viewer).body().get("routes"), "route", "/api/v1/settings");
        assertThat(settings.get("count").asLong()).isGreaterThanOrEqualTo(5);
        assertThat(settings.get("sqlPerRequest").asDouble()).isGreaterThanOrEqualTo(1);

        JsonNode failed = get(OPS + "/traces?kind=errors", viewer).body().get(0);
        assertThat(failed.get("route").asString()).isEqualTo("/api/v1/mail/{mailId}/claim");
        assertThat(failed.get("status").asInt()).isEqualTo(404);
        assertThat(failed.get("userId").asLong()).isEqualTo(p.userId());
        assertThat(failed.get("errorCode").asString()).isNotBlank();
        assertThat(failed.get("spans").size()).isGreaterThanOrEqualTo(1);
        assertThat(get(OPS + "/sql", viewer).body().toString()).doesNotContain(p.guestKey());

        history.store();
        for (String page : List.of("/history", "/history?hours=24", "/jobs", "/database", "/errors", "/alerts", "/incidents",
                "/economy", "/players", "/activity", "/audit/activity", "/auctions", "/content", "/search?sort=risk", "/risks", "/audit", "/control", "/balance",
                "/patches", "/campaigns", "/players/" + p.userId()))
            assertThat(get(OPS + page, viewer).status()).as(page).isEqualTo(200);
        assertThat(get(OPS + "/snapshot", p.token()).status()).isEqualTo(401);
    }

    @Test
    void theTimelineHasOneValuePerFinishedMinute() {
        JsonNode line = get(OPS + "/apm/timeline", createOperator("VIEWER")).body();
        assertThat(line.get("at").size()).isEqualTo(59);
        assertThat(line.get("latency").size()).isEqualTo(59);
        assertThat(line.get("latency").get(0).size()).isEqualTo(line.get("latencyEdges").size() + 1);
        assertThat(line.get("channels").size()).isEqualTo(10); // nine game channels + AI (FR-021)
        assertThat(line.get("channels").get(0).get("p95").size()).isEqualTo(59);
    }

    @Test
    void theLorenzCurveShowsHowMoneyIsShared() {
        assertThat(Analytics.lorenz(new long[] {5, 5, 5, 5})).startsWith(0.0).contains(50.0).endsWith(100.0).hasSize(21);
        assertThat(Analytics.lorenz(new long[] {0, 0, 0, 10}).get(10)).isZero();
        assertThat(Analytics.lorenz(new long[0])).hasSize(21);
    }

    @Test
    void streamsASnapshotAndNewGameEvents() throws Exception {
        String viewer = createOperator("VIEWER");
        live.sendEvents(); // remembers where the tables end now
        HttpResponse<java.io.InputStream> stream = HttpClient.newHttpClient().send(
                HttpRequest.newBuilder(URI.create("http://127.0.0.1:" + port + OPS + "/live"))
                        .header("Authorization", "Bearer " + viewer).GET().build(), HttpResponse.BodyHandlers.ofInputStream());
        assertThat(stream.statusCode()).isEqualTo(200);
        Player p = newPlayer(0);
        live.sendEvents();
        try (BufferedReader reader = new BufferedReader(new InputStreamReader(stream.body(), StandardCharsets.UTF_8))) {
            List<String> lines = new ArrayList<>();
            String line;
            while ((line = reader.readLine()) != null) {
                lines.add(line);
                if (line.startsWith("data:") && line.contains("\"SIGN_UP:" + p.userId() + "\"")) break;
            }
            assertThat(lines).anyMatch(l -> l.equals("event:hello")).anyMatch(l -> l.equals("event:events"));
        }
        // a second poll does not repeat the same event
        assertThat(live.viewers()).isLessThanOrEqualTo(1);
    }

    @Test
    void anIncidentOpensOnceIsAcknowledgedAndClosesWhenTheValueIsNormal() {
        String operator = createOperator("OPERATOR");
        jdbc.sql("UPDATE ops_alert_rule SET enabled = FALSE").update();
        Reply rule = post(OPS + "/alerts", operator, """
                {"name":"접속자 감지","metric":"player.online","comparator":"LT","threshold":1000000,"forSeconds":30,"severity":"WARN","enabled":true}""");
        assertThat(rule.status()).isEqualTo(200);
        long id = rule.body().get("id").asLong();

        alerts.evaluate();
        assertThat(open(id)).isEmpty(); // not long enough yet
        clock.advance(Duration.ofSeconds(31));
        alerts.evaluate();
        alerts.evaluate();
        assertThat(open(id)).hasSize(1);
        long incident = open(id).get(0);

        assertThat(post(OPS + "/incidents/" + incident + "/ack", operator, null).body().get("status").asString()).isEqualTo("ACK");
        assertThat(post(OPS + "/incidents/" + incident + "/ack", operator, null).code()).isEqualTo("INCIDENT_NOT_OPEN");
        assertThat(post(OPS + "/incidents/" + incident + "/notes", operator, "{\"body\":\"원인 확인 중\"}").status()).isEqualTo(200);

        assertThat(put(OPS + "/alerts/" + id, operator, """
                {"name":"접속자 감지","metric":"player.online","comparator":"LT","threshold":-1,"forSeconds":0,"severity":"WARN","enabled":true}""")
                .status()).isEqualTo(200);
        alerts.evaluate();
        clock.advance(Duration.ofSeconds(61));
        alerts.evaluate();
        JsonNode detail = get(OPS + "/incidents/" + incident, operator).body();
        assertThat(detail.get("incident").get("status").asString()).isEqualTo("RESOLVED");
        assertThat(detail.get("notes").size()).isEqualTo(4);
        assertThat(post(OPS + "/alerts", operator, """
                {"name":"x","metric":"no.such","comparator":"GT","threshold":1,"forSeconds":0,"severity":"WARN","enabled":true}""").code())
                .isEqualTo("METRIC_UNKNOWN");
        jdbc.sql("UPDATE ops_alert_rule SET enabled = FALSE WHERE id = ?").param(id).update();
    }

    /**
     * QA-D-002: the rules run in the worker, which serves no player. What an api process measured reaches them through
     * the minute rows every process writes, so 10% of 5xx on "another" process opens the error rate incident.
     */
    @Test
    void alertRulesSeeWhatEveryProcessMeasured() {
        String operator = createOperator("OPERATOR");
        jdbc.sql("UPDATE ops_alert_rule SET enabled = FALSE").update();
        // The last two complete minutes and the one filling, so a minute ending during the test changes nothing.
        long now = java.time.Instant.now().getEpochSecond() / 60 * 60;
        for (long at = now - 120; at <= now; at += 60)
            jdbc.sql("""
                    INSERT INTO ops_minute (minute_at, instance, requests, client_errors, server_errors, p50_ms, p95_ms, p99_ms,
                                            sql_count, online, heap_mb, cpu, db_active, heap_max_mb, db_max, error_logs)
                    VALUES (?, 'api-elsewhere', 100000, 0, 10000, 20, 50, 90, 0, 7, 300, 0.5, 9, 400, 10, 3)
                    """).param(Timestamp.from(java.time.Instant.ofEpochSecond(at))).update();
        try {
            metrics.forgetFleet();
            Metrics.Fleet fleet = metrics.fleet();
            assertThat(fleet.errorRate()).isGreaterThan(5); // other test traffic in the window only dilutes it a little
            assertThat(fleet.errorLogs()).isGreaterThanOrEqualTo(3);
            assertThat(fleet.poolUsage()).isGreaterThanOrEqualTo(90);
            assertThat(fleet.heapUsage()).isGreaterThanOrEqualTo(75);

            Reply rule = post(OPS + "/alerts", operator, """
                    {"name":"서버 오류율 (시험)","metric":"http.error_rate","comparator":"GT","threshold":2,"forSeconds":0,"severity":"CRIT","enabled":true}""");
            long id = rule.body().get("id").asLong();
            alerts.evaluate();
            assertThat(open(id)).hasSize(1);
            jdbc.sql("UPDATE ops_alert_rule SET enabled = FALSE WHERE id = ?").param(id).update();
            alerts.evaluate();
        } finally {
            jdbc.sql("DELETE FROM ops_minute WHERE instance = 'api-elsewhere'").update();
            metrics.forgetFleet();
        }
    }

    private List<Long> open(long rule) {
        return jdbc.sql("SELECT id FROM ops_incident WHERE rule_id = ? AND status <> 'RESOLVED'").param(rule).query(Long.class).list();
    }

    // ---- switches ----

    @Test
    void maintenanceStopsEveryoneExceptTesters() {
        String operator = createOperator("OPERATOR");
        Player tester = newPlayer(0);
        Player other = newPlayer(0);
        assertThat(put(OPS + "/control/maintenance", createOperator("VIEWER"), "{\"enabled\":true}").status()).isEqualTo(403);
        Reply on = put(OPS + "/control/maintenance", operator, "{\"enabled\":true,\"message\":\"정기 점검 중입니다.\",\"allowUserIds\":["
                + tester.userId() + "],\"endsAt\":\"" + clock.instant().plus(1, ChronoUnit.HOURS) + "\"}");
        assertThat(on.body().get("active").asBoolean()).isTrue();

        Reply refused = get("/api/v1/settings", other.token());
        assertThat(refused.status()).isEqualTo(503);
        assertThat(refused.code()).isEqualTo("MAINTENANCE");
        assertThat(refused.body().get("message").asString()).startsWith("정기 점검 중입니다. (").endsWith("종료 예정)");
        assertThat(post("/api/v1/auth/guest", null, null).code()).isEqualTo("MAINTENANCE");
        assertThat(get("/api/v1/settings", tester.token()).status()).isEqualTo(200);
        assertThat(get("/actuator/health", null).status()).isEqualTo(200);

        clock.advance(Duration.ofMinutes(61)); // it ends by itself
        assertThat(post("/api/v1/auth/guest", null, null).status()).isEqualTo(201);
    }

    @Test
    void aLockedChannelRefusesNewWorkButKeepsScreensOpen() {
        String operator = createOperator("OPERATOR");
        Player p = newPlayer(1000);
        assertThat(put(OPS + "/control/channels/TRAINING", operator, "{\"locked\":true,\"message\":\"훈련을 점검하고 있어요.\"}").status())
                .isEqualTo(200);
        assertThat(put(OPS + "/control/channels/ACCOUNT", operator, "{\"locked\":true}").status()).isEqualTo(200);
        Reply training = post("/api/v1/trainings", p.token(), "{\"artistId\":1,\"sessionId\":1}");
        assertThat(training.code()).isEqualTo("FEATURE_LOCKED");
        assertThat(training.body().get("message").asString()).isEqualTo("훈련을 점검하고 있어요.");
        assertThat(get("/api/v1/trainings", p.token()).status()).isEqualTo(200);
        assertThat(post("/api/v1/auth/guest", null, null).code()).isEqualTo("FEATURE_LOCKED");
        assertThat(relogin(p).token()).isNotBlank(); // players who already have an account still get in

        // refusing on purpose is not a server error: it must not raise an alarm
        JsonNode route = row(get(OPS + "/apm?minutes=5", operator).body().get("routes"), "route", "/api/v1/trainings");
        assertThat(route.get("serverErrorRate").asDouble()).isZero();

        put(OPS + "/control/channels/TRAINING", operator, "{\"locked\":false}");
        assertThat(post("/api/v1/trainings", p.token(), "{\"artistId\":1,\"sessionId\":1}").code()).isNotEqualTo("FEATURE_LOCKED");
        assertThat(get(OPS + "/control", operator).body().toString()).contains("\"id\":\"ACCOUNT\"");
        assertThat(put(OPS + "/control/channels/HUB", operator, "{\"locked\":true}").status()).isEqualTo(404);
    }

    // ---- balance ----

    @Test
    void aPatchNeedsASecondOperatorAndCanBeRolledBack() {
        String author = createOperator("OPERATOR");
        String reviewer = createOperator("OPERATOR");
        long song = jdbc.sql("SELECT id FROM song ORDER BY id LIMIT 1").query(Long.class).single();
        String score = jdbc.sql("SELECT required_score FROM song WHERE id = ?").param(song).query(String.class).single();
        Reply created = post(OPS + "/patches", author, """
                {"title":"훈련 완화","note":"초반이 빡빡함","changes":[
                  {"target":"config:training.cost","newValue":"40"},
                  {"target":"config:production.cost","newValue":"100, 170, 240, 300"},
                  {"target":"song:%d:required_score","newValue":"60"}]}""".formatted(song));
        assertThat(created.status()).isEqualTo(200);
        long id = created.body().get("id").asLong();
        assertThat(post(OPS + "/patches/" + id + "/approve", reviewer, "{}").code()).isEqualTo("PATCH_STATUS");
        assertThat(post(OPS + "/patches/" + id + "/submit", reviewer, "{}").code()).isEqualTo("PATCH_NOT_AUTHOR");
        assertThat(post(OPS + "/patches/" + id + "/submit", author, "{\"forecast\":\"{}\"}").status()).isEqualTo(200);
        assertThat(post(OPS + "/patches/" + id + "/approve", author, "{\"note\":\"내가 승인\"}").code()).isEqualTo("PATCH_SELF_REVIEW");
        assertThat(config("training.cost")).isEqualTo("50");

        assertThat(post(OPS + "/patches/" + id + "/approve", reviewer, "{}").body().get("status").asString()).isEqualTo("APPLIED");
        assertThat(config("training.cost")).isEqualTo("40");
        assertThat(config("production.cost")).isEqualTo("100,170,240,300");
        assertThat(jdbc.sql("SELECT required_score FROM song WHERE id = ?").param(song).query(Integer.class).single()).isEqualTo(60);
        assertThat(get(OPS + "/patches/" + id + "/impact", reviewer).status()).isEqualTo(200);

        Reply back = post(OPS + "/patches/" + id + "/rollback", reviewer, "{\"reason\":\"지표 악화\"}");
        assertThat(back.body().get("status").asString()).isEqualTo("APPLIED");
        assertThat(config("training.cost")).isEqualTo("50");
        assertThat(jdbc.sql("SELECT required_score FROM song WHERE id = ?").param(song).query(String.class).single()).isEqualTo(score);
        assertThat(get(OPS + "/patches/" + id, reviewer).body().get("status").asString()).isEqualTo("ROLLED_BACK");
    }

    @Test
    void aScheduledPatchWaitsAndStopsWhenAValueMovedMeanwhile() {
        String admin = createOperator("ADMIN");
        long id = submitted(admin, "config:training.exp", "90");
        assertThat(post(OPS + "/patches/" + id + "/approve", admin, "{}").code()).isEqualTo("PATCH_SOLO_REASON");
        assertThat(post(OPS + "/patches/" + id + "/approve", admin, "{\"note\":\"혼자 근무 중\",\"applyAt\":\"" + clock.instant().minusSeconds(5) + "\"}")
                .code()).isEqualTo("APPLY_AT_PAST");
        assertThat(post(OPS + "/patches/" + id + "/approve", admin, "{\"note\":\"혼자 근무 중\",\"applyAt\":\"" + clock.instant().plusSeconds(600) + "\"}")
                .body().get("status").asString()).isEqualTo("SCHEDULED");
        patches.applyDue();
        assertThat(config("training.exp")).isEqualTo("80");

        jdbc.sql("UPDATE game_config SET `value` = '85' WHERE `key` = 'training.exp'").update();
        clock.advance(Duration.ofMinutes(11));
        patches.applyDue();
        JsonNode failed = get(OPS + "/patches/" + id, admin).body();
        assertThat(failed.get("status").asString()).isEqualTo("FAILED");
        assertThat(failed.get("failure").asString()).contains("training.exp");
        assertThat(config("training.exp")).isEqualTo("85");
        jdbc.sql("UPDATE game_config SET `value` = '80' WHERE `key` = 'training.exp'").update();
    }

    @Test
    void valuesTheGameCannotReadAreRefused() {
        String operator = createOperator("OPERATOR");
        Map<String, String> wrong = Map.ofEntries(Map.entry("config:production.cost", "100,180,250"),
                Map.entry("config:production.minutes", "3,4,x,6"), Map.entry("config:artist.rank.exp", "0,480,120,1200"),
                Map.entry("config:agency.level.exp", "10,100,300,600,1000"), Map.entry("config:auction.grade.weights", "30,50,30"),
                Map.entry("config:streak.max", "1.5"), Map.entry("config:auction.duration.seconds", "900"),
                Map.entry("config:training.cost", "0"), Map.entry("config:facility.office.cost", "0,0,1800"),
                Map.entry("config:artist.first.exp", "50"), Map.entry("config:auction.hours", "9,9,14"),
                Map.entry("config:training.seconds", ""), Map.entry("config:agency.name.banned", "x"),
                Map.entry("gig:1:kind", "1"));
        wrong.forEach((target, value) -> assertThat(post(OPS + "/patches", operator,
                "{\"title\":\"x\",\"changes\":[{\"target\":\"" + target + "\",\"newValue\":\"" + value + "\"}]}").status())
                .as(target).isEqualTo(400));
        // every current value is itself valid, so any single field can be edited
        for (JsonNode v : get(OPS + "/balance", operator).body())
            if (!v.get("spec").has("lock"))
                assertThat(BalanceCatalog.problem(spec(v.get("spec").get("target").asString()), v.get("value").asString())).isNull();
    }

    @Autowired
    private BalanceCatalog catalog;

    private BalanceCatalog.Spec spec(String target) {
        return catalog.values().stream().map(BalanceCatalog.Value::spec).filter(s -> s.target().equals(target)).findFirst().orElseThrow();
    }

    private long submitted(String token, String target, String value) {
        long id = post(OPS + "/patches", token, "{\"title\":\"예약\",\"changes\":[{\"target\":\"" + target + "\",\"newValue\":\"" + value + "\"}]}")
                .body().get("id").asLong();
        assertThat(post(OPS + "/patches/" + id + "/submit", token, "{}").status()).isEqualTo(200);
        return id;
    }

    private String config(String key) {
        return jdbc.sql("SELECT `value` FROM game_config WHERE `key` = ?").param(key).query(String.class).single();
    }

    // ---- campaigns ----

    @Test
    void aCampaignReachesEachAgencyOnceAndThePlayerCanClaimIt() {
        String operator = createOperator("OPERATOR");
        Player a = newPlayer(100);
        Player b = newPlayer(100);
        Player banned = newPlayer(100);
        jdbc.sql("UPDATE user_account SET status = 'BANNED' WHERE id = ?").param(banned.userId()).update();
        String segment = "{\"agencyIds\":[" + a.agencyId() + "," + b.agencyId() + "," + banned.agencyId() + "]}";
        assertThat(post(OPS + "/campaigns/preview", operator, "{\"segment\":" + segment + ",\"currencyAmount\":300}").body()
                .get("totalCurrency").asLong()).isEqualTo(600);
        Reply created = post(OPS + "/campaigns", operator, "{\"kind\":\"MAIL\",\"title\":\"점검 보상\",\"currencyAmount\":300,\"itemQty\":0,"
                + "\"reason\":\"12/16 점검\",\"segment\":" + segment + "}");
        assertThat(created.status()).isEqualTo(200);
        long id = created.body().get("id").asLong();
        campaigns.sendDue();
        campaigns.sendDue();
        assertThat(count("SELECT COUNT(*) FROM mail WHERE source_type = 'ops_campaign_target' AND agency_id IN (" + a.agencyId()
                + "," + b.agencyId() + "," + banned.agencyId() + ")")).isEqualTo(2);

        JsonNode mail = get("/api/v1/mail", a.token()).body().get("mails").get(0);
        assertThat(mail.get("title").asString()).isEqualTo("점검 보상");
        assertThat(post("/api/v1/mail/" + mail.get("mailId").asLong() + "/claim", a.token(), "{}").status()).isEqualTo(200);
        assertThat(balance(a.agencyId())).isEqualTo(400);
        JsonNode done = row(get(OPS + "/campaigns", operator).body(), "id", Long.toString(id));
        assertThat(done.get("status").asString()).isEqualTo("DONE");
        assertThat(done.get("sentCount").asInt()).isEqualTo(2);
        assertThat(done.get("claimedCount").asInt()).isEqualTo(1);

        post(OPS + "/campaigns", operator, "{\"kind\":\"NOTICE\",\"title\":\"업데이트 안내\",\"body\":\"새 곡이 들어왔어요\",\"currencyAmount\":0,"
                + "\"itemQty\":0,\"reason\":\"공지\",\"segment\":" + segment + "}");
        campaigns.sendDue();
        assertThat(get("/api/v1/notifications", b.token()).body().toString()).contains("업데이트 안내. 새 곡이 들어왔어요");
        assertThat(post(OPS + "/campaigns", operator, "{\"kind\":\"MAIL\",\"title\":\"빈 우편\",\"currencyAmount\":0,\"itemQty\":0,\"reason\":\"x\"}")
                .code()).isEqualTo("CAMPAIGN_INVALID");
    }

    @Test
    void aScheduledCampaignCanBeCancelledBeforeItStarts() {
        String operator = createOperator("OPERATOR");
        Player p = newPlayer(0);
        long id = post(OPS + "/campaigns", operator, "{\"kind\":\"NOTICE\",\"title\":\"예약 공지\",\"currencyAmount\":0,\"itemQty\":0,\"reason\":\"x\","
                + "\"segment\":{\"agencyIds\":[" + p.agencyId() + "]},\"sendAt\":\"" + clock.instant().plusSeconds(3600) + "\"}").body().get("id").asLong();
        campaigns.sendDue();
        assertThat(count("SELECT COUNT(*) FROM notification WHERE agency_id = " + p.agencyId())).isZero();
        assertThat(post(OPS + "/campaigns/" + id + "/cancel", operator, null).body().get("status").asString()).isEqualTo("CANCELLED");
        assertThat(post(OPS + "/campaigns/" + id + "/cancel", operator, null).code()).isEqualTo("CAMPAIGN_STARTED");
    }

    // ---- risk ----

    @Test
    void impossibleNumbersOpenOneCaseThatAPersonCloses() {
        String operator = createOperator("OPERATOR");
        Player p = newPlayer(500);
        jdbc.sql("INSERT INTO currency_ledger (agency_id, delta, balance_after, reason, created_at) VALUES (?, 500, 400, 'GIG_PAY', ?)")
                .params(p.agencyId(), Timestamp.from(clock.instant())).update();
        risks.scanGame();
        risks.scanGame();
        List<RiskDetector.Case> found = risks.cases("OPEN", p.userId(), 10);
        assertThat(found).hasSize(1);
        assertThat(found.get(0).kind()).isEqualTo("LEDGER_MISMATCH");
        assertThat(found.get(0).hits()).isEqualTo(2);
        assertThat(get(OPS + "/economy", operator).body().get("mismatches").toString()).contains("\"agencyId\":" + p.agencyId());

        assertThat(post(OPS + "/risks/" + found.get(0).id() + "/close", operator, "{\"sanctioned\":false,\"note\":\"테스트 계정\"}").status())
                .isEqualTo(200);
        risks.scanGame();
        assertThat(risks.cases("OPEN", p.userId(), 10)).isEmpty(); // quiet for a day
        clock.advance(Duration.ofHours(25));
        risks.scanGame();
        assertThat(risks.cases("OPEN", p.userId(), 10)).hasSize(1);
        jdbc.sql("DELETE FROM currency_ledger WHERE agency_id = ?").param(p.agencyId()).update();
    }

    // ---- audit and operators ----

    @Test
    void editingOrDeletingAnOldRecordBreaksTheChain() {
        String operator = createOperator("OPERATOR");
        Player p = newPlayer(1000);
        for (int i = 1; i <= 3; i++)
            assertThat(post("/admin/api/users/" + p.userId() + "/grant", operator, "{\"amount\":" + i + ",\"reason\":\"보상\"}").status()).isEqualTo(200);
        assertThat(get(OPS + "/audit/activity?days=1", operator).body().valueStream())
                .anyMatch(d -> d.get("action").asString().equals("GRANT") && d.get("count").asLong() == 3);
        assertThat(audit.verify().intact()).isTrue();
        long last = jdbc.sql("SELECT last_id FROM ops_audit_head").query(Long.class).single();

        String original = jdbc.sql("SELECT summary FROM ops_audit WHERE id = ?").param(last - 1).query(String.class).single();
        jdbc.sql("UPDATE ops_audit SET summary = '고친 기록' WHERE id = ?").param(last - 1).update();
        OpsAudit.Verification broken = audit.verify();
        assertThat(broken.intact()).isFalse();
        assertThat(broken.brokenAt()).isEqualTo(last - 1);
        jdbc.sql("UPDATE ops_audit SET summary = ? WHERE id = ?").params(original, last - 1).update();
        assertThat(audit.verify().intact()).isTrue();

        jdbc.sql("UPDATE ops_audit_head SET last_id = last_id + 1").update(); // the same as losing the newest row
        assertThat(audit.verify().intact()).isFalse();
        jdbc.sql("UPDATE ops_audit_head SET last_id = last_id - 1").update();
    }

    @Test
    void loweringOrDisablingAnOperatorWorksAtOnce() {
        String admin = createOperator("ADMIN");
        String operator = createOperator("OPERATOR");
        long id = jdbc.sql("SELECT MAX(id) FROM admin_user").query(Long.class).single();
        Player p = newPlayer(0);
        String grant = "/admin/api/users/" + p.userId() + "/grant";
        assertThat(post(grant, operator, "{\"amount\":1,\"reason\":\"x\"}").status()).isEqualTo(200);
        put("/admin/api/admins/" + id + "/role", admin, "{\"role\":\"VIEWER\"}");
        assertThat(post(grant, operator, "{\"amount\":1,\"reason\":\"x\"}").status()).isEqualTo(403);
        assertThat(get("/admin/api/users", operator).status()).isEqualTo(200);
        assertThat(put("/admin/api/admins/" + id + "/enabled", admin, "{\"enabled\":false}").body().get("enabled").asBoolean()).isFalse();
        assertThat(get("/admin/api/users", operator).status()).isEqualTo(401);

        assertThat(post("/admin/api/auth/password", admin, "{\"current\":\"wrong\",\"next\":\"new-password-99\"}").code()).isEqualTo("PASSWORD_WRONG");
        assertThat(post("/admin/api/auth/password", admin, "{\"current\":\"password-1234\",\"next\":\"new-password-99\"}").status()).isEqualTo(204);
    }

    private long count(String sql) {
        return jdbc.sql(sql).query(Long.class).single();
    }

    private static JsonNode row(JsonNode list, String field, String value) {
        for (JsonNode n : list) if (n.get(field).asString().equals(value)) return n;
        throw new AssertionError("No " + field + " " + value + " in " + list);
    }
}
