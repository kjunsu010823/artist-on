package com.musictycoon.ops;

import java.lang.management.GarbageCollectorMXBean;
import java.lang.management.ManagementFactory;
import java.lang.management.MemoryUsage;
import java.net.InetAddress;
import java.net.UnknownHostException;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ExecutionException;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.TimeoutException;

import com.musictycoon.common.time.GameClock;
import com.zaxxer.hikari.HikariDataSource;
import com.zaxxer.hikari.HikariPoolMXBean;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** The state of the game and the server right now, as one object the console can draw. */
@Component
class Pulse {
    record Channel(String id, String label, String locks, double rps, double p95, long count, double errorRate,
                   long clientErrors, long serverErrors, boolean locked) {}

    record Http(double rps, double p50, double p95, double p99, double errorRate, double clientErrorRate, double sqlPerRequest) {}

    record Server(String instance, long uptimeSeconds, int heapUsedMb, int heapMaxMb, double cpu, int threads, long gcMs,
                  int dbActive, int dbIdle, int dbMax, int dbWaiting) {}

    record Auction(long roundId, String status, Instant opensAt, Instant closesAt, int extendCount, long bids, long topPrice) {}

    record Game(long productions, long waitingReleases, long trainings, long gigs, long overdueSeconds, Auction auction,
                long newUsersToday, long activeToday, long releasesToday, long unlocksToday, long issuedToday,
                long spentToday, long supply) {}

    record Snapshot(Instant at, long onlineNow, long online5m, Http http, List<Channel> channels, Server server, Game game,
                    boolean maintenance, boolean databaseSilent, List<Flows.Present> present) {}

    private static final Game NOTHING = new Game(0, 0, 0, 0, 0, null, 0, 0, 0, 0, 0, 0, 0);
    private static final long PATIENCE_MS = 1500;

    private static final Logger log = LoggerFactory.getLogger(Pulse.class);

    private final Telemetry telemetry;
    private final Gate gate;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final Flows flows;
    private final HikariDataSource pool;
    private final String instance = hostName();
    private volatile Game game = NOTHING;
    private volatile List<Flows.Present> present = List.of();
    private volatile Instant gameAt = Instant.EPOCH;
    private volatile boolean databaseSilent;
    private CompletableFuture<Void> reading;

    Pulse(Telemetry telemetry, Gate gate, JdbcClient jdbc, GameClock clock, Flows flows, javax.sql.DataSource source) {
        this.telemetry = telemetry;
        this.gate = gate;
        this.jdbc = jdbc;
        this.clock = clock;
        this.flows = flows;
        this.pool = unwrap(source);
    }

    Snapshot snapshot() {
        long now = Instant.now().getEpochSecond();
        // The current slot is still filling, so rates use the slots that are complete.
        long done = now - Telemetry.SLOT;
        RollingSeries.Totals last = telemetry.total.window(done, 30);
        RollingSeries.Totals minutes = telemetry.total.window(now, 300);
        Http http = new Http(rate(last.count, 30), ms(minutes, .5), ms(minutes, .95), ms(minutes, .99),
                percent(minutes.serverErrors, minutes.count), percent(minutes.clientErrors, minutes.count),
                minutes.count == 0 ? 0 : Telemetry.round(minutes.sql / (double) minutes.count));
        var locks = gate.locks();
        List<Channel> channels = new ArrayList<>();
        for (Domain d : Domain.values()) {
            if (d == Domain.OTHER) continue;
            RollingSeries.Totals fast = telemetry.domain(d).window(done, 30);
            RollingSeries.Totals slow = telemetry.domain(d).window(now, 300);
            channels.add(new Channel(d.name(), d.label, d.locks, rate(fast.count, 30), ms(slow, .95), slow.count,
                    percent(slow.serverErrors, slow.count), slow.clientErrors, slow.serverErrors, locks.containsKey(d)));
        }
        Game counts = game();
        return new Snapshot(Instant.now(), telemetry.online(60), telemetry.online(300), http, channels, server(), counts,
                gate.inMaintenance(), databaseSilent, present);
    }

    Server server() {
        MemoryUsage heap = ManagementFactory.getMemoryMXBean().getHeapMemoryUsage();
        long gc = ManagementFactory.getGarbageCollectorMXBeans().stream()
                .mapToLong(GarbageCollectorMXBean::getCollectionTime).filter(t -> t > 0).sum();
        double cpu = ManagementFactory.getOperatingSystemMXBean() instanceof com.sun.management.OperatingSystemMXBean os
                ? Math.max(0, os.getProcessCpuLoad()) : 0;
        HikariPoolMXBean p = pool == null ? null : pool.getHikariPoolMXBean();
        long max = heap.getMax() > 0 ? heap.getMax() : heap.getCommitted();
        return new Server(instance, ManagementFactory.getRuntimeMXBean().getUptime() / 1000, mb(heap.getUsed()), mb(max),
                Math.round(cpu * 1000) / 1000.0, ManagementFactory.getThreadMXBean().getThreadCount(), gc,
                p == null ? 0 : p.getActiveConnections(), p == null ? 0 : p.getIdleConnections(),
                pool == null ? 0 : pool.getMaximumPoolSize(), p == null ? 0 : p.getThreadsAwaitingConnection());
    }

