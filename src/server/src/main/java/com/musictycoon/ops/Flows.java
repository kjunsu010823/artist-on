package com.musictycoon.ops;

import java.sql.ResultSet;
import java.sql.SQLException;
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

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** How players move through the app: paths, screens, buttons, funnels, and single sessions event by event. */
@Service
class Flows {
    /**
     * Which sessions to look at. Empty fields do not filter.
     * @param who NEW (within a day of signing up), RETURNING or empty
     */
    record Filter(int days, String platform, String version, String who) {}

    /**
     * @param dwell median seconds spent here, dwell90 the 90th percentile
     * @param exits sessions that ended here
     * @param bounces visits left again within three seconds to where the player came from
     */
    record ScreenStat(String id, String label, String room, long visits, long sessions, double dwell, double dwell90, long exits,
                      long bounces, long taps, long apiErrors, long exceptions, Double fps) {}

    record Move(String from, String to, long count) {}

    /** @param step 0 is the chosen screen, 1 the next one, -1 the one before */
    record Node(int step, String id, String label, long count) {}

    record Link(int step, String from, String to, long count) {}

    /** @param rage how often someone hit it three times within a second and a half: it did not seem to work */
    record Button(String screen, String name, String caption, long taps, long sessions, long rage) {}

    record Overview(long sessions, long allSessions, List<Screens.Screen> names, List<ScreenStat> screens, List<Move> moves,
                    List<Button> buttons, List<String> platforms, List<String> versions) {}

    record Path(String start, boolean forward, long sessions, List<Node> nodes, List<Link> links) {}

    /** @param lostAt the screens where sessions ended that did this step but not the next one */
    record FunnelStep(String key, String label, long sessions, Double medianSeconds, List<Move> lostAt) {}

    record Session(long id, long userId, String agency, String platform, String version, String device, String os, Instant startedAt,
                   Instant lastAt, long playMs, boolean live, String screen, int screens, int taps, int apiErrors, int exceptions,
                   boolean crashed, Integer startMs) {}

    record Event(int seq, Instant at, String kind, String name, String label, String prev, Integer ms, Double value, Integer extra,
                 String detail) {}

    record Money(Instant at, long delta, long balance, String reason) {}

    record Replay(Session session, List<Event> events, List<Money> money, boolean cut) {}

    record Day(LocalDate date, long sessions, long users, double median, double p90, double perUser) {}

    record Sessions(List<Day> days, List<Analytics.Bucket> lengths, long sessions, long users, double median, double p90,
                    double screensPerSession, List<Analytics.Bucket> endings) {}

    record Present(String screen, String label, String room, long players) {}

    /** One screen a session was on, with how long. */
    private record Visit(String screen, double seconds) {}

    private record Chosen(String sql, Map<String, Object> params) {}

    /** More sessions than this do not change the picture, only the waiting time. The latest ones are used. */
    static final int MOST = 5000;
    private static final int REPLAY_EVENTS = 3000;
    private static final int PATH_WIDTH = 7;
    static final String OTHER = "(기타)";
    static final String END = "(종료)";
    static final String BEGIN = "(앱 시작)";

    private static final double[] LENGTHS = {1, 3, 5, 10, 20, 30, 60};
    private static final String[] LENGTH_LABELS =
            {"1분 미만", "1~3분", "3~5분", "5~10분", "10~20분", "20~30분", "30~60분", "1시간 이상"};

    private static final String SESSION = """
            SELECT s.id, s.user_id, a.name, s.platform, s.app_version, s.device, s.os, s.started_at, s.last_at, s.play_ms, s.foreground,
                   s.screen, s.screens, s.taps, s.api_errors, s.exceptions, s.crashed, s.start_ms
            FROM play_session s LEFT JOIN agency a ON a.user_id = s.user_id
            """;

    private final JdbcClient jdbc;
    private final GameClock clock;

