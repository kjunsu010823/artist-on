package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.List;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Every number an alert rule can watch. The console lists these, so a rule can only name one that exists. */
@Component
class Metrics {
    record Definition(String key, String label, String unit, String help) {}

    static final List<Definition> ALL = List.of(
            new Definition("http.error_rate", "서버 오류율", "%", "최근 5분 요청 중 5xx 비율"),
            new Definition("http.client_error_rate", "거절된 요청 비율", "%", "최근 5분 요청 중 4xx 비율"),
            new Definition("http.p95", "응답 시간 p95", "ms", "최근 5분 요청의 95%가 이 시간 안에 끝남"),
            new Definition("http.rps", "초당 요청", "req/s", "최근 30초 평균"),
            new Definition("player.online", "접속 중 유저", "명", "최근 5분 안에 요청한 유저"),
            new Definition("player.online_change", "접속자 변화", "%", "어제 같은 시각과 비교. 어제 10명 미만이면 0"),
            new Definition("client.exceptions_10m", "앱 예외 (10분)", "건", "최근 10분 동안 유저의 앱에서 난 예외"),
            new Definition("client.crash_free", "무사고 세션 비율", "%", "최근 24시간 세션 중 강제 종료되지 않은 비율. 20개 미만이면 100"),
            new Definition("jvm.heap_usage", "힙 메모리 사용률", "%", "최대 힙 대비 사용량 (가장 높은 서버 프로세스, 최근 1분)"),
            new Definition("jvm.cpu", "CPU 사용률", "%", "가장 바쁜 서버 프로세스, 최근 1분"),
            new Definition("db.pool_usage", "DB 커넥션 사용률", "%", "최대 풀 크기 대비 사용 중 (가장 높은 서버 프로세스, 최근 1분)"),
            new Definition("game.overdue_seconds", "완료 작업 지연", "초", "끝난 제작·훈련·일감·경매가 처리되지 않고 기다린 시간"),
            new Definition("economy.net_1h", "재화 순증 (1시간)", "재화", "최근 1시간 발행 − 소모"),
            new Definition("economy.ledger_mismatch", "원장 불일치 기획사", "곳", "잔액과 마지막 원장 잔액이 다른 기획사 수"),
            new Definition("log.errors_5m", "오류 로그 (5분)", "건", "최근 5분 ERROR 로그 (모든 서버 프로세스)"),
            new Definition("risk.open", "이상 행위 대기", "건", "검토하지 않은 이상 행위"));

    private final Pulse pulse;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final Traffic traffic;
    private final ClientHealth client;
    private volatile long mismatches;
    private volatile Instant mismatchesAt = Instant.EPOCH;

    Metrics(Pulse pulse, JdbcClient jdbc, GameClock clock, Traffic traffic, ClientHealth client) {
        this.pulse = pulse;
        this.jdbc = jdbc;
        this.clock = clock;
        this.traffic = traffic;
        this.client = client;
    }

    static Definition find(String key) {
        return ALL.stream().filter(d -> d.key().equals(key)).findFirst().orElse(null);
    }

    double value(String key) {
        return switch (key) {
            case "http.error_rate" -> fleet().errorRate();
            case "http.client_error_rate" -> fleet().clientErrorRate();
            case "http.p95" -> fleet().p95();
            case "http.rps" -> fleet().rps();
            case "player.online" -> fleet().online();
            case "player.online_change" -> traffic.onlineChange();
            case "client.exceptions_10m" -> client.exceptions(10);
            case "client.crash_free" -> client.crashFree(24);
            case "jvm.heap_usage" -> fleet().heapUsage();
            case "jvm.cpu" -> fleet().cpu();
            case "db.pool_usage" -> fleet().poolUsage();
            case "game.overdue_seconds" -> pulse.overdueSeconds(clock.now());
            case "economy.net_1h" -> jdbc.sql("SELECT COALESCE(SUM(delta), 0) FROM currency_ledger WHERE created_at >= ?")
                    .param(Timestamp.from(clock.now().minus(Duration.ofHours(1)))).query(Long.class).single();
            case "economy.ledger_mismatch" -> ledgerMismatches();
            case "log.errors_5m" -> fleet().errorLogs();
            case "risk.open" -> jdbc.sql("SELECT COUNT(*) FROM ops_risk_case WHERE status = 'OPEN'").query(Long.class).single();
            default -> throw new IllegalArgumentException("Unknown metric " + key);
        };
    }

