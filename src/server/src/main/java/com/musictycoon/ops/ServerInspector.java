package com.musictycoon.ops;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;
import java.util.concurrent.TimeUnit;

import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Background jobs and the database, read when an operator opens the page. */
@Component
class ServerInspector {
    record GameJob(String name, long runs, double averageMs, double maxMs, long failures) {}

    record Jobs(List<GameJob> game, List<OpsTasks.Health> console) {}

    record Table(String name, long rows, double dataMb, double indexMb) {}

    record Migration(String version, String description, String installedOn, boolean success) {}

    record Database(String version, List<Table> tables, Map<String, Long> status, Migration lastMigration) {}

    private static final Map<String, String> JOB_NAMES = Map.of("ProductionCompletionJob", "제작 완료 처리",
            "TrainingCompletionJob", "훈련 완료 처리", "GigCompletionJob", "일감 완료 처리", "AuctionRounds", "경매 회차 진행");

    private final JdbcClient jdbc;
    private final MeterRegistry meters;
    private final OpsTasks tasks;

    ServerInspector(JdbcClient jdbc, MeterRegistry meters, OpsTasks tasks) {
        this.jdbc = jdbc;
        this.meters = meters;
        this.tasks = tasks;
    }

    /** The game's @Scheduled jobs are already timed by Spring (tasks.scheduled.execution). */
    Jobs jobs() {
        Map<String, List<Timer>> byJob = new TreeMap<>();
        for (Timer timer : meters.find("tasks.scheduled.execution").timers()) {
            String type = timer.getId().getTag("code.namespace");
            String name = type == null ? "?" : type.substring(type.lastIndexOf('.') + 1);
            byJob.computeIfAbsent(name, k -> new ArrayList<>()).add(timer);
        }
        List<GameJob> game = new ArrayList<>();
        byJob.forEach((name, timers) -> {
            long runs = timers.stream().mapToLong(Timer::count).sum();
            double total = timers.stream().mapToDouble(t -> t.totalTime(TimeUnit.MILLISECONDS)).sum();
            double max = timers.stream().mapToDouble(t -> t.max(TimeUnit.MILLISECONDS)).max().orElse(0);
            long failures = timers.stream().filter(t -> !"SUCCESS".equals(t.getId().getTag("outcome"))).mapToLong(Timer::count).sum();
            game.add(new GameJob(JOB_NAMES.getOrDefault(name, name), runs, Telemetry.round(total / Math.max(1, runs)),
                    Telemetry.round(max), failures));
        });
        return new Jobs(game, tasks.health());
    }

    Database database() {
        List<Table> tables = jdbc.sql("""
                        SELECT table_name, table_rows, data_length / 1048576, index_length / 1048576 FROM information_schema.tables
                        WHERE table_schema = DATABASE() AND table_type = 'BASE TABLE' ORDER BY data_length + index_length DESC
                        """)
                .query((r, n) -> new Table(r.getString(1), r.getLong(2), Telemetry.round(r.getDouble(3)), Telemetry.round(r.getDouble(4))))
                .list();
        Map<String, Long> status = new TreeMap<>();
        jdbc.sql("""
                        SHOW GLOBAL STATUS WHERE Variable_name IN ('Threads_connected', 'Threads_running', 'Max_used_connections',
                            'Questions', 'Slow_queries', 'Innodb_row_lock_waits', 'Innodb_row_lock_time_avg', 'Innodb_deadlocks',
                            'Innodb_buffer_pool_reads', 'Innodb_buffer_pool_read_requests', 'Uptime', 'Created_tmp_disk_tables')
                        """).query(r -> {
            status.put(r.getString(1), r.getLong(2));
        });
        status.put("Max_connections", jdbc.sql("SELECT @@max_connections").query(Long.class).single());
        Migration last = jdbc.sql("""
                        SELECT version, description, DATE_FORMAT(installed_on, '%Y-%m-%d %H:%i'), success FROM flyway_schema_history
                        WHERE version IS NOT NULL ORDER BY installed_rank DESC LIMIT 1
                        """).query((r, n) -> new Migration(r.getString(1), r.getString(2), r.getString(3), r.getBoolean(4))).optional().orElse(null);
        return new Database(jdbc.sql("SELECT VERSION()").query(String.class).single(), tables, status, last);
    }
}