    Flows(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    private Chosen choose(Filter f) {
        StringBuilder sql = new StringBuilder("SELECT s.id FROM play_session s");
        Map<String, Object> params = new HashMap<>();
        if (!blank(f.who())) sql.append(" JOIN user_account u ON u.id = s.user_id");
        sql.append(" WHERE s.started_at >= :from");
        params.put("from", Timestamp.from(clock.now().minus(Duration.ofDays(f.days()))));
        if (!blank(f.platform())) {
            sql.append(" AND s.platform = :platform");
            params.put("platform", f.platform());
        }
        if (!blank(f.version())) {
            sql.append(" AND s.app_version = :version");
            params.put("version", f.version());
        }
        if (!blank(f.who()))
            sql.append(" AND s.started_at ").append(f.who().equals("NEW") ? "<" : ">=").append(" u.created_at + INTERVAL 1 DAY");
        return new Chosen(sql.toString(), params);
    }

    private static String latest(Chosen c) {
        return "(" + c.sql() + " ORDER BY s.started_at DESC LIMIT " + MOST + ") c";
    }

    /** The screens of each session in order. The last one has no end of its own: it lasts until the session does. */
    private Map<Long, List<Visit>> visits(Chosen c) {
        record Row(String name, long at) {}
        Map<Long, Long> ends = new HashMap<>();
        Map<Long, List<Row>> rows = new LinkedHashMap<>();
        jdbc.sql("SELECT e.session_id, e.name, e.`at` FROM " + latest(c)
                + " JOIN play_event e ON e.session_id = c.id AND e.kind = 'SCREEN' ORDER BY e.session_id, e.seq").params(c.params()).query(r -> {
            rows.computeIfAbsent(r.getLong(1), k -> new ArrayList<>()).add(new Row(r.getString(2), r.getTimestamp(3).getTime()));
        });
        jdbc.sql("SELECT s.id, s.last_at FROM " + latest(c) + " JOIN play_session s ON s.id = c.id").params(c.params()).query(r -> {
            ends.put(r.getLong(1), r.getTimestamp(2).getTime());
        });
        Map<Long, List<Visit>> visits = new LinkedHashMap<>();
        rows.forEach((session, list) -> {
            List<Visit> walk = new ArrayList<>();
            for (int i = 0; i < list.size(); i++) {
                long end = i + 1 < list.size() ? list.get(i + 1).at() : ends.getOrDefault(session, list.get(i).at());
                walk.add(new Visit(list.get(i).name(), Math.max(0, (end - list.get(i).at()) / 1000.0)));
            }
            visits.put(session, walk);
        });
        return visits;
    }

    Overview overview(Filter f) {
        Chosen c = choose(f);
        Map<Long, List<Visit>> visits = visits(c);
        Map<String, List<Double>> dwell = new HashMap<>();
        Map<String, Long> sessions = new HashMap<>();
        Map<String, Long> exits = new HashMap<>();
        Map<String, Long> bounces = new HashMap<>();
        Map<String, Map<String, Long>> moves = new HashMap<>();
        for (List<Visit> walk : visits.values()) {
            walk.stream().map(Visit::screen).distinct().forEach(s -> sessions.merge(s, 1L, Long::sum));
            for (int i = 0; i < walk.size(); i++) {
                Visit v = walk.get(i);
                dwell.computeIfAbsent(v.screen(), k -> new ArrayList<>()).add(v.seconds());
                if (i + 1 == walk.size()) {
                    exits.merge(v.screen(), 1L, Long::sum);
                    continue;
                }
                String next = walk.get(i + 1).screen();
                moves.computeIfAbsent(v.screen(), k -> new HashMap<>()).merge(next, 1L, Long::sum);
                if (i > 0 && v.seconds() < 3 && walk.get(i - 1).screen().equals(next)) bounces.merge(v.screen(), 1L, Long::sum);
            }
        }

        Map<String, long[]> counts = new HashMap<>(); // taps, api errors, exceptions
        Map<String, Double> fps = new HashMap<>();
        jdbc.sql("""
                        SELECT IF(e.kind = 'PERF', e.name, e.prev) screen, SUM(e.kind = 'TAP'), SUM(e.kind = 'API_ERROR'),
                               SUM(e.kind = 'EXCEPTION'), AVG(IF(e.kind = 'PERF', e.`value`, NULL)) FROM
                        """ + latest(c) + " JOIN play_event e ON e.session_id = c.id AND e.kind IN ('TAP', 'API_ERROR', 'EXCEPTION', 'PERF')"
                        + " GROUP BY screen").params(c.params()).query(r -> {
            counts.put(r.getString(1), new long[] {r.getLong(2), r.getLong(3), r.getLong(4)});
            double average = r.getDouble(5);
            if (!r.wasNull()) fps.put(r.getString(1), Telemetry.round(average));
        });
        List<ScreenStat> screens = dwell.entrySet().stream().map(e -> {
            double[] seconds = sorted(e.getValue());
            Screens.Screen s = Screens.of(e.getKey());
            long[] n = counts.getOrDefault(s.id(), new long[3]);
            return new ScreenStat(s.id(), s.label(), s.room(), seconds.length, sessions.get(s.id()), at(seconds, .5), at(seconds, .9),
                    exits.getOrDefault(s.id(), 0L), bounces.getOrDefault(s.id(), 0L), n[0], n[1], n[2], fps.get(s.id()));
        }).sorted((a, b) -> Long.compare(b.visits(), a.visits())).toList();
        List<Move> all = new ArrayList<>();
        moves.forEach((from, to) -> to.forEach((s, n) -> all.add(new Move(from, s, n))));
        all.sort((a, b) -> Long.compare(b.count(), a.count()));

        long total = jdbc.sql("SELECT COUNT(*) FROM (" + c.sql() + ") x").params(c.params()).query(Long.class).single();
        Object from = c.params().get("from");
        return new Overview(visits.size(), total, Screens.ALL, screens, all, buttons(c),
                jdbc.sql("SELECT DISTINCT platform FROM play_session WHERE started_at >= ? ORDER BY 1").param(from).query(String.class).list(),
                jdbc.sql("SELECT DISTINCT app_version FROM play_session WHERE started_at >= ? ORDER BY 1 DESC").param(from)
                        .query(String.class).list());
    }

    /** Counted here and not in SQL: the events come in order already, and a window function would sort them all again. */
    private List<Button> buttons(Chosen c) {
        record Key(String screen, String name) {}
        final class Count {
            private String caption;
            private long taps;
            private long sessions;
            private long rage;
            private long session = -1;
            private long last;
            private long beforeLast;
        }
        Map<Key, Count> counts = new HashMap<>();
        jdbc.sql("SELECT e.session_id, e.prev, e.name, e.detail, e.`at` FROM " + latest(c)
                + " JOIN play_event e ON e.session_id = c.id AND e.kind = 'TAP' ORDER BY e.session_id, e.seq").params(c.params()).query(r -> {
            Count n = counts.computeIfAbsent(new Key(r.getString(2), r.getString(3)), k -> new Count());
            long at = r.getTimestamp(5).getTime();
            if (n.session != r.getLong(1)) {
                n.session = r.getLong(1);
                n.sessions++;
                n.last = n.beforeLast = 0;
            }
            n.taps++;
            if (n.caption == null) n.caption = r.getString(4);
            if (n.beforeLast > 0 && at - n.beforeLast < 1500) n.rage++;
            n.beforeLast = n.last;
            n.last = at;
        });
        return counts.entrySet().stream().map(e -> {
            Count n = e.getValue();
            return new Button(e.getKey().screen(), e.getKey().name(), Screens.button(e.getKey().name(), n.caption), n.taps, n.sessions, n.rage);
        }).sorted((a, b) -> Long.compare(b.taps(), a.taps())).limit(200).toList();
    }

    /**
     * Where sessions go from a screen (or where they came from), step by step. Each session counts once, from the first
     * time it was there. A step shows its busiest screens; the rest is one node.
     */
    Path path(Filter f, String start, boolean forward, int steps) {
        List<List<String>> walks = new ArrayList<>();
        for (List<Visit> walk : visits(choose(f)).values()) {
            List<String> names = walk.stream().map(Visit::screen).toList();
            int at = blank(start) ? 0 : names.indexOf(start);
            if (at < 0) continue;
            List<String> part = new ArrayList<>();
            for (int i = 0; i <= steps; i++) {
                int index = forward ? at + i : at - i;
                if (index < 0 || index >= names.size()) {
                    part.add(forward ? END : BEGIN);
                    break;
                }
                part.add(names.get(index));
            }
            walks.add(part);
        }
        List<Node> nodes = new ArrayList<>();
        List<Map<String, Long>> perStep = new ArrayList<>();
        for (int i = 0; i <= steps; i++) {
            Map<String, Long> counts = new HashMap<>();
            for (List<String> w : walks) if (i < w.size()) counts.merge(w.get(i), 1L, Long::sum);
            List<String> kept = counts.entrySet().stream().filter(e -> !e.getKey().startsWith("("))
                    .sorted(Map.Entry.<String, Long>comparingByValue().reversed()).limit(PATH_WIDTH).map(Map.Entry::getKey).toList();
            Map<String, Long> shown = new LinkedHashMap<>();
            counts.forEach((name, n) -> shown.merge(name.startsWith("(") || kept.contains(name) ? name : OTHER, n, Long::sum));
            perStep.add(shown);
            int step = forward ? i : -i;
            shown.entrySet().stream().sorted(Map.Entry.<String, Long>comparingByValue().reversed())
                    .forEach(e -> nodes.add(new Node(step, e.getKey(), Screens.label(e.getKey()), e.getValue())));
        }
        record Step(int at, String from, String to) {}
        Map<Step, Long> links = new LinkedHashMap<>();
        for (List<String> w : walks)
            for (int i = 0; i + 1 < w.size(); i++)
                links.merge(new Step(i, shown(w.get(i), perStep.get(i)), shown(w.get(i + 1), perStep.get(i + 1))), 1L, Long::sum);
        return new Path(blank(start) ? "" : start, forward, walks.size(), nodes, links.entrySet().stream()
                .map(e -> new Link(forward ? e.getKey().at() : -e.getKey().at(), e.getKey().from(), e.getKey().to(), e.getValue())).toList());
    }

    private static String shown(String name, Map<String, Long> step) {
        return step.containsKey(name) ? name : OTHER;
    }

    /**
     * Sessions that did every step in this order; other things may happen in between.
     * @param steps "SCREEN:Production" or "TAP:Start" (a button by its name)
     */
    List<FunnelStep> funnel(Filter f, List<String> steps) {
        if (steps.size() < 2 || steps.size() > 8) throw bad("단계는 2개에서 8개까지 고를 수 있습니다.");
        List<String[]> wanted = steps.stream().map(s -> s.split(":", 2)).toList();
        if (wanted.stream().anyMatch(w -> w.length != 2 || !List.of("SCREEN", "TAP").contains(w[0]))) throw bad("알 수 없는 단계입니다.");
        Chosen c = choose(f);
        c.params().put("names", wanted.stream().map(w -> w[1]).distinct().toList());
        Map<Long, long[]> progress = new HashMap<>(); // steps done, time of the last one
        Map<Integer, List<Double>> waits = new HashMap<>();
        jdbc.sql("SELECT e.session_id, e.kind, e.name, e.`at` FROM " + latest(c) + " JOIN play_event e ON e.session_id = c.id "
                        + "AND e.kind IN ('SCREEN', 'TAP') AND e.name IN (:names) ORDER BY e.session_id, e.seq")
                .params(c.params()).query(r -> {
                    long[] state = progress.computeIfAbsent(r.getLong(1), k -> new long[2]);
                    int next = (int) state[0];
                    if (next >= wanted.size() || !wanted.get(next)[0].equals(r.getString(2)) || !wanted.get(next)[1].equals(r.getString(3)))
                        return;
                    long at = r.getTimestamp(4).getTime();
                    if (next > 0) waits.computeIfAbsent(next, k -> new ArrayList<>()).add((at - state[1]) / 1000.0);
                    state[0]++;
                    state[1] = at;
                });
        Map<Long, String> last = new HashMap<>();
        jdbc.sql("SELECT s.id, s.screen FROM " + latest(c) + " JOIN play_session s ON s.id = c.id").params(c.params()).query(r -> {
            last.put(r.getLong(1), r.getString(2));
        });
        List<FunnelStep> result = new ArrayList<>();
        for (int i = 0; i < wanted.size(); i++) {
            int done = i + 1;
            Map<String, Long> lost = new HashMap<>();
            if (done < wanted.size()) progress.forEach((session, state) -> {
                if (state[0] == done) lost.merge(Screens.label(last.getOrDefault(session, "")), 1L, Long::sum);
            });
            String name = wanted.get(i)[1];
            result.add(new FunnelStep(steps.get(i), wanted.get(i)[0].equals("SCREEN") ? Screens.label(name) : name,
                    progress.values().stream().filter(s -> s[0] >= done).count(),
                    waits.containsKey(i) ? at(sorted(waits.get(i)), .5) : null,
                    lost.entrySet().stream().sorted(Map.Entry.<String, Long>comparingByValue().reversed()).limit(4)
                            .map(e -> new Move(name, e.getKey(), e.getValue())).toList()));
        }
        return result;
    }

    /** @param kind all, live, trouble (a crash, an exception or several failed calls) or long */
    List<Session> sessions(String kind, Long userId, String query, int limit) {
        StringBuilder where = new StringBuilder(" WHERE 1 = 1");
        List<Object> params = new ArrayList<>();
        if (userId != null) {
            where.append(" AND s.user_id = ?");
            params.add(userId);
        }
        if (!blank(query)) {
            String q = query.strip();
            boolean number = q.length() < 18 && q.chars().allMatch(ch -> ch >= '0' && ch <= '9');
            String like = "%" + OpsAudit.like(q) + "%";
            where.append(number ? " AND (s.user_id = ? OR a.name LIKE ?)" : " AND (s.device LIKE ? OR a.name LIKE ?)");
            params.add(number ? Long.parseLong(q) : like);
            params.add(like);
        }
        switch (kind) {
            case "live" -> {
                where.append(" AND s.last_at >= ? AND s.foreground = TRUE");
                params.add(liveSince());
            }
            case "trouble" -> where.append(" AND (s.crashed = TRUE OR s.exceptions > 0 OR s.api_errors > 2)");
            case "long" -> where.append(" AND s.play_ms > 1800000");
            default -> { }
        }
        params.add(limit);
        return jdbc.sql(SESSION + where + " ORDER BY s.started_at DESC LIMIT ?").params(params).query((r, n) -> session(r)).list();
    }

    Replay replay(long id) {
        Session session = jdbc.sql(SESSION + " WHERE s.id = ?").param(id).query((r, n) -> session(r)).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "SESSION_NOT_FOUND", "세션을 찾을 수 없습니다."));
        List<Event> events = jdbc.sql("""
                        SELECT seq, `at`, kind, name, prev, ms, `value`, extra, detail FROM play_event WHERE session_id = ? ORDER BY seq LIMIT ?
                        """).params(id, REPLAY_EVENTS + 1)
                .query((r, n) -> new Event(r.getInt(1), r.getTimestamp(2).toInstant(), r.getString(3), r.getString(4),
                        r.getString(3).equals("TAP") ? Screens.button(r.getString(4), r.getString(9)) : Screens.label(r.getString(4)),
                        r.getString(5), r.getObject(6, Integer.class), r.getObject(7, Double.class),
                        r.getObject(8, Integer.class), r.getString(9))).list();
        List<Money> money = jdbc.sql("""
                        SELECT l.created_at, l.delta, l.balance_after, l.reason FROM currency_ledger l JOIN agency a ON a.id = l.agency_id
                        WHERE a.user_id = ? AND l.created_at BETWEEN ? AND ? ORDER BY l.id LIMIT 500
                        """).params(session.userId(), Timestamp.from(session.startedAt()), Timestamp.from(session.lastAt()))
                .query((r, n) -> new Money(r.getTimestamp(1).toInstant(), r.getLong(2), r.getLong(3), r.getString(4))).list();
        boolean cut = events.size() > REPLAY_EVENTS;
        return new Replay(session, cut ? events.subList(0, REPLAY_EVENTS) : events, money, cut);
    }

    Sessions summary(int days) {
        LocalDate first = clock.today().minusDays(days - 1L);
        Map<LocalDate, List<Double>> minutes = new LinkedHashMap<>();
        Map<LocalDate, Set<Long>> users = new HashMap<>();
        for (LocalDate d = first; !d.isAfter(clock.today()); d = d.plusDays(1)) minutes.put(d, new ArrayList<>());
        long[] screens = new long[1];
        Map<String, Long> endings = new HashMap<>();
        Timestamp live = liveSince();
        jdbc.sql("SELECT started_at, play_ms, user_id, screens, screen, last_at FROM play_session WHERE started_at >= ?")
                .param(Timestamp.from(first.atStartOfDay(clock.zone()).toInstant())).query(r -> {
                    LocalDate day = LocalDate.ofInstant(r.getTimestamp(1).toInstant(), clock.zone());
                    if (!minutes.containsKey(day)) return;
                    minutes.get(day).add(r.getLong(2) / 60_000.0);
                    users.computeIfAbsent(day, k -> new HashSet<>()).add(r.getLong(3));
                    screens[0] += r.getInt(4);
                    if (r.getTimestamp(6).before(live)) endings.merge(Screens.label(r.getString(5)), 1L, Long::sum);
                });
        double[] all = sorted(minutes.values().stream().flatMap(List::stream).toList());
        long[] bins = new long[LENGTHS.length + 1];
        for (double m : all) {
            int i = 0;
            while (i < LENGTHS.length && m >= LENGTHS[i]) i++;
            bins[i]++;
        }
        List<Analytics.Bucket> lengths = new ArrayList<>();
        for (int i = 0; i < bins.length; i++) lengths.add(new Analytics.Bucket(LENGTH_LABELS[i], bins[i]));
        List<Day> rows = minutes.entrySet().stream().map(e -> {
            double[] m = sorted(e.getValue());
            int people = users.getOrDefault(e.getKey(), Set.of()).size();
            return new Day(e.getKey(), m.length, people, at(m, .5), at(m, .9), people == 0 ? 0 : Telemetry.round(m.length / (double) people));
        }).toList();
        long everyone = users.values().stream().flatMap(Set::stream).distinct().count();
        return new Sessions(rows, lengths, all.length, everyone, at(all, .5), at(all, .9),
                all.length == 0 ? 0 : Telemetry.round(screens[0] / (double) all.length),
                endings.entrySet().stream().sorted(Map.Entry.<String, Long>comparingByValue().reversed()).limit(12)
                        .map(e -> new Analytics.Bucket(e.getKey(), e.getValue())).toList());
    }

    /** Who is where right now, from the last report of every open app. */
    List<Present> present() {
        return jdbc.sql("""
                        SELECT screen, COUNT(DISTINCT user_id) FROM play_session WHERE last_at >= ? AND foreground = TRUE
                        GROUP BY screen ORDER BY COUNT(*) DESC
                        """).param(liveSince()).query((r, n) -> {
            Screens.Screen s = Screens.of(r.getString(1));
            return new Present(s.id(), s.label(), s.room(), r.getLong(2));
        }).list();
    }

    private Timestamp liveSince() {
        return Timestamp.from(clock.now().minusSeconds(PlayTracking.LIVE_SECONDS));
    }

    private Session session(ResultSet r) throws SQLException {
        Timestamp last = r.getTimestamp(9);
        return new Session(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4), r.getString(5), r.getString(6), r.getString(7),
                r.getTimestamp(8).toInstant(), last.toInstant(), r.getLong(10), r.getBoolean(11) && !last.before(liveSince()),
                Screens.label(r.getString(12)), r.getInt(13), r.getInt(14), r.getInt(15), r.getInt(16), r.getBoolean(17),
                r.getObject(18, Integer.class));
    }

    static double[] sorted(List<Double> values) {
        return values.stream().filter(Objects::nonNull).mapToDouble(Double::doubleValue).sorted().toArray();
    }

    /** The value below which this share of a sorted list lies. */
    static double at(double[] sorted, double share) {
        return sorted.length == 0 ? 0 : Telemetry.round(sorted[(int) Math.min(sorted.length - 1, Math.floor(share * sorted.length))]);
    }

    private static boolean blank(String text) {
        return text == null || text.isBlank();
    }

    private static ApiException bad(String message) {
        return new ApiException(HttpStatus.BAD_REQUEST, "BAD_FUNNEL", message);
    }
}
