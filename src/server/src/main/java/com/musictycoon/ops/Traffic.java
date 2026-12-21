package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/**
 * How much the game asks of the server: by time, channel, app version and answer, against an earlier period, and
 * when the week is quiet enough for maintenance. ops_minute has the totals, ops_traffic the same minutes split up.
 */
@Service
class Traffic implements OpsTasks.Source {
    /** @param rps,p95,errors,online one value per step; null where no server was running */
    record Line(List<Double> rps, List<Double> p95, List<Double> errorRate, List<Integer> online) {}

    /** @param requests one value per step */
    record Part(String name, String label, long total, double errorRate, double p95, List<Long> requests) {}

    record Peak(Instant at, double value) {}

    record Summary(long requests, double averageRps, Peak rps, Peak online, double errorRate, double p95, long bytesIn, long bytesOut) {}

    /** @param hour 0~23, weekday 0 = Monday */
    record Cell(int weekday, int hour, double rps, double online) {}

    /** The calmest stretch of the week, seen over the last four weeks. */
    record Quiet(int weekday, int hour, int hours, double rps, double online, double shareOfPeak) {}

    /** One tenth of the minutes, ordered by load: what p95 was when the server was this busy. */
    record Load(double rpsFrom, double rpsTo, double p95, double worst) {}

    /** @param compared the line of the earlier period, moved onto the same steps
     *  @param minutes sampled minutes as [requests per second, p95] */
    record Overview(int hours, int stepSeconds, List<Instant> at, Line line, Line compared, Summary now, Summary before,
                    List<Part> channels, List<Part> clients, List<Part> statuses, List<Long> bytesIn, List<Long> bytesOut,
                    List<double[]> minutes, List<Load> load, List<Telemetry.Talker> talkers) {}

    record Week(List<Cell> cells, Quiet quiet, int weeks) {}

    private static final Map<Integer, Integer> STEP = Map.of(1, 60, 6, 120, 24, 300, 168, 1800, 720, 7200);
    private static final int QUIET_HOURS = 2;
    private static final int SAMPLES = 1200;

    private final JdbcClient jdbc;
    private final JdbcTemplate template;
    private final Telemetry telemetry;
    private final Pulse pulse;
    private final GameClock clock;
    private long lastMinute = Instant.now().getEpochSecond() / 60;

    Traffic(JdbcClient jdbc, JdbcTemplate template, Telemetry telemetry, Pulse pulse, GameClock clock) {
        this.jdbc = jdbc;
        this.template = template;
        this.telemetry = telemetry;
        this.pulse = pulse;
        this.clock = clock;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(OpsTasks.Task.everyProcess("트래픽 분류 기록", Duration.ofSeconds(5), this::store));
    }

    /** Writes the minutes that ended since the last run. */
    synchronized void store() {
        long current = Instant.now().getEpochSecond() / 60;
        List<Object[]> rows = new ArrayList<>();
        for (long minute = Math.max(lastMinute, current - 30); minute < current; minute++) {
            for (Domain d : Domain.values()) add(rows, minute, "CHANNEL", d.name(), telemetry.domain(d));
            for (var e : telemetry.clients().entrySet()) add(rows, minute, "CLIENT", e.getKey(), e.getValue());
            for (var e : telemetry.statuses().entrySet()) add(rows, minute, "STATUS", e.getKey(), e.getValue());
        }
        if (!rows.isEmpty())
            template.batchUpdate("""
                    INSERT INTO ops_traffic (minute_at, instance, dim, name, requests, client_errors, server_errors, p95_ms, bytes_in, bytes_out)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE requests = VALUES(requests)
                    """, rows);
        lastMinute = current;
    }

    private void add(List<Object[]> rows, long minute, String dim, String name, RollingSeries series) {
        RollingSeries.Totals t = series.window(minute * 60 + 59, 60);
        if (t.count == 0) return;
        rows.add(new Object[] {Timestamp.from(Instant.ofEpochSecond(minute * 60)), pulse.instance(), dim, name, t.count,
                t.clientErrors, t.serverErrors, Telemetry.round(t.percentile(.95)), t.bytesIn, t.bytesOut});
    }

    /** @param backHours how far back the compared period lies: 24 is the same time yesterday, 168 the same weekday */
    Overview overview(int hours, int backHours) {
        int step = STEP.getOrDefault(hours, Math.max(60, hours * 3600 / 300 / 60 * 60));
        int steps = hours * 3600 / step;
        // The step that is still filling would look like a drop, so the period ends with the last full one.
        long to = Instant.now().getEpochSecond() / step * step;
        long from = to - (long) steps * step;
        long back = backHours * 3600L;
        List<Instant> at = new ArrayList<>();
        for (int i = 0; i < steps; i++) at.add(Instant.ofEpochSecond(from + (long) i * step));

        long[] in = new long[steps];
        long[] out = new long[steps];
        jdbc.sql("""
                        SELECT FLOOR((UNIX_TIMESTAMP(minute_at) - :from) / :step) i, SUM(bytes_in), SUM(bytes_out) FROM ops_traffic
                        WHERE dim = 'CHANNEL' AND minute_at >= :start AND minute_at < :end GROUP BY i
                        """).param("from", from).param("step", step).param("start", stamp(from)).param("end", stamp(to)).query(r -> {
            int i = r.getInt(1);
            in[i] = r.getLong(2);
            out[i] = r.getLong(3);
        });
        List<double[]> minutes = minutes(from, to);
        return new Overview(hours, step, at, line(from, steps, step), line(from - back, steps, step), summary(from, to),
                summary(from - back, to - back), parts("CHANNEL", from, steps, step), parts("CLIENT", from, steps, step),
                parts("STATUS", from, steps, step), Arrays.stream(in).boxed().toList(), Arrays.stream(out).boxed().toList(),
                sample(minutes), load(minutes), telemetry.talkers(12));
    }

