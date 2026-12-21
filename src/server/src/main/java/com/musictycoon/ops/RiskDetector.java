package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;
import tools.jackson.databind.json.JsonMapper;

/**
 * Looks for players who behave like a program or whose numbers the game cannot produce. It only opens cases: a person
 * reads the evidence and decides. Each kind explains what was measured and what a normal player stays under.
 */
@Service
class RiskDetector implements OpsTasks.Source {
    /** @param normal what an ordinary player stays under, shown next to the evidence */
    record Kind(String id, String label, String normal) {}

    record Case(long id, long userId, String agency, String provider, String accountStatus, String kind, String label,
                String normal, int score, String evidence, String status, int hits, Instant firstSeenAt, Instant lastSeenAt,
                Instant closedAt, String closedBy, String closeNote) {}

    static final List<Kind> KINDS = List.of(
            new Kind("REQUEST_FLOOD", "과도한 요청", "앱은 1분에 60번 이하로 요청합니다"),
            new Kind("REFUSED_BURST", "거절 반복", "앱이 막아 주는 요청이라 5분에 40번 이상 거절될 일이 없습니다"),
            new Kind("IMPOSSIBLE_REVENUE", "불가능한 매출", "평점 100에 최고 레벨이어도 이 최대 매출을 넘지 못합니다"),
            new Kind("INCOME_SPIKE", "비정상 수입", "일감과 발매만으로는 1시간에 25,000을 넘기 어렵습니다"),
            new Kind("NEVER_SLEEPS", "쉬지 않는 활동", "사람은 24시간 중 20시간 넘게 매시간 활동하지 않습니다"),
            new Kind("LEDGER_MISMATCH", "잔액 불일치", "잔액은 항상 마지막 원장 잔액과 같습니다"));

    private static final int FLOOD_PER_MINUTE = 150;
    private static final int REFUSED_IN_5_MINUTES = 40;
    private static final long INCOME_PER_HOUR = 25_000;
    private static final int ACTIVE_HOURS = 20;
    private static final Duration QUIET_AFTER_DISMISS = Duration.ofHours(24);

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final Telemetry telemetry;
    private final JsonMapper json;
    private final LiveHub live;
    private final OpsAudit audit;
    private final TransactionTemplate tx;

