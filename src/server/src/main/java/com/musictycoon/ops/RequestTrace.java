package com.musictycoon.ops;

import java.util.ArrayList;
import java.util.List;

/** What one request did, kept on its thread while it runs. SQL text has placeholders only: never player values. */
final class RequestTrace {
    record Span(double atMs, double ms, String sql, boolean failed) {}

    private static final ThreadLocal<RequestTrace> CURRENT = new ThreadLocal<>();
    private static final int MAX_SPANS = 80;

    final String id;
    final long startedNanos = System.nanoTime();
    final List<Span> spans = new ArrayList<>();
    int sqlCount;
    double sqlMs;
    /** player user id, or null */
    Long userId;
    String route;
    String errorCode;
    /** platform and version of the app, such as "android 1.0" */
    String client = Telemetry.UNKNOWN_CLIENT;
    long bytesIn;
    long bytesOut;

    private RequestTrace(String id) {
        this.id = id;
    }

    static RequestTrace start(String id) {
        RequestTrace trace = new RequestTrace(id);
        CURRENT.set(trace);
        return trace;
    }

    static RequestTrace current() {
        return CURRENT.get();
    }

    static void clear() {
        CURRENT.remove();
    }

    double elapsedMs() {
        return (System.nanoTime() - startedNanos) / 1e6;
    }

    void sql(String sql, double ms, boolean failed) {
        sqlCount++;
        sqlMs += ms;
        if (spans.size() < MAX_SPANS) spans.add(new Span(Math.max(0, elapsedMs() - ms), ms, sql, failed));
    }
}