    private Line line(long from, int steps, int step) {
        Double[] rps = new Double[steps];
        Double[] p95 = new Double[steps];
        Double[] errors = new Double[steps];
        Integer[] online = new Integer[steps];
        jdbc.sql("""
                        SELECT FLOOR((UNIX_TIMESTAMP(minute_at) - :from) / :step) i, SUM(requests) / COUNT(DISTINCT minute_at) / 60,
                               MAX(p95_ms), 100 * SUM(server_errors) / GREATEST(SUM(requests), 1), MAX(online)
                        FROM ops_minute WHERE minute_at >= :start AND minute_at < :end GROUP BY i
                        """).param("from", from).param("step", step).param("start", stamp(from))
                .param("end", stamp(from + (long) steps * step)).query(r -> {
                    int i = r.getInt(1);
                    rps[i] = Telemetry.round(r.getDouble(2));
                    p95[i] = Telemetry.round(r.getDouble(3));
                    errors[i] = Telemetry.round(r.getDouble(4));
                    online[i] = r.getInt(5);
                });
        return new Line(Arrays.asList(rps), Arrays.asList(p95), Arrays.asList(errors), Arrays.asList(online));
    }

    private static final String MINUTES = """
            (SELECT minute_at, SUM(requests) requests, SUM(server_errors) errors, MAX(p95_ms) p95, MAX(online) online
             FROM ops_minute WHERE minute_at >= :start AND minute_at < :end GROUP BY minute_at) m
            """;

    private Summary summary(long from, long to) {
        double[] sums = jdbc.sql("""
                        SELECT COALESCE(SUM(requests), 0), COALESCE(AVG(requests) / 60, 0), COALESCE(SUM(errors), 0),
                               COALESCE(SUM(p95 * requests) / NULLIF(SUM(requests), 0), 0) FROM
                        """ + MINUTES).param("start", stamp(from)).param("end", stamp(to))
                .query((r, n) -> new double[] {r.getDouble(1), r.getDouble(2), r.getDouble(3), r.getDouble(4)}).single();
        long[] bytes = jdbc.sql("""
                        SELECT COALESCE(SUM(bytes_in), 0), COALESCE(SUM(bytes_out), 0) FROM ops_traffic
                        WHERE dim = 'CHANNEL' AND minute_at >= :start AND minute_at < :end
                        """).param("start", stamp(from)).param("end", stamp(to))
                .query((r, n) -> new long[] {r.getLong(1), r.getLong(2)}).single();
        return new Summary((long) sums[0], Telemetry.round(sums[1]), peak("requests / 60", from, to), peak("online", from, to),
                sums[0] == 0 ? 0 : Telemetry.round(100 * sums[2] / sums[0]), Telemetry.round(sums[3]), bytes[0], bytes[1]);
    }

    private Peak peak(String value, long from, long to) {
        return jdbc.sql("SELECT minute_at, " + value + " v FROM " + MINUTES + " ORDER BY v DESC, minute_at LIMIT 1")
                .param("start", stamp(from)).param("end", stamp(to))
                .query((r, n) -> new Peak(r.getTimestamp(1).toInstant(), Telemetry.round(r.getDouble(2)))).optional().orElse(null);
    }

    private List<Part> parts(String dim, long from, int steps, int step) {
        Map<String, long[]> requests = new LinkedHashMap<>();
        Map<String, double[]> sums = new LinkedHashMap<>(); // requests, server errors, p95 weighted by requests
        jdbc.sql("""
                        SELECT FLOOR((UNIX_TIMESTAMP(minute_at) - :from) / :step) i, name, SUM(requests), SUM(server_errors), SUM(p95_ms * requests)
                        FROM ops_traffic WHERE dim = :dim AND minute_at >= :start AND minute_at < :end GROUP BY i, name
                        """).param("from", from).param("step", step).param("dim", dim).param("start", stamp(from))
                .param("end", stamp(from + (long) steps * step)).query(r -> {
                    String name = r.getString(2);
                    requests.computeIfAbsent(name, k -> new long[steps])[r.getInt(1)] = r.getLong(3);
                    double[] sum = sums.computeIfAbsent(name, k -> new double[3]);
                    sum[0] += r.getLong(3);
                    sum[1] += r.getLong(4);
                    sum[2] += r.getDouble(5);
                });
        return sums.entrySet().stream().map(e -> {
            double[] sum = e.getValue();
            return new Part(e.getKey(), dim.equals("CHANNEL") ? Domain.valueOf(e.getKey()).label : e.getKey(), (long) sum[0],
                    Telemetry.round(100 * sum[1] / sum[0]), Telemetry.round(sum[2] / sum[0]),
                    Arrays.stream(requests.get(e.getKey())).boxed().toList());
        }).sorted((a, b) -> Long.compare(b.total(), a.total())).toList();
    }

