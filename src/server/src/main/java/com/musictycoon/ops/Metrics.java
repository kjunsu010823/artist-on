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
            new Definition("jvm.heap_usage", "힙 메모리 사용률", "%", "최대 힙 대비 사용량"),
            new Definition("jvm.cpu", "CPU 사용률", "%", "서버 프로세스 기준"),
            new Definition("db.pool_usage", "DB 커넥션 사용률", "%", "최대 풀 크기 대비 사용 중"),
            new Definition("game.overdue_seconds", "완료 작업 지연", "초", "끝난 제작·훈련·일감·경매가 처리되지 않고 기다린 시간"),
            new Definition("economy.net_1h", "재화 순증 (1시간)", "재화", "최근 1시간 발행 − 소모"),
            new Definition("economy.ledger_mismatch", "원장 불일치 기획사", "곳", "잔액과 마지막 원장 잔액이 다른 기획사 수"),
            new Definition("log.errors_5m", "오류 로그 (5분)", "건", "최근 5분 ERROR 로그"),
            new Definition("risk.open", "이상 행위 대기", "건", "검토하지 않은 이상 행위"));

    private final Pulse pulse;
    private final ErrorJournal errors;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final Traffic traffic;
    private final ClientHealth client;
    private volatile long mismatches;
    private volatile Instant mismatchesAt = Instant.EPOCH;

    Metrics(Pulse pulse, ErrorJournal errors, JdbcClient jdbc, GameClock clock, Traffic traffic, ClientHealth client) {
        this.pulse = pulse;
        this.errors = errors;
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
            case "http.error_rate" -> pulse.snapshot().http().errorRate();
            case "http.client_error_rate" -> pulse.snapshot().http().clientErrorRate();
            case "http.p95" -> pulse.snapshot().http().p95();
            case "http.rps" -> pulse.snapshot().http().rps();
            case "player.online" -> pulse.snapshot().online5m();
            case "player.online_change" -> traffic.onlineChange();
            case "client.exceptions_10m" -> client.exceptions(10);
            case "client.crash_free" -> client.crashFree(24);
            case "jvm.heap_usage" -> {
                Pulse.Server s = pulse.server();
                yield Telemetry.round(100.0 * s.heapUsedMb() / Math.max(1, s.heapMaxMb()));
            }
            case "jvm.cpu" -> Telemetry.round(pulse.server().cpu() * 100);
            case "db.pool_usage" -> {
                Pulse.Server s = pulse.server();
                yield Telemetry.round(100.0 * s.dbActive() / Math.max(1, s.dbMax()));
            }
            case "game.overdue_seconds" -> pulse.overdueSeconds(clock.now());
            case "economy.net_1h" -> jdbc.sql("SELECT COALESCE(SUM(delta), 0) FROM currency_ledger WHERE created_at >= ?")
                    .param(Timestamp.from(clock.now().minus(Duration.ofHours(1)))).query(Long.class).single();
            case "economy.ledger_mismatch" -> ledgerMismatches();
            case "log.errors_5m" -> errors.errors(5);
            case "risk.open" -> jdbc.sql("SELECT COUNT(*) FROM ops_risk_case WHERE status = 'OPEN'").query(Long.class).single();
            default -> throw new IllegalArgumentException("Unknown metric " + key);
        };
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
            LEFT JOIN (SELECT agency_id, MAX(id) last_id FROM currency_ledger GROUP BY agency_id) m ON m.agency_id = a.id
            LEFT JOIN currency_ledger l ON l.id = m.last_id
            WHERE l.balance_after <> a.currency OR (m.last_id IS NULL AND a.currency <> 0)
            """;
}
