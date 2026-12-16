package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.HashSet;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Objects;
import java.util.Set;
import java.util.function.Function;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** How well the app runs on the phones of players: crashes, exceptions, frames, waiting, and which versions are out. */
@Service
class ClientHealth {
    record Version(String name, long sessions, long users, double crashFree, double exceptionsPer100, Double fps, Double startSeconds) {}

    /** @param versions users per "platform version" on that day */
    record Day(LocalDate date, long sessions, double crashFree, Map<String, Long> versions) {}

    record Device(String name, String os, long sessions, long users, double fps, double fpsLow, double frozen, double memoryMb,
                  long crashes) {}

    /** @param low the tenth percentile: one sample in ten was slower
     *  @param frozen percent of samples with a frame that looked frozen */
    record ScreenFps(String screen, String label, long samples, double low, double median, double high, double frozen) {}

    record Problem(String name, long count, long sessions, long users, List<String> versions, List<String> screens, Instant first,
                   Instant last, String detail, long sampleSession) {}

    record ApiProblem(String route, int status, String code, long count, long users, double waitedMs) {}

    /** @param player what players waited, server what the server needed, both in ms */
    record Hour(Instant at, Double player, Double server) {}

    record Health(long sessions, long crashes, double crashFree, long exceptions, double fpsMedian, double fpsLow, double frozenShare,
                  double startMedian, double start90, double playerMs, double serverMs, List<Day> days, List<Version> versions,
                  List<Device> devices, List<ScreenFps> screens, List<Analytics.Bucket> fps, List<Problem> problems,
                  List<ApiProblem> apiProblems, List<Hour> latency) {}

    /** A frame this long looks frozen. Android vitals uses the same limit. */
    private static final int FROZEN_MS = 700;
    /** With fewer sessions one crash would look like a disaster. */
    private static final int ENOUGH = 20;

    private static final class Frames {
        private final List<Double> fps = new ArrayList<>();
        private long frozen;
        private int memory;

        void add(double value, int longest, int mb) {
            fps.add(value);
            if (longest >= FROZEN_MS) frozen++;
            memory = Math.max(memory, mb);
        }

        double frozenShare() {
            return fps.isEmpty() ? 0 : Telemetry.round(100.0 * frozen / fps.size());
        }
    }

    /** The sessions of one version or one kind of phone. */
    private static final class Group {
        private long sessions;
        private long crashes;
        private long exceptions;
        private String os = "";
        private final Set<Long> users = new HashSet<>();
        private final List<Double> starts = new ArrayList<>();

        void add(long user, boolean crashed, int failed, Double start, String system) {
            sessions++;
            if (crashed) crashes++;
            exceptions += failed;
            users.add(user);
            if (start != null) starts.add(start);
            os = system;
        }
    }

    private final JdbcClient jdbc;
    private final GameClock clock;

