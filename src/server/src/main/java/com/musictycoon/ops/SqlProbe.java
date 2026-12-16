package com.musictycoon.ops;

import java.util.Comparator;
import java.util.List;
import java.util.concurrent.ConcurrentHashMap;
import java.util.regex.Pattern;
import javax.sql.DataSource;

import net.ttddyy.dsproxy.ExecutionInfo;
import net.ttddyy.dsproxy.QueryInfo;
import net.ttddyy.dsproxy.listener.QueryExecutionListener;
import net.ttddyy.dsproxy.support.ProxyDataSourceBuilder;
import org.springframework.beans.factory.config.BeanPostProcessor;
import org.springframework.stereotype.Component;

/**
 * Times every SQL statement that runs inside a player or operator request. It wraps the DataSource, so no repository
 * has to change. Background jobs are not counted: they have no {@link RequestTrace}.
 */
@Component
class SqlProbe implements BeanPostProcessor, QueryExecutionListener {
    record Statement(String sql, long count, double totalMs, double averageMs, double maxMs, long failures, String lastRoute) {}

    private static final class Stat {
        long count;
        double totalMs;
        double maxMs;
        long failures;
        String lastRoute;
    }

    private static final int MAX_STATEMENTS = 600;
    private static final Pattern SPACE = Pattern.compile("\\s+");
    private static final Pattern PLACEHOLDERS = Pattern.compile("\\?(\\s*,\\s*\\?)+");

    private final ConcurrentHashMap<String, Stat> statements = new ConcurrentHashMap<>();
    /** The same text objects come back again and again, so the cleaned text is remembered per raw text. */
    private final ConcurrentHashMap<String, String> shapes = new ConcurrentHashMap<>();

    @Override
    public Object postProcessAfterInitialization(Object bean, String name) {
        if (!(bean instanceof DataSource source) || bean instanceof net.ttddyy.dsproxy.support.ProxyDataSource) return bean;
        return ProxyDataSourceBuilder.create(source).listener(this).build();
    }

    @Override
    public void beforeQuery(ExecutionInfo info, List<QueryInfo> queries) {
        info.addCustomValue("startedNanos", System.nanoTime());
    }

    @Override
    public void afterQuery(ExecutionInfo info, List<QueryInfo> queries) {
        RequestTrace trace = RequestTrace.current();
        if (trace == null || queries.isEmpty()) return;
        Long started = info.getCustomValue("startedNanos", Long.class);
        double ms = started == null ? info.getElapsedTime() : (System.nanoTime() - started) / 1e6;
        String sql = shape(queries.get(0).getQuery());
        trace.sql(sql, ms, !info.isSuccess());
        if (statements.size() >= MAX_STATEMENTS && !statements.containsKey(sql)) return;
        statements.compute(sql, (k, stat) -> {
            Stat s = stat == null ? new Stat() : stat;
            s.count++;
            s.totalMs += ms;
            s.maxMs = Math.max(s.maxMs, ms);
            if (!info.isSuccess()) s.failures++;
            if (trace.route != null) s.lastRoute = trace.route;
            return s;
        });
    }

    private String shape(String raw) {
        String known = shapes.get(raw);
        if (known != null) return known;
        String clean = PLACEHOLDERS.matcher(SPACE.matcher(raw.strip()).replaceAll(" ")).replaceAll("?, …");
        if (clean.length() > 900) clean = clean.substring(0, 900) + " …";
        if (shapes.size() < 2 * MAX_STATEMENTS) shapes.put(raw, clean);
        return clean;
    }

    List<Statement> top(String order, int limit) {
        Comparator<Statement> by = switch (order) {
            case "count" -> Comparator.comparingLong(Statement::count);
            case "avg" -> Comparator.comparingDouble(Statement::averageMs);
            case "max" -> Comparator.comparingDouble(Statement::maxMs);
            default -> Comparator.comparingDouble(Statement::totalMs);
        };
        return statements.entrySet().stream()
                .map(e -> {
                    Stat s = e.getValue();
                    return new Statement(e.getKey(), s.count, s.totalMs, s.totalMs / Math.max(1, s.count), s.maxMs,
                            s.failures, s.lastRoute);
                })
                .sorted(by.reversed()).limit(limit).toList();
    }

}