    /**
     * What every process measured, read from the minute rows each one writes (MinuteHistory). Alert rules run in the
     * worker, which serves no player request, so its own memory would always say 0 (QA-D-002). Rates and p95 cover the
     * last 5 complete minutes of all processes; rps, online and the resource gauges come from the newest complete minute,
     * taking the busiest process. A process that stopped writing (an old color) drops out by itself.
     */
    record Fleet(double errorRate, double clientErrorRate, double p95, double rps, double online, double heapUsage,
                 double cpu, double poolUsage, double errorLogs) {}

    private volatile Fleet fleet;
    private volatile Instant fleetAt = Instant.EPOCH;

    /** The next read goes to the database again (tests). */
    void forgetFleet() {
        fleetAt = Instant.EPOCH;
    }

    Fleet fleet() {
        if (fleet != null && Instant.now().isBefore(fleetAt.plusSeconds(5))) return fleet;
        long end = Instant.now().getEpochSecond() / 60 * 60; // the minute still filling is left out
        Timestamp to = Timestamp.from(Instant.ofEpochSecond(end));
        Timestamp from = Timestamp.from(Instant.ofEpochSecond(end - 300));
        double[] w = jdbc.sql("""
                        SELECT COALESCE(SUM(requests), 0), COALESCE(SUM(server_errors), 0), COALESCE(SUM(client_errors), 0),
                               COALESCE(SUM(p95_ms * requests), 0), COALESCE(SUM(error_logs), 0)
                        FROM ops_minute WHERE minute_at >= ? AND minute_at < ?
                        """).params(from, to)
                .query((r, n) -> new double[] {r.getDouble(1), r.getDouble(2), r.getDouble(3), r.getDouble(4), r.getDouble(5)})
                .single();
        double[] g = jdbc.sql("""
                        SELECT COALESCE(SUM(requests), 0), COALESCE(MAX(online), 0),
                               COALESCE(MAX(100.0 * heap_mb / NULLIF(heap_max_mb, 0)), 0), COALESCE(MAX(cpu), 0),
                               COALESCE(MAX(100.0 * db_active / NULLIF(db_max, 0)), 0)
                        FROM ops_minute WHERE minute_at = (SELECT MAX(minute_at) FROM ops_minute WHERE minute_at >= ? AND minute_at < ?)
                        """).params(from, to)
                .query((r, n) -> new double[] {r.getDouble(1), r.getDouble(2), r.getDouble(3), r.getDouble(4), r.getDouble(5)})
                .single();
        double requests = w[0];
        fleet = new Fleet(requests == 0 ? 0 : Telemetry.round(100 * w[1] / requests),
                requests == 0 ? 0 : Telemetry.round(100 * w[2] / requests),
                requests == 0 ? 0 : Telemetry.round(w[3] / requests), Telemetry.round(g[0] / 60), g[1],
                Telemetry.round(g[2]), Telemetry.round(g[3] * 100), Telemetry.round(g[4]), w[4]);
        fleetAt = Instant.now();
        return fleet;
    }

    /**
     * Agencies whose balance differs from their last ledger row. Both change in one transaction, so any difference
     * means money moved outside the wallet. Reads the whole agency table, so it is checked once a minute.
     */
    private long ledgerMismatches() {
        if (Instant.now().isBefore(mismatchesAt.plusSeconds(60))) return mismatches;
        mismatches = jdbc.sql("SELECT COUNT(*) FROM (" + MISMATCH + ") x").query(Long.class).single();
        mismatchesAt = Instant.now();
        return mismatches;
    }

    /** agency_id, name, currency, balance_after */
    static final String MISMATCH = """
            SELECT a.id, a.name, a.currency, l.balance_after
            FROM agency a
            JOIN (SELECT agency_id, MAX(id) last_id FROM currency_ledger GROUP BY agency_id) m ON m.agency_id = a.id
            JOIN currency_ledger l ON l.id = m.last_id
            WHERE l.balance_after <> a.currency
            """;
}