    ClientHealth(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    Health health(int days) {
        LocalDate first = clock.today().minusDays(days - 1L);
        Timestamp from = Timestamp.from(first.atStartOfDay(clock.zone()).toInstant());

        Frames every = new Frames();
        Map<String, Frames> screenFrames = new LinkedHashMap<>();
        Map<String, Frames> deviceFrames = new HashMap<>();
        Map<String, Frames> versionFrames = new HashMap<>();
        jdbc.sql("""
                        SELECT e.name, s.device, CONCAT(s.platform, ' ', s.app_version), e.`value`, e.ms, e.extra FROM play_event e
                        JOIN play_session s ON s.id = e.session_id WHERE e.kind = 'PERF' AND e.`at` >= ? ORDER BY e.`at` DESC LIMIT 200000
                        """).param(from).query(r -> {
            Frames[] all = {every, screenFrames.computeIfAbsent(r.getString(1), k -> new Frames()),
                    deviceFrames.computeIfAbsent(r.getString(2), k -> new Frames()),
                    versionFrames.computeIfAbsent(r.getString(3), k -> new Frames())};
            for (Frames f : all) f.add(r.getDouble(4), r.getInt(5), r.getInt(6));
        });

        Group total = new Group();
        Map<LocalDate, Group> perDay = new LinkedHashMap<>();
        Map<LocalDate, Map<String, Set<Long>>> adoption = new HashMap<>();
        Map<String, Group> versions = new LinkedHashMap<>();
        Map<String, Group> devices = new LinkedHashMap<>();
        for (LocalDate d = first; !d.isAfter(clock.today()); d = d.plusDays(1)) perDay.put(d, new Group());
        jdbc.sql("""
                        SELECT started_at, user_id, CONCAT(platform, ' ', app_version), device, os, crashed, exceptions, start_ms
                        FROM play_session WHERE started_at >= ?
                        """).param(from).query(r -> {
            LocalDate day = LocalDate.ofInstant(r.getTimestamp(1).toInstant(), clock.zone());
            if (!perDay.containsKey(day)) return;
            long user = r.getLong(2);
            String version = r.getString(3).strip();
            double start = r.getDouble(8) / 1000;
            Double started = r.wasNull() ? null : start;
            Group[] all = {total, perDay.get(day), versions.computeIfAbsent(version, k -> new Group()),
                    devices.computeIfAbsent(r.getString(4), k -> new Group())};
            for (Group g : all) g.add(user, r.getBoolean(6), r.getInt(7), started, r.getString(5));
            adoption.computeIfAbsent(day, k -> new HashMap<>()).computeIfAbsent(version, k -> new HashSet<>()).add(user);
        });

        List<Day> dayRows = perDay.entrySet().stream().map(e -> {
            Map<String, Long> users = new LinkedHashMap<>();
            adoption.getOrDefault(e.getKey(), Map.of()).forEach((v, set) -> users.put(v, (long) set.size()));
            return new Day(e.getKey(), e.getValue().sessions, free(e.getValue()), users);
        }).toList();
        List<Version> versionRows = rows(versions, (name, g) -> {
            Frames f = versionFrames.get(name);
            return new Version(name, g.sessions, g.users.size(), free(g), Telemetry.round(100.0 * g.exceptions / g.sessions),
                    f == null ? null : Flows.at(Flows.sorted(f.fps), .5),
                    g.starts.isEmpty() ? null : Flows.at(Flows.sorted(g.starts), .5));
        });
        List<Device> deviceRows = rows(devices, (name, g) -> {
            Frames f = deviceFrames.getOrDefault(name, new Frames());
            double[] fps = Flows.sorted(f.fps);
            return new Device(name.isBlank() ? "(기종 모름)" : name, g.os, g.sessions, g.users.size(), Flows.at(fps, .5), Flows.at(fps, .1),
                    f.frozenShare(), f.memory, g.crashes);
        });
        List<ScreenFps> screenRows = screenFrames.entrySet().stream().map(e -> {
            double[] fps = Flows.sorted(e.getValue().fps);
            return new ScreenFps(e.getKey(), Screens.label(e.getKey()), fps.length, Flows.at(fps, .1), Flows.at(fps, .5),
                    Flows.at(fps, .9), e.getValue().frozenShare());
        }).sorted((a, b) -> Double.compare(a.low(), b.low())).toList();

        double[] fps = Flows.sorted(every.fps);
        double[] starts = Flows.sorted(total.starts);
        List<Hour> latency = latency(from, days);
        return new Health(total.sessions, total.crashes, free(total), total.exceptions, Flows.at(fps, .5), Flows.at(fps, .1),
                every.frozenShare(), Flows.at(starts, .5), Flows.at(starts, .9), average(latency, Hour::player),
                average(latency, Hour::server), dayRows, versionRows, deviceRows, screenRows, histogram(fps), problems(from),
                apiProblems(from), latency);
    }

    private static <T> List<T> rows(Map<String, Group> groups, java.util.function.BiFunction<String, Group, T> row) {
        return groups.entrySet().stream().sorted((a, b) -> Long.compare(b.getValue().sessions, a.getValue().sessions)).limit(40)
                .map(e -> row.apply(e.getKey(), e.getValue())).toList();
    }

    private static List<Analytics.Bucket> histogram(double[] fps) {
        String[] labels = {"10 미만", "10~20", "20~30", "30~40", "40~50", "50~60", "60 이상"};
        long[] bins = new long[labels.length];
        for (double f : fps) bins[(int) Math.min(labels.length - 1, f / 10)]++;
        List<Analytics.Bucket> list = new ArrayList<>();
        for (int i = 0; i < bins.length; i++) list.add(new Analytics.Bucket(labels[i], bins[i]));
        return list;
    }

    private List<Problem> problems(Timestamp from) {
        return jdbc.sql("""
                        SELECT e.name, COUNT(*), COUNT(DISTINCT e.session_id), COUNT(DISTINCT s.user_id),
                               GROUP_CONCAT(DISTINCT CONCAT(s.platform, ' ', s.app_version) SEPARATOR '|'),
                               GROUP_CONCAT(DISTINCT e.prev SEPARATOR '|'), MIN(e.`at`), MAX(e.`at`), MAX(e.detail), MAX(e.session_id)
                        FROM play_event e JOIN play_session s ON s.id = e.session_id WHERE e.kind = 'EXCEPTION' AND e.`at` >= ?
                        GROUP BY e.name ORDER BY COUNT(*) DESC LIMIT 60
                        """).param(from)
                .query((r, n) -> new Problem(r.getString(1), r.getLong(2), r.getLong(3), r.getLong(4), parts(r.getString(5)),
                        parts(r.getString(6)).stream().map(Screens::label).toList(), r.getTimestamp(7).toInstant(),
                        r.getTimestamp(8).toInstant(), r.getString(9), r.getLong(10))).list();
    }

    private static List<String> parts(String text) {
        return text == null || text.isBlank() ? List.of() : List.of(text.split("\\|"));
    }

    private List<ApiProblem> apiProblems(Timestamp from) {
        return jdbc.sql("""
                        SELECT e.name, e.`value`, COALESCE(e.detail, '') code, COUNT(*), COUNT(DISTINCT s.user_id), AVG(e.ms)
                        FROM play_event e JOIN play_session s ON s.id = e.session_id WHERE e.kind = 'API_ERROR' AND e.`at` >= ?
                        GROUP BY e.name, e.`value`, code ORDER BY COUNT(*) DESC LIMIT 40
                        """).param(from)
                .query((r, n) -> new ApiProblem(r.getString(1), r.getInt(2), r.getString(3), r.getLong(4), r.getLong(5),
                        Telemetry.round(r.getDouble(6)))).list();
    }

    /** The difference between the two lines is the network and the phone, which the server's own numbers never show. */
    private List<Hour> latency(Timestamp from, int days) {
        int step = days <= 2 ? 900 : days <= 7 ? 3600 : days <= 14 ? 7200 : 14_400;
        Map<Long, Double> player = averages("play_event WHERE kind = 'NET' AND `at` >= :from", "`at`", "ms", "`value`", step, from);
        if (player.isEmpty()) return List.of();
        Map<Long, Double> server = averages("ops_minute WHERE minute_at >= :from", "minute_at", "p50_ms", "requests", step, from);
        List<Hour> hours = new ArrayList<>();
        long start = (from.getTime() / 1000 + step - 1) / step * step;
        for (long t = start; t <= clock.now().getEpochSecond(); t += step)
            hours.add(new Hour(Instant.ofEpochSecond(t), player.get(t), server.get(t)));
        return hours;
    }

    private Map<Long, Double> averages(String rows, String time, String ms, String weight, int step, Timestamp from) {
        Map<Long, Double> result = new HashMap<>();
        jdbc.sql("SELECT FLOOR(UNIX_TIMESTAMP(" + time + ") / :step) * :step t, SUM(" + ms + " * " + weight + ") / NULLIF(SUM(" + weight
                + "), 0) FROM " + rows + " GROUP BY t").param("step", step).param("from", from).query(r -> {
            double value = r.getDouble(2);
            if (!r.wasNull()) result.put(r.getLong(1), Telemetry.round(value));
        });
        return result;
    }

    private static double average(List<Hour> hours, Function<Hour, Double> side) {
        return Telemetry.round(hours.stream().map(side).filter(Objects::nonNull).mapToDouble(Double::doubleValue).average().orElse(0));
    }

    /** Percent of the sessions of the last hours that did not crash. 100 when there are too few to say. */
    double crashFree(int hours) {
        long[] n = jdbc.sql("SELECT COUNT(*), COALESCE(SUM(crashed), 0) FROM play_session WHERE started_at >= ?")
                .param(Timestamp.from(clock.now().minus(Duration.ofHours(hours))))
                .query((r, i) -> new long[] {r.getLong(1), r.getLong(2)}).single();
        return n[0] < ENOUGH ? 100 : Telemetry.round(100.0 * (n[0] - n[1]) / n[0]);
    }

    long exceptions(int minutes) {
        return jdbc.sql("SELECT COUNT(*) FROM play_event WHERE kind = 'EXCEPTION' AND `at` >= ?")
                .param(Timestamp.from(clock.now().minus(Duration.ofMinutes(minutes)))).query(Long.class).single();
    }

    private static double free(Group g) {
        return g.sessions == 0 ? 100 : Telemetry.round(100.0 * (g.sessions - g.crashes) / g.sessions);
    }
}
