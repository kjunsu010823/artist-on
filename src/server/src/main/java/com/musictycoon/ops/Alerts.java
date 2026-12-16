package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.HashMap;
import java.util.HashSet;
import java.util.List;
import java.util.Map;
import java.util.Set;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;

/**
 * Checks the alert rules every 10 seconds. A rule opens one incident after its condition has held for the configured
 * time, and the incident closes by itself after the value has been normal for a minute.
 */
@Service
class Alerts implements OpsTasks.Source {
    record Rule(long id, String name, String metric, String comparator, double threshold, int forSeconds, String severity,
                boolean enabled) {
        boolean broken(double value) {
            return comparator.equals("GT") ? value > threshold : value < threshold;
        }
    }

    record RuleStatus(Rule rule, Metrics.Definition metric, Double value, Instant breachedSince) {}

    record Incident(long id, long ruleId, String title, String metric, String severity, String status, double threshold,
                    double openedValue, double peakValue, Instant openedAt, Instant ackedAt, String ackedBy,
                    Instant resolvedAt) {}

    record Note(long id, String adminLoginId, String body, Instant at) {}

    private static final Logger log = LoggerFactory.getLogger(Alerts.class);
    private static final Duration CALM = Duration.ofSeconds(60);
    private static final String INCIDENT = """
            SELECT i.id, i.rule_id, i.title, i.metric, i.severity, i.status, i.threshold, i.opened_value, i.peak_value,
                   i.opened_at, i.acked_at, u.login_id, i.resolved_at
            FROM ops_incident i LEFT JOIN admin_user u ON u.id = i.acked_by
            """;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final Metrics metrics;
    private final LiveHub live;
    private final AlertWebhook webhook;
    private final OpsAudit audit;
    private final TransactionTemplate tx;
    private final Map<Long, Instant> breachedSince = new HashMap<>();
    private final Map<Long, Instant> calmSince = new HashMap<>();
    private final Map<Long, Double> values = new HashMap<>();

