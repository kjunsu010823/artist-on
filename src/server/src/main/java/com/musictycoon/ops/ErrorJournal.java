package com.musictycoon.ops;

import java.time.Instant;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.Deque;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.regex.Pattern;

import ch.qos.logback.classic.Level;
import ch.qos.logback.classic.LoggerContext;
import ch.qos.logback.classic.spi.ILoggingEvent;
import ch.qos.logback.classic.spi.IThrowableProxy;
import ch.qos.logback.classic.spi.StackTraceElementProxy;
import ch.qos.logback.core.AppenderBase;
import jakarta.annotation.PostConstruct;
import jakarta.annotation.PreDestroy;
import org.slf4j.LoggerFactory;
import org.springframework.stereotype.Component;

/**
 * WARN and ERROR log lines grouped the way an error tracker does it: the same exception from the same place is one
 * problem with a count. Kept in memory for the running server; the log file stays the full record.
 */
@Component
class ErrorJournal {
    record Occurrence(Instant at, String requestId, String message) {}

    record Problem(String id, String level, String title, String where, long count, Instant firstAt, Instant lastAt,
                   List<Occurrence> recent, String stack, List<Integer> perMinute) {}

    private static final Pattern CHANGING = Pattern.compile("@[0-9a-f]{4,}|\\d+");

    private static final class Group {
        final String id;
        final String level;
        final String title;
        final String where;
        final String stack;
        final Instant firstAt;
        Instant lastAt;
        long count;
        final Deque<Occurrence> recent = new ArrayDeque<>();
        final long[] stamps = new long[60];
        final int[] counts = new int[60];

        Group(String id, String level, String title, String where, String stack, Instant at) {
            this.id = id;
            this.level = level;
            this.title = title;
            this.where = where;
            this.stack = stack;
            this.firstAt = at;
        }
    }

    private static final int MAX_GROUPS = 200;
    private static final int MAX_RECENT = 20;

    private final Map<String, Group> groups = new LinkedHashMap<>();
    private AppenderBase<ILoggingEvent> appender;

    @PostConstruct
    void attach() {
        if (!(LoggerFactory.getILoggerFactory() instanceof LoggerContext context)) return;
        appender = new AppenderBase<>() {
            @Override
            protected void append(ILoggingEvent event) {
                if (event.getLevel().isGreaterOrEqual(Level.WARN)) record(event);
            }
        };
        appender.setContext(context);
        appender.setName("ops-errors");
        appender.start();
        context.getLogger(org.slf4j.Logger.ROOT_LOGGER_NAME).addAppender(appender);
    }

    @PreDestroy
    void detach() {
        if (appender == null) return;
        ((LoggerContext) appender.getContext()).getLogger(org.slf4j.Logger.ROOT_LOGGER_NAME).detachAppender(appender);
        appender.stop();
    }

    private void record(ILoggingEvent event) {
        IThrowableProxy cause = event.getThrowableProxy();
        while (cause != null && cause.getCause() != null && cause.getCause() != cause) cause = cause.getCause();
        String where = event.getLoggerName();
        // Some loggers hand over finished text: "took 120ms" and "took 340ms" are still one cause.
        String title = CHANGING.matcher(String.valueOf(event.getMessage())).replaceAll("#");
        if (cause != null) {
            title = simple(cause.getClassName());
            for (StackTraceElementProxy frame : cause.getStackTraceElementProxyArray()) {
                StackTraceElement e = frame.getStackTraceElement();
                if (!e.getClassName().startsWith("com.musictycoon")) continue;
                where = simple(e.getClassName()) + "." + e.getMethodName() + ":" + e.getLineNumber();
                break;
            }
        }
        String key = event.getLevel() + "|" + title + "|" + where;
        Instant at = Instant.ofEpochMilli(event.getTimeStamp());
        String message = cut(event.getFormattedMessage(), 600);
        String stack = cause == null ? null : stack(event.getThrowableProxy());
        String request = event.getMDCPropertyMap().get(TelemetryFilter.REQUEST_ID);
        synchronized (groups) {
            Group group = groups.computeIfAbsent(key, k -> new Group(Integer.toHexString(k.hashCode()),
                    event.getLevel().toString(), cut(event.getThrowableProxy() == null ? message : key.split("\\|")[1], 200),
                    key.substring(key.lastIndexOf('|') + 1), stack, at));
            group.count++;
            group.lastAt = at;
            long minute = at.getEpochSecond() / 60;
            int i = (int) (minute % 60);
            if (group.stamps[i] != minute) {
                group.stamps[i] = minute;
                group.counts[i] = 0;
            }
            group.counts[i]++;
            if (group.recent.size() >= MAX_RECENT) group.recent.removeFirst();
            group.recent.addLast(new Occurrence(at, request, message));
            if (groups.size() > MAX_GROUPS) groups.remove(groups.keySet().iterator().next());
        }
    }

    List<Problem> problems() {
        long now = Instant.now().getEpochSecond() / 60;
        synchronized (groups) {
            return groups.values().stream().map(g -> {
                List<Integer> series = new ArrayList<>(60);
                for (long m = now - 59; m <= now; m++) {
                    int i = (int) (m % 60);
                    series.add(g.stamps[i] == m ? g.counts[i] : 0);
                }
                List<Occurrence> recent = new ArrayList<>(g.recent);
                java.util.Collections.reverse(recent);
                return new Problem(g.id, g.level, g.title, g.where, g.count, g.firstAt, g.lastAt, recent, g.stack, series);
            }).sorted(Comparator.comparing(Problem::lastAt).reversed()).toList();
        }
    }

    /** ERROR lines logged in one minute (epoch minute), while it is still among the last 60. */
    int errorsAt(long minute) {
        synchronized (groups) {
            int sum = 0;
            for (Group g : groups.values()) {
                if (!g.level.equals("ERROR")) continue;
                for (int i = 0; i < 60; i++) if (g.stamps[i] == minute) sum += g.counts[i];
            }
            return sum;
        }
    }

    /** ERROR lines in the last minutes. */
    int errors(int minutes) {
        long now = Instant.now().getEpochSecond() / 60;
        synchronized (groups) {
            int sum = 0;
            for (Group g : groups.values()) {
                if (!g.level.equals("ERROR")) continue;
                for (int i = 0; i < 60; i++) if (g.stamps[i] > now - minutes && g.stamps[i] <= now) sum += g.counts[i];
            }
            return sum;
        }
    }

    private static String stack(IThrowableProxy error) {
        StringBuilder text = new StringBuilder();
        for (IThrowableProxy e = error; e != null && text.length() < 8000; e = e.getCause()) {
            if (text.length() > 0) text.append("Caused by: ");
            text.append(e.getClassName()).append(": ").append(cut(String.valueOf(e.getMessage()), 500)).append('\n');
            int shown = 0;
            for (StackTraceElementProxy frame : e.getStackTraceElementProxyArray()) {
                boolean ours = frame.getStackTraceElement().getClassName().startsWith("com.musictycoon");
                if (shown++ < 12 || ours) text.append("    ").append(frame.getSTEAsString()).append('\n');
            }
            if (e.getCause() == e) break;
        }
        return text.toString();
    }

    private static String simple(String className) {
        return className.substring(className.lastIndexOf('.') + 1);
    }

    private static String cut(String text, int max) {
        return text == null ? "" : text.length() <= max ? text : text.substring(0, max) + "…";
    }
}
