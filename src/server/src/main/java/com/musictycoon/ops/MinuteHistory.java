package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Stores one row per minute for the 24-hour and 7-day charts, and serves the last hour from memory in 10-second steps. */
@Component
class MinuteHistory implements OpsTasks.Source {
    record Point(Instant at, double rps, double p50, double p95, double p99, long clientErrors, long serverErrors, double sql,
                 int online, int heapMb, double cpu, int dbActive) {}

    private static final Duration KEPT = Duration.ofDays(60);

    private final JdbcClient jdbc;
    private final Telemetry telemetry;
    private final Pulse pulse;
    private final ErrorJournal errors;
    private final Instant since = Instant.now();
    private long lastMinute = Instant.now().getEpochSecond() / 60;

    MinuteHistory(JdbcClient jdbc, Telemetry telemetry, Pulse pulse, ErrorJournal errors) {
        this.jdbc = jdbc;
        this.telemetry = telemetry;
        this.pulse = pulse;
        this.errors = errors;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(OpsTasks.Task.everyProcess("분 단위 기록", Duration.ofSeconds(5), this::store),
                new OpsTasks.Task("오래된 기록 정리", Duration.ofHours(1), this::clean));
    }

    /**
     * Writes the minute that just ended. If the server was busy, earlier minutes still in memory are written too.
     * Runs in every process: the rows are what the worker's alert rules read (Metrics, QA-D-002).
     */
    synchronized void store() {
        long current = Instant.now().getEpochSecond() / 60;
        for (long minute = Math.max(lastMinute, current - 30); minute < current; minute++) {
            RollingSeries.Totals t = telemetry.total.window(minute * 60 + 59, 60);
            Pulse.Server s = pulse.server();
            jdbc.sql("""
                            INSERT INTO ops_minute (minute_at, instance, requests, client_errors, server_errors, p50_ms, p95_ms, p99_ms,
                                                    sql_count, online, heap_mb, cpu, db_active, heap_max_mb, db_max, error_logs)
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE requests = VALUES(requests)
                            """)
                    .params(Timestamp.from(Instant.ofEpochSecond(minute * 60)), pulse.instance(), t.count, t.clientErrors,
                            t.serverErrors, Telemetry.round(t.percentile(.5)), Telemetry.round(t.percentile(.95)),
                            Telemetry.round(t.percentile(.99)), t.sql, telemetry.online(300), s.heapUsedMb(), s.cpu(), s.dbActive(), s.heapMaxMb(), s.dbMax(), errors.errorsAt(minute))
                    .update();
        }
        lastMinute = current;
    }

    void clean() {
        jdbc.sql("DELETE FROM ops_minute WHERE minute_at < ?").param(Timestamp.from(Instant.now().minus(KEPT))).update();
    }

    /** The last hour: what people look at while something is happening. Before this server started, the stored minutes stand in. */
    List<Point> lastHour() {
        long last = Instant.now().getEpochSecond() / Telemetry.SLOT - 1;
        long first = last - telemetry.total.size() + 2;
        Map<Long, Point> before = new HashMap<>();
        if (first * Telemetry.SLOT < since.getEpochSecond())
            stored(2).forEach(p -> before.put(p.at().getEpochSecond() / 60, p));
        List<Point> points = new ArrayList<>();
        for (long stamp = first; stamp <= last; stamp++) {
            Instant at = Instant.ofEpochSecond(stamp * Telemetry.SLOT);
            Point old = at.isBefore(since) ? before.get(at.getEpochSecond() / 60) : null;
            if (old != null) {
                points.add(new Point(at, old.rps, old.p50, old.p95, old.p99, old.clientErrors / 6, old.serverErrors / 6, old.sql,
                        old.online, old.heapMb, old.cpu, old.dbActive));
                continue;
            }
            RollingSeries.Totals t = telemetry.total.slot(stamp);
            points.add(new Point(at, Telemetry.round(t.count / (double) Telemetry.SLOT),
                    Telemetry.round(t.percentile(.5)), Telemetry.round(t.percentile(.95)), Telemetry.round(t.percentile(.99)),
                    t.clientErrors, t.serverErrors, t.count == 0 ? 0 : Telemetry.round(t.sql / (double) t.count), 0, 0, 0, 0));
        }
        return points;
    }

    /** At most about 300 points: minutes are grouped, percentiles take the worst minute of the group. */
    List<Point> stored(int hours) {
        int step = Math.max(1, hours * 60 / 300) * 60;
        return jdbc.sql("""
                        SELECT FLOOR(UNIX_TIMESTAMP(minute_at) / :step) * :step t, SUM(requests) / COUNT(DISTINCT minute_at) / 60,
                               AVG(p50_ms), MAX(p95_ms), MAX(p99_ms), SUM(client_errors), SUM(server_errors),
                               SUM(sql_count) / GREATEST(SUM(requests), 1), MAX(online), AVG(heap_mb), AVG(cpu), MAX(db_active)
                        FROM ops_minute WHERE minute_at >= :from GROUP BY t ORDER BY t
                        """).param("step", step)
                .param("from", Timestamp.from(Instant.now().minus(hours, ChronoUnit.HOURS)))
                .query((r, n) -> new Point(Instant.ofEpochSecond(r.getLong(1)), Telemetry.round(r.getDouble(2)),
                        Telemetry.round(r.getDouble(3)), Telemetry.round(r.getDouble(4)), Telemetry.round(r.getDouble(5)),
                        r.getLong(6), r.getLong(7), Telemetry.round(r.getDouble(8)), r.getInt(9), r.getInt(10),
                        Telemetry.round(r.getDouble(11) * 100) / 100, r.getInt(12))).list();
    }
}