    Alerts(JdbcClient jdbc, GameClock clock, Metrics metrics, LiveHub live, AlertWebhook webhook, OpsAudit audit,
           TransactionTemplate tx) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.metrics = metrics;
        this.live = live;
        this.webhook = webhook;
        this.audit = audit;
        this.tx = tx;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(new OpsTasks.Task("경보 규칙 검사", Duration.ofSeconds(10), this::evaluate));
    }

    List<Rule> rules() {
        return jdbc.sql("SELECT id, name, metric, comparator, threshold, for_seconds, severity, enabled FROM ops_alert_rule ORDER BY id")
                .query((r, n) -> new Rule(r.getLong(1), r.getString(2), r.getString(3), r.getString(4), r.getDouble(5),
                        r.getInt(6), r.getString(7), r.getBoolean(8))).list();
    }

    synchronized List<RuleStatus> status() {
        return rules().stream().map(r -> new RuleStatus(r, Metrics.find(r.metric()), values.get(r.id()),
                breachedSince.get(r.id()))).toList();
    }

    synchronized void evaluate() {
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        Map<Long, Incident> open = new HashMap<>();
        jdbc.sql(INCIDENT + " WHERE i.status <> 'RESOLVED'").query(Alerts::incident).list().forEach(i -> open.put(i.ruleId(), i));
        Map<String, Double> measured = new HashMap<>();
        Set<Long> alive = new HashSet<>();
        for (Rule rule : rules()) {
            Incident incident = open.get(rule.id());
            if (!rule.enabled()) {
                if (incident != null) resolve(incident, now, "규칙을 꺼서 종료했습니다.");
                continue;
            }
            alive.add(rule.id());
            double value;
            try {
                value = measured.computeIfAbsent(rule.metric(), metrics::value);
            } catch (RuntimeException e) {
                log.warn("Could not measure {} for rule {}", rule.metric(), rule.id(), e);
                continue; // unknown is neither broken nor normal
            }
            values.put(rule.id(), value);
            if (rule.broken(value)) {
                calmSince.remove(rule.id());
                Instant since = breachedSince.computeIfAbsent(rule.id(), k -> now);
                if (incident == null) {
                    if (!now.isBefore(since.plusSeconds(rule.forSeconds()))) open(rule, value, now);
                } else if (Math.abs(value - incident.threshold()) > Math.abs(incident.peakValue() - incident.threshold())) {
                    jdbc.sql("UPDATE ops_incident SET peak_value = ? WHERE id = ?").params(value, incident.id()).update();
                }
            } else {
                breachedSince.remove(rule.id());
                if (incident == null) continue;
                Instant calm = calmSince.computeIfAbsent(rule.id(), k -> now);
                if (!now.isBefore(calm.plus(CALM))) {
                    calmSince.remove(rule.id());
                    resolve(incident, now, "값이 정상으로 돌아와 자동으로 종료했습니다. 현재 " + text(rule.metric(), value));
                }
            }
        }
        values.keySet().retainAll(alive);
        breachedSince.keySet().retainAll(alive);
    }

    private void open(Rule rule, double value, Instant now) {
        long id = tx.execute(s -> {
            KeyHolder key = new GeneratedKeyHolder();
            jdbc.sql("""
                            INSERT INTO ops_incident (rule_id, title, metric, severity, threshold, opened_value, peak_value, opened_at)
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                            """).params(rule.id(), rule.name(), rule.metric(), rule.severity(), rule.threshold(), value, value,
                    Timestamp.from(now)).update(key);
            long created = key.getKey().longValue();
            note(created, null, "발생: " + text(rule.metric(), value) + " (기준 " + amount(Metrics.find(rule.metric()), rule.threshold()) + ")");
            return created;
        });
        Incident incident = find(id);
        live.broadcast("incident", incident);
        webhook.send("[" + rule.severity() + "] " + rule.name() + " · " + text(rule.metric(), value));
    }

    private void resolve(Incident incident, Instant now, String why) {
        boolean changed = Boolean.TRUE.equals(tx.execute(s -> {
            if (jdbc.sql("UPDATE ops_incident SET status = 'RESOLVED', resolved_at = ? WHERE id = ? AND status <> 'RESOLVED'")
                    .params(Timestamp.from(now), incident.id()).update() != 1) return false;
            note(incident.id(), null, why);
            return true;
        }));
        if (!changed) return;
        live.broadcast("incident", find(incident.id()));
        webhook.send("[종료] " + incident.title());
    }

    /** Someone has seen it and is working on it. */
    Incident acknowledge(long adminId, long id) {
        tx.executeWithoutResult(s -> {
            if (jdbc.sql("UPDATE ops_incident SET status = 'ACK', acked_at = ?, acked_by = ? WHERE id = ? AND status = 'OPEN'")
                    .params(Timestamp.from(clock.now()), adminId, id).update() != 1) {
                find(id);
                throw new ApiException(HttpStatus.CONFLICT, "INCIDENT_NOT_OPEN", "이미 확인했거나 끝난 인시던트입니다.");
            }
            note(id, adminId, "확인했습니다.");
            audit.write(adminId, "INCIDENT_ACK", "incident", id, find(id).title() + " 확인", Map.of());
        });
        Incident incident = find(id);
        live.broadcast("incident", incident);
        return incident;
    }

    Note comment(long adminId, long id, String body) {
        find(id);
        return tx.execute(s -> {
            note(id, adminId, body.strip());
            List<Note> notes = notes(id);
            return notes.get(notes.size() - 1);
        });
    }

    private void note(long incidentId, Long adminId, String body) {
        jdbc.sql("INSERT INTO ops_incident_note (incident_id, admin_id, body, created_at) VALUES (?, ?, ?, ?)")
                .params(java.util.Arrays.asList(incidentId, adminId, body, Timestamp.from(clock.now()))).update();
    }

    Incident find(long id) {
        return jdbc.sql(INCIDENT + " WHERE i.id = ?").param(id).query(Alerts::incident).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "INCIDENT_NOT_FOUND", "인시던트를 찾을 수 없습니다."));
    }

    List<Incident> incidents(int limit) {
        return jdbc.sql(INCIDENT + " ORDER BY i.status = 'RESOLVED', i.id DESC LIMIT ?").param(Math.clamp(limit, 1, 200))
                .query(Alerts::incident).list();
    }

    List<Note> notes(long incidentId) {
        return jdbc.sql("""
                        SELECT n.id, u.login_id, n.body, n.created_at FROM ops_incident_note n
                        LEFT JOIN admin_user u ON u.id = n.admin_id WHERE n.incident_id = ? ORDER BY n.id
                        """).param(incidentId)
                .query((r, n) -> new Note(r.getLong(1), r.getString(2), r.getString(3), r.getTimestamp(4).toInstant())).list();
    }

    Rule saveRule(long adminId, Long id, Rule body) {
        if (Metrics.find(body.metric()) == null)
            throw new ApiException(HttpStatus.BAD_REQUEST, "METRIC_UNKNOWN", "없는 지표입니다.");
        return tx.execute(s -> {
            long saved;
            if (id == null) {
                KeyHolder key = new GeneratedKeyHolder();
                jdbc.sql("INSERT INTO ops_alert_rule (name, metric, comparator, threshold, for_seconds, severity, enabled) VALUES (?, ?, ?, ?, ?, ?, ?)")
                        .params(body.name(), body.metric(), body.comparator(), body.threshold(), body.forSeconds(),
                                body.severity(), body.enabled()).update(key);
                saved = key.getKey().longValue();
            } else {
                saved = id;
                if (rules().stream().noneMatch(r -> r.id() == id))
                    throw new ApiException(HttpStatus.NOT_FOUND, "RULE_NOT_FOUND", "경보 규칙을 찾을 수 없습니다.");
                jdbc.sql("UPDATE ops_alert_rule SET name = ?, metric = ?, comparator = ?, threshold = ?, for_seconds = ?, severity = ?, enabled = ? WHERE id = ?")
                        .params(body.name(), body.metric(), body.comparator(), body.threshold(), body.forSeconds(),
                                body.severity(), body.enabled(), id).update();
            }
            Rule rule = rules().stream().filter(r -> r.id() == saved).findFirst().orElseThrow();
            audit.write(adminId, id == null ? "RULE_CREATE" : "RULE_UPDATE", "rule", saved, "경보 규칙 " + rule.name(),
                    Map.of("metric", rule.metric(), "comparator", rule.comparator(), "threshold", rule.threshold(),
                            "forSeconds", rule.forSeconds(), "severity", rule.severity(), "enabled", rule.enabled()));
            return rule;
        });
    }

    private static String text(String metric, double value) {
        Metrics.Definition d = Metrics.find(metric);
        return d == null ? amount(null, value) : d.label() + " " + amount(d, value);
    }

    private static String amount(Metrics.Definition d, double value) {
        String number = value == Math.rint(value) ? String.format("%,d", (long) value) : String.format("%,.2f", value);
        return d == null ? number : number + d.unit();
    }

    private static Incident incident(java.sql.ResultSet r, int n) throws java.sql.SQLException {
        return new Incident(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4), r.getString(5), r.getString(6),
                r.getDouble(7), r.getDouble(8), r.getDouble(9), r.getTimestamp(10).toInstant(), instant(r.getTimestamp(11)),
                r.getString(12), instant(r.getTimestamp(13)));
    }

    static Instant instant(Timestamp value) {
        return value == null ? null : value.toInstant();
    }
}