    /** [requests per second, p95], quietest first. */
    private List<double[]> minutes(long from, long to) {
        return jdbc.sql("SELECT requests / 60, p95 FROM " + MINUTES + " WHERE requests > 0 ORDER BY requests")
                .param("start", stamp(from)).param("end", stamp(to))
                .query((r, n) -> new double[] {Telemetry.round(r.getDouble(1)), Telemetry.round(r.getDouble(2))}).list();
    }

    private static List<double[]> sample(List<double[]> sorted) {
        if (sorted.size() <= SAMPLES) return sorted;
        List<double[]> some = new ArrayList<>();
        for (int i = 0; i < SAMPLES; i++) some.add(sorted.get((int) ((long) i * (sorted.size() - 1) / (SAMPLES - 1))));
        return some;
    }

    static List<Load> load(List<double[]> sorted) {
        List<Load> tenths = new ArrayList<>();
        if (sorted.size() < 20) return tenths;
        for (int i = 0; i < 10; i++) {
            List<double[]> part = sorted.subList(i * sorted.size() / 10, (i + 1) * sorted.size() / 10);
            double[] p95 = part.stream().mapToDouble(m -> m[1]).sorted().toArray();
            tenths.add(new Load(part.get(0)[0], part.get(part.size() - 1)[0], p95[p95.length / 2], p95[(int) (p95.length * .95)]));
        }
        return tenths;
    }

    /** Averages per weekday and hour over the last four weeks, and the calmest two hours in a row. */
    Week week() {
        String offset = clock.zone().getRules().getOffset(clock.now()).getId().replace("Z", "+00:00");
        double[][] rps = new double[7][24];
        double[][] online = new double[7][24];
        boolean[][] seen = new boolean[7][24];
        List<Cell> cells = jdbc.sql("SELECT WEEKDAY(t) w, HOUR(t) h, AVG(requests) / 60, AVG(online) FROM (SELECT CONVERT_TZ(minute_at, '+00:00', '"
                        + offset + "') t, SUM(requests) requests, MAX(online) online FROM ops_minute WHERE minute_at >= ? GROUP BY minute_at) m "
                        + "GROUP BY w, h ORDER BY w, h").param(Timestamp.from(Instant.now().minus(Duration.ofDays(28))))
                .query((r, n) -> new Cell(r.getInt(1), r.getInt(2), Telemetry.round(r.getDouble(3)), Telemetry.round(r.getDouble(4)))).list();
        double top = 0;
        for (Cell c : cells) {
            rps[c.weekday()][c.hour()] = c.rps();
            online[c.weekday()][c.hour()] = c.online();
            seen[c.weekday()][c.hour()] = true;
            top = Math.max(top, c.rps());
        }
        Quiet best = null;
        for (int i = 0; i < 7 * 24; i++) {
            double r = 0, o = 0;
            boolean whole = true;
            for (int k = 0; k < QUIET_HOURS; k++) {
                int at = (i + k) % (7 * 24);
                whole &= seen[at / 24][at % 24];
                r += rps[at / 24][at % 24] / QUIET_HOURS;
                o += online[at / 24][at % 24] / QUIET_HOURS;
            }
            if (whole && (best == null || r < best.rps()))
                best = new Quiet(i / 24, i % 24, QUIET_HOURS, Telemetry.round(r), Telemetry.round(o), top == 0 ? 0 : Telemetry.round(100 * r / top));
        }
        Instant first = jdbc.sql("SELECT MIN(minute_at) FROM ops_minute").query(Timestamp.class).optional().map(Timestamp::toInstant)
                .orElse(Instant.now());
        return new Week(cells, best, (int) Math.clamp(Duration.between(first, Instant.now()).toDays() / 7, 0, 4));
    }

    /**
     * Players online now against the same minutes yesterday, in percent. 0 when there is too little to compare: a
     * handful of people leaving is not an outage.
     */
    double onlineChange() {
        long now = Instant.now().getEpochSecond();
        Double before = jdbc.sql("SELECT AVG(online) FROM ops_minute WHERE minute_at >= ? AND minute_at < ?")
                .params(stamp(now - 86_400 - 300), stamp(now - 86_400 + 300)).query((r, n) -> {
                    double v = r.getDouble(1);
                    return r.wasNull() ? null : v;
                }).list().get(0);
        if (before == null || before < 10) return 0;
        return Telemetry.round(100 * (telemetry.online(300) - before) / before);
    }

    private static Timestamp stamp(long second) {
        return Timestamp.from(Instant.ofEpochSecond(second));
    }
}
