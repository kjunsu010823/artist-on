package com.musictycoon.ops;

import java.time.Instant;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.Deque;
import java.util.EnumMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

import org.springframework.stereotype.Component;

/**
 * Live numbers about the player API, in memory: the last hour per channel in 10-second slots, the last hour per route
 * in minutes, who was active, and the requests worth looking at. ops_minute keeps the longer history.
 */
@Component
class Telemetry {
    record RouteStat(String method, String route, String domain, long count, double perMinute, double p50, double p95,
                     double p99, double clientErrorRate, double serverErrorRate, double sqlPerRequest, double sqlMs, long bytesOut) {}

    /** A player by requests of the last five minutes. */
    record Talker(long userId, int requests, int peakPerMinute, int refused, Instant lastSeenAt) {}

    record Trace(String id, Instant at, String method, String route, String domain, int status, double ms, int sqlCount,
                 double sqlMs, Long userId, String errorCode, List<RequestTrace.Span> spans) {}

    /** The last hour, minute by minute. Every list has one value per minute, oldest first. */
    record Timeline(List<Instant> at, List<ChannelLine> channels, double[] latencyEdges, List<long[]> latency) {}

    record ChannelLine(String id, String label, List<Long> count, List<Double> p95, List<Long> clientErrors,
                       List<Long> serverErrors) {}

    /** Requests of one player per minute slot, to spot machines. */
    static final class PlayerActivity {
        volatile Instant lastSeen;
        private final long[] stamps = new long[5];
        private final int[] requests = new int[5];
        private final int[] refused = new int[5];

        synchronized void hit(long minute, int status) {
            int i = (int) (minute % 5);
            if (stamps[i] != minute) {
                stamps[i] = minute;
                requests[i] = refused[i] = 0;
            }
            requests[i]++;
            if (status == 400 || status == 403 || status == 404 || status == 409) refused[i]++;
        }

        /** {requests in the busiest minute, refused in 5 minutes, all in 5 minutes} */
        synchronized int[] recent(long minute) {
            int peak = 0;
            int bad = 0;
            int all = 0;
            for (int i = 0; i < 5; i++) {
                if (stamps[i] <= minute - 5 || stamps[i] > minute) continue;
                peak = Math.max(peak, requests[i]);
                bad += refused[i];
                all += requests[i];
            }
            return new int[] {peak, bad, all};
        }
    }

    static final int SLOT = 10;
    private static final int HOUR_SLOTS = 360;
    private static final double SLOW_MS = 300;
    private static final int MANY_SQL = 40;
    private static final int KEPT_TRACES = 400;
    private static final int MAX_CLIENTS = 40;
    static final String UNKNOWN_CLIENT = "알 수 없음";

    final RollingSeries total = new RollingSeries(SLOT, HOUR_SLOTS);
    private final Map<Domain, RollingSeries> domains = new EnumMap<>(Domain.class);
    private final ConcurrentHashMap<String, RollingSeries> routes = new ConcurrentHashMap<>();
    private final ConcurrentHashMap<String, RollingSeries> clients = new ConcurrentHashMap<>();
    private final ConcurrentHashMap<String, RollingSeries> statuses = new ConcurrentHashMap<>();
    private final ConcurrentHashMap<Long, PlayerActivity> players = new ConcurrentHashMap<>();
    private final Deque<Trace> notable = new ArrayDeque<>();
    private final Deque<Trace> latest = new ArrayDeque<>();

    Telemetry() {
        for (Domain d : Domain.values()) domains.put(d, new RollingSeries(SLOT, HOUR_SLOTS));
    }

    void record(String method, String path, int status, RequestTrace trace) {
        double ms = trace.elapsedMs();
        Instant now = Instant.now();
        long second = now.getEpochSecond();
        Domain domain = Domain.of(path);
        // A refusal the operator chose (maintenance, a locked channel) is not a fault of the server: it counts as refused.
        boolean chosen = "MAINTENANCE".equals(trace.errorCode) || "FEATURE_LOCKED".equals(trace.errorCode);
        int counted = chosen ? 423 : status;
        String route = trace.route == null ? "(없는 주소)" : trace.route;

        // The header is free text from outside: past a limit new names share one series.
        String client = clients.containsKey(trace.client) || clients.size() < MAX_CLIENTS ? trace.client : UNKNOWN_CLIENT;
        for (RollingSeries series : List.of(total, domains.get(domain),
                routes.computeIfAbsent(method + " " + route, k -> new RollingSeries(60, 60)),
                clients.computeIfAbsent(client, k -> new RollingSeries(60, 60)),
                statuses.computeIfAbsent(Integer.toString(status), k -> new RollingSeries(60, 60))))
            // An AI question waits 5-20 s for the model by design. In the fleet total it would set the p95 (and its
            // "slow" alert) on its own at low traffic, so there it counts as a request and an error but not as a time;
            // the AI channel and ai.latency keep its time.
            series.record(second, counted, ms, trace.sqlCount, trace.sqlMs, trace.bytesIn, trace.bytesOut,
                    series != total || domain != Domain.AI);
        if (trace.userId != null) {
            PlayerActivity activity = players.computeIfAbsent(trace.userId, k -> new PlayerActivity());
            activity.lastSeen = now;
            activity.hit(second / 60, counted);
        }

        boolean keep = ms >= SLOW_MS || counted >= 500 || trace.sqlCount >= MANY_SQL;
        Trace row = new Trace(trace.id, now, method, route, domain.name(), status, round(ms), trace.sqlCount,
                round(trace.sqlMs), trace.userId, trace.errorCode, List.copyOf(trace.spans));
        synchronized (latest) {
            push(latest, row);
            if (keep) push(notable, row);
        }
    }