    RiskDetector(JdbcClient jdbc, GameClock clock, GameConfig config, Telemetry telemetry, JsonMapper json, LiveHub live,
                 OpsAudit audit, TransactionTemplate tx) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.telemetry = telemetry;
        this.json = json;
        this.live = live;
        this.audit = audit;
        this.tx = tx;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(new OpsTasks.Task("이상 행위 (요청)", Duration.ofSeconds(20), this::scanRequests),
                new OpsTasks.Task("이상 행위 (게임 기록)", Duration.ofSeconds(60), this::scanGame));
    }

    void scanRequests() {
        telemetry.forgetIdlePlayers();
        long minute = Instant.now().getEpochSecond() / 60;
        telemetry.players().forEach((userId, activity) -> {
            int[] recent = activity.recent(minute);
            if (recent[0] >= FLOOD_PER_MINUTE)
                report(userId, "REQUEST_FLOOD", 40 + recent[0] / 10, Map.of("분당 최대 요청", recent[0]));
            if (recent[1] >= REFUSED_IN_5_MINUTES)
                report(userId, "REFUSED_BURST", 40 + recent[1] / 5, Map.of("5분 거절 수", recent[1]));
        });
    }

    void scanGame() {
        Instant now = clock.now();
        Timestamp hour = Timestamp.from(now.minus(1, ChronoUnit.HOURS));
        long best = maximumRevenue();
        jdbc.sql("""
                        SELECT a.user_id, r.id, r.score, r.revenue FROM `release` r JOIN agency a ON a.id = r.agency_id
                        WHERE r.released_at >= ? AND (r.revenue > ? OR r.score > 100)
                        """).params(hour, best).query(r -> {
            report(r.getLong(1), "IMPOSSIBLE_REVENUE", 95, evidence("발매 번호", r.getLong(2), "평점", r.getInt(3),
                    "매출", r.getLong(4), "가능한 최대 매출", best));
        });
        // Mail is money an operator or the auction already accounted for.
        jdbc.sql("""
                        SELECT a.user_id, SUM(l.delta), COUNT(*) FROM currency_ledger l JOIN agency a ON a.id = l.agency_id
                        WHERE l.created_at >= ? AND l.delta > 0 AND l.reason NOT IN ('MAIL_CLAIM', 'START_FUNDS', 'IDLE_WORK')
                        GROUP BY a.user_id HAVING SUM(l.delta) > ?
                        """).params(hour, INCOME_PER_HOUR).query(r -> {
            report(r.getLong(1), "INCOME_SPIKE", (int) Math.min(95, 50 + r.getLong(2) / INCOME_PER_HOUR * 10),
                    evidence("1시간 수입", r.getLong(2), "건수", r.getLong(3)));
        });
        // Check the signed amount against an actual server-computed interval, including capped returns.
        jdbc.sql("""
                        SELECT a.user_id, l.id, l.delta FROM currency_ledger l JOIN agency a ON a.id=l.agency_id
                        LEFT JOIN settlement_history h ON h.agency_id=l.agency_id AND h.through_epoch=l.ref_id
                        WHERE l.created_at >= ? AND l.reason IN ('IDLE_WORK','IDLE_BILL')
                          AND (h.agency_id IS NULL OR NOT (l.ref_type <=> 'settlement_history')
                               OR l.delta <> IF(l.reason='IDLE_WORK', h.earned, -h.paid))
                        LIMIT 50
                        """).param(hour).query(r -> {
            report(r.getLong(1), "LEDGER_MISMATCH", 95, evidence("자동 정산 원장 번호", r.getLong(2), "변동", r.getLong(3)));
        });
        // Only spending is a choice a person made just then; timers pay out while they sleep.
        jdbc.sql("""
                        SELECT a.user_id, COUNT(DISTINCT FLOOR(UNIX_TIMESTAMP(l.created_at) / 3600)), COUNT(*)
                        FROM currency_ledger l JOIN agency a ON a.id = l.agency_id
                        WHERE l.created_at >= ? AND l.delta < 0 AND l.reason <> 'IDLE_BILL'
                        GROUP BY a.user_id HAVING COUNT(DISTINCT FLOOR(UNIX_TIMESTAMP(l.created_at) / 3600)) >= ?
                        """).params(Timestamp.from(now.minus(24, ChronoUnit.HOURS)), ACTIVE_HOURS).query(r -> {
            report(r.getLong(1), "NEVER_SLEEPS", 30 + r.getInt(2) * 2, evidence("활동한 시간대", r.getInt(2), "지출 횟수", r.getLong(3)));
        });
        jdbc.sql("SELECT a.user_id, m.currency, m.balance_after FROM (" + Metrics.MISMATCH + ") m JOIN agency a ON a.id = m.id LIMIT 50")
                .query(r -> {
                    report(r.getLong(1), "LEDGER_MISMATCH", 90, evidence("잔액", r.getLong(2), "원장 잔액", r.getLong(3)));
                });
    }

    /** Score 100 at the highest level with no streak penalty, from the same settings the game uses. */
    private long maximumRevenue() {
        int levels = config.get("agency.level.exp").split(",").length;
        double step = config.getDecimal("agency.revenue.step").doubleValue();
        return (long) Math.ceil(100 * config.getLong("revenue.per.point") * (1 + step * (levels - 1)));
    }

    private static Map<String, Object> evidence(Object... pairs) {
        Map<String, Object> map = new LinkedHashMap<>();
        for (int i = 0; i < pairs.length; i += 2) map.put((String) pairs[i], pairs[i + 1]);
        return map;
    }

    /** One open case per player and kind. Seeing it again raises the count; a dismissed kind stays quiet for a day. */
    void report(long userId, String kind, int score, Map<String, ?> evidence) {
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        int value = Math.clamp(score, 1, 100);
        String body = json.writeValueAsString(evidence);
        int updated = jdbc.sql("""
                        UPDATE ops_risk_case SET hits = hits + 1, last_seen_at = ?, score = GREATEST(score, ?), evidence = ?
                        WHERE open_user_id = ? AND kind = ?
                        """).params(Timestamp.from(now), value, body, userId, kind).update();
        if (updated > 0) return;
        long closedLately = jdbc.sql("SELECT COUNT(*) FROM ops_risk_case WHERE user_id = ? AND kind = ? AND closed_at > ?")
                .params(userId, kind, Timestamp.from(now.minus(QUIET_AFTER_DISMISS))).query(Long.class).single();
        if (closedLately > 0) return;
        jdbc.sql("""
                        INSERT IGNORE INTO ops_risk_case (user_id, kind, score, evidence, first_seen_at, last_seen_at)
                        VALUES (?, ?, ?, ?, ?, ?)
                        """).params(userId, kind, value, body, Timestamp.from(now), Timestamp.from(now)).update();
        cases("OPEN", userId, 10).stream().filter(c -> c.kind().equals(kind)).findFirst().ifPresent(c -> live.broadcast("risk", c));
    }

    List<Case> cases(String status, Long userId, int limit) {
        return jdbc.sql("""
                        SELECT c.id, c.user_id, a.name, u.provider, u.status, c.kind, c.score, c.evidence, c.status, c.hits,
                               c.first_seen_at, c.last_seen_at, c.closed_at, x.login_id, c.close_note
                        FROM ops_risk_case c JOIN user_account u ON u.id = c.user_id LEFT JOIN agency a ON a.user_id = u.id
                        LEFT JOIN admin_user x ON x.id = c.closed_by
                        WHERE (:status = 'ALL' OR (:status = 'OPEN' AND c.status = 'OPEN') OR (:status = 'CLOSED' AND c.status <> 'OPEN'))
                          AND (:user = 0 OR c.user_id = :user)
                        ORDER BY c.status = 'OPEN' DESC, c.score DESC, c.last_seen_at DESC LIMIT :limit
                        """).param("status", status).param("user", userId == null ? 0 : userId).param("limit", Math.clamp(limit, 1, 200))
                .query((r, n) -> {
                    Kind kind = kind(r.getString(6));
                    return new Case(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4), r.getString(5), kind.id(),
                            kind.label(), kind.normal(), r.getInt(7), r.getString(8), r.getString(9), r.getInt(10),
                            r.getTimestamp(11).toInstant(), r.getTimestamp(12).toInstant(), Alerts.instant(r.getTimestamp(13)),
                            r.getString(14), r.getString(15));
                }).list();
    }

    private static Kind kind(String id) {
        return KINDS.stream().filter(k -> k.id().equals(id)).findFirst().orElse(new Kind(id, id, ""));
    }

    /** @param sanctioned true when the operator sanctioned the account because of this case */
    void close(long adminId, long id, boolean sanctioned, String note) {
        tx.executeWithoutResult(s -> {
            if (jdbc.sql("UPDATE ops_risk_case SET status = ?, closed_at = ?, closed_by = ?, close_note = ? WHERE id = ? AND status = 'OPEN'")
                    .params(sanctioned ? "SANCTIONED" : "DISMISSED", Timestamp.from(clock.now()), adminId, note.strip(), id).update() != 1)
                throw new ApiException(HttpStatus.CONFLICT, "RISK_CLOSED", "이미 처리했거나 없는 건입니다.");
            long userId = jdbc.sql("SELECT user_id FROM ops_risk_case WHERE id = ?").param(id).query(Long.class).single();
            audit.write(adminId, sanctioned ? "RISK_SANCTIONED" : "RISK_DISMISS", "user", userId,
                    "이상 행위 " + id + "번 " + (sanctioned ? "제재 처리" : "문제없음"), Map.of("note", note.strip()));
        });
    }
}