    /**
     * Database counts are read at most every 5 seconds however many operators watch. The console must keep working when
     * the database does not: after a short wait it shows the last counts and says that the database is silent.
     */
    Game game() {
        if (Instant.now().isBefore(gameAt.plusSeconds(5))) return game;
        CompletableFuture<Void> read;
        synchronized (this) {
            if (reading == null || reading.isDone())
                reading = CompletableFuture.runAsync(this::readGame, Thread::startVirtualThread);
            read = reading;
        }
        try {
            read.get(PATIENCE_MS, TimeUnit.MILLISECONDS);
            databaseSilent = false;
        } catch (ExecutionException | TimeoutException e) {
            if (!databaseSilent) log.warn("The console cannot read the game counts: {}", e.toString());
            databaseSilent = true;
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
        return game;
    }

    private void readGame() {
        Instant now = clock.now();
        Timestamp day = Timestamp.from(clock.today().atStartOfDay(clock.zone()).toInstant());
        long[] money = jdbc.sql("""
                        SELECT COALESCE(SUM(GREATEST(delta, 0)), 0), COALESCE(SUM(GREATEST(-delta, 0)), 0)
                        FROM currency_ledger WHERE created_at >= ?
                        """).param(day).query((r, n) -> new long[] {r.getLong(1), r.getLong(2)}).single();
        game = new Game(
                count("SELECT COUNT(*) FROM production WHERE status = 'IN_PROGRESS'"),
                count("SELECT COUNT(*) FROM production WHERE status = 'DONE'"),
                count("SELECT COUNT(*) FROM training WHERE status = 'IN_PROGRESS'"),
                count("SELECT COUNT(*) FROM gig_assignment WHERE status = 'IN_PROGRESS'"),
                overdueSeconds(now), auction(),
                count("SELECT COUNT(*) FROM user_account WHERE created_at >= ?", day),
                count("SELECT COUNT(*) FROM login_history WHERE login_date = ?", java.sql.Date.valueOf(clock.today())),
                count("SELECT COUNT(*) FROM `release` WHERE released_at >= ?", day),
                count("SELECT COUNT(*) FROM unlocked_song WHERE unlocked_at >= ?", day),
                money[0], money[1],
                // One corrupt balance must not stop the console that is there to find it.
                count("SELECT LEAST(COALESCE(SUM(currency), 0), 9000000000000000) FROM agency"));
        present = flows.present();
        gameAt = Instant.now();
    }

    /** How long the oldest finished timer has waited for its completion job. Normally under 15 seconds. */
    long overdueSeconds(Instant now) {
        Timestamp t = Timestamp.from(now);
        return jdbc.sql("""
                        SELECT MIN(due) FROM (
                            SELECT MIN(ends_at) due FROM production WHERE status = 'IN_PROGRESS' AND ends_at <= ?
                            UNION ALL SELECT MIN(ends_at) FROM training WHERE status = 'IN_PROGRESS' AND ends_at <= ?
                            UNION ALL SELECT MIN(ends_at) FROM gig_assignment WHERE status = 'IN_PROGRESS' AND ends_at <= ?
                            UNION ALL SELECT MIN(closes_at) FROM auction_round WHERE status <> 'CLOSED' AND closes_at <= ?
                        ) late
                        """).params(t, t, t, t)
                .query((r, n) -> r.getTimestamp(1) == null ? 0L
                        : Math.max(0, now.getEpochSecond() - r.getTimestamp(1).toInstant().getEpochSecond())).list().get(0);
    }

    /** The open round, or else the next one. */
    private Auction auction() {
        return jdbc.sql("""
                        SELECT r.id, r.status, r.opens_at, r.closes_at, r.extend_count,
                               (SELECT COUNT(*) FROM bid b WHERE b.round_id = r.id),
                               (SELECT COALESCE(MAX(l.current_price), 0) FROM auction_lot l WHERE l.round_id = r.id AND l.top_bid_id IS NOT NULL)
                        FROM auction_round r WHERE r.status IN ('OPEN', 'SETTLING', 'SCHEDULED')
                        ORDER BY r.status = 'SCHEDULED', r.opens_at LIMIT 1
                        """).query((r, n) -> new Auction(r.getLong(1), r.getString(2), r.getTimestamp(3).toInstant(),
                        r.getTimestamp(4).toInstant(), r.getInt(5), r.getLong(6), r.getLong(7))).optional().orElse(null);
    }

    private long count(String sql, Object... params) {
        return jdbc.sql(sql).params(List.of(params)).query(Long.class).single();
    }

    private static HikariDataSource unwrap(javax.sql.DataSource source) {
        try {
            return source.isWrapperFor(HikariDataSource.class) ? source.unwrap(HikariDataSource.class) : null;
        } catch (java.sql.SQLException e) {
            return null;
        }
    }

    String instance() {
        return instance;
    }

    private static String hostName() {
        try {
            String name = InetAddress.getLocalHost().getHostName();
            return name.length() > 64 ? name.substring(0, 64) : name;
        } catch (UnknownHostException e) {
            return "server";
        }
    }

    private static double rate(long count, int seconds) {
        return Telemetry.round(count / (double) seconds);
    }

    private static double percent(long part, long whole) {
        return whole == 0 ? 0 : Telemetry.round(100.0 * part / whole);
    }

    private static double ms(RollingSeries.Totals t, double p) {
        return Telemetry.round(t.percentile(p));
    }

    private static int mb(long bytes) {
        return (int) (bytes >> 20);
    }
}