    /** The app said it is open. It counts as being here, not as a request the player made. */
    void seen(long userId) {
        players.computeIfAbsent(userId, k -> new PlayerActivity()).lastSeen = Instant.now();
    }

    private static void push(Deque<Trace> queue, Trace row) {
        if (queue.size() >= KEPT_TRACES) queue.removeFirst();
        queue.addLast(row);
    }

    RollingSeries domain(Domain d) {
        return domains.get(d);
    }

    Map<String, RollingSeries> clients() {
        return clients;
    }

    Map<String, RollingSeries> statuses() {
        return statuses;
    }

    List<Talker> talkers(int limit) {
        long minute = Instant.now().getEpochSecond() / 60;
        return players.entrySet().stream().map(e -> {
            int[] recent = e.getValue().recent(minute);
            return new Talker(e.getKey(), recent[2], recent[0], recent[1], e.getValue().lastSeen);
        }).filter(t -> t.requests() > 0).sorted(Comparator.comparingInt(Talker::requests).reversed()).limit(limit).toList();
    }

    long online(int seconds) {
        Instant since = Instant.now().minusSeconds(seconds);
        return players.values().stream().filter(p -> p.lastSeen.isAfter(since)).count();
    }

    Instant lastSeen(long userId) {
        PlayerActivity activity = players.get(userId);
        return activity == null ? null : activity.lastSeen;
    }

    Map<Long, PlayerActivity> players() {
        return players;
    }

    void forgetIdlePlayers() {
        Instant limit = Instant.now().minusSeconds(3600);
        players.values().removeIf(p -> p.lastSeen.isBefore(limit));
    }

    List<RouteStat> routes(int minutes) {
        long now = Instant.now().getEpochSecond();
        List<RouteStat> list = new ArrayList<>();
        routes.forEach((key, series) -> {
            RollingSeries.Totals t = series.window(now, minutes * 60);
            if (t.count == 0) return;
            String[] parts = key.split(" ", 2);
            list.add(new RouteStat(parts[0], parts[1], Domain.of(parts[1]).name(), t.count,
                    round(t.count / (double) minutes), round(t.percentile(.5)), round(t.percentile(.95)),
                    round(t.percentile(.99)), round(100.0 * t.clientErrors / t.count),
                    round(100.0 * t.serverErrors / t.count), round(t.sql / (double) t.count), round(t.sqlMs / t.count),
                    t.bytesOut));
        });
        list.sort(Comparator.comparingLong(RouteStat::count).reversed());
        return list;
    }

    Timeline timeline() {
        long now = Instant.now().getEpochSecond();
        long last = now / 60 - 1; // the minute that is still filling would look like a drop
        List<Long> minutes = java.util.stream.LongStream.rangeClosed(last - 58, last).boxed().toList();
        List<ChannelLine> lines = new ArrayList<>();
        for (Domain d : Domain.values()) {
            if (d == Domain.OTHER) continue;
            List<RollingSeries.Totals> slots = minutes.stream().map(m -> domains.get(d).window(m * 60 + 59, 60)).toList();
            lines.add(new ChannelLine(d.name(), d.label, slots.stream().map(t -> t.count).toList(),
                    slots.stream().map(t -> round(t.percentile(.95))).toList(),
                    slots.stream().map(t -> t.clientErrors).toList(), slots.stream().map(t -> t.serverErrors).toList()));
        }
        return new Timeline(minutes.stream().map(m -> Instant.ofEpochSecond(m * 60)).toList(), lines, LatencyHistogram.EDGES,
                minutes.stream().map(m -> total.window(m * 60 + 59, 60).bins).toList());
    }

    /** @param kind slow (slow, failed or chatty with the database), errors (4xx and 5xx) or latest */
    List<Trace> traces(String kind, int limit) {
        List<Trace> rows;
        synchronized (latest) {
            rows = new ArrayList<>(kind.equals("slow") ? notable : latest);
        }
        java.util.Collections.reverse(rows);
        var stream = rows.stream();
        if (kind.equals("errors")) stream = stream.filter(t -> t.status() >= 400);
        return stream.limit(limit).toList();
    }

    static double round(double value) {
        return Math.round(value * 100) / 100.0;
    }
}
