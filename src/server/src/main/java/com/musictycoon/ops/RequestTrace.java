package com.musictycoon.ops;

import java.util.ArrayList;
import java.util.List;
import java.util.function.Consumer;

import org.slf4j.MDC;

/** What one request did, kept on its thread while it runs. SQL text has placeholders only: never player values. */
public final class RequestTrace {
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
    private boolean finished;

    private RequestTrace(String id) {
        this.id = id;
    }

    static RequestTrace start(String id) {
        RequestTrace trace = new RequestTrace(id);
        bind(trace);
        return trace;
    }

    static void bind(RequestTrace trace) {
        CURRENT.set(trace);
        MDC.put(TelemetryFilter.REQUEST_ID, trace.id);
    }

    /** Attribute one unit of work to its submitting request. No servlet or authentication context is copied. */
    public static Consumer<Runnable> capture() {
        RequestTrace captured = current();
        return task -> {
            RequestTrace previous = current();
            var oldMdc = MDC.getCopyOfContextMap();
            try {
                MDC.clear();
                if (captured == null) clear();
                else bind(captured);
                task.run();
            } finally {
                if (previous == null) CURRENT.remove();
                else CURRENT.set(previous);
                if (oldMdc == null) MDC.clear();
                else MDC.setContextMap(oldMdc);
            }
        };
    }

    static RequestTrace current() {
        return CURRENT.get();
    }

    static void clear() {
        CURRENT.remove();
        MDC.remove(TelemetryFilter.REQUEST_ID);
    }

    double elapsedMs() {
        return (System.nanoTime() - startedNanos) / 1e6;
    }

    // An async timeout or client disconnect can finish the request while JDBC is still running.
    synchronized boolean finish() {
        if (finished) return false;
        finished = true;
        return true;
    }

    synchronized void sql(String sql, double ms, boolean failed) {
        if (finished) return;
        sqlCount++;
        sqlMs += ms;
        if (spans.size() < MAX_SPANS) spans.add(new Span(Math.max(0, elapsedMs() - ms), ms, sql, failed));
    }
}
