package com.musictycoon.common.config;

import java.time.Duration;
import java.util.HashMap;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.atomic.AtomicBoolean;

import com.github.benmanes.caffeine.cache.Caffeine;
import com.github.benmanes.caffeine.cache.LoadingCache;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.context.event.ApplicationReadyEvent;
import org.springframework.context.event.EventListener;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * Only the revision read from MySQL can select a snapshot. Expiry is for memory management.
 * A separate connection loads committed data for cache fills. Only the explicit redis-only
 * comparison mode performs a synchronous GET while the HUD holds its transaction.
 */
@Component
final class RuleSnapshots implements AutoCloseable {
    private final JdbcClient jdbc;
    private final boolean enabled;
    private final boolean direct;
    private final AtomicBoolean refilling = new AtomicBoolean();
    private final RedisRuleStore redis;
    private final Counter hit, miss, loads;
    private final ExecutorService loader = Executors.newSingleThreadExecutor(
            Thread.ofPlatform().daemon().name("game-rules-loader").factory());
    private final LoadingCache<String, Map<String, String>> snapshots;

    RuleSnapshots(JdbcClient jdbc, @Value("${game.rules.mode:off}") String mode,
                  ObjectProvider<RedisRuleStore> store, MeterRegistry registry) {
        this.jdbc = jdbc;
        if (!Set.of("off", "local", "redis", "redis-only").contains(mode))
            throw new IllegalArgumentException("game.rules.mode must be off, local, redis or redis-only");
        enabled = !"off".equals(mode);
        direct = "redis-only".equals(mode);
        redis = direct || "redis".equals(mode) ? store.getObject() : null;
        hit = registry.counter("game.rules.local.hit");
        miss = registry.counter("game.rules.local.miss");
        loads = registry.counter("game.rules.db.load");
        snapshots = !enabled || direct ? null : Caffeine.newBuilder().maximumSize(3).executor(loader)
                .refreshAfterWrite(Duration.ofSeconds(30)).build(this::load);
    }

    boolean enabled() {
        return enabled;
    }

    @EventListener(ApplicationReadyEvent.class)
    void warm() {
        if (!enabled) return;
        int installed = jdbc.sql("""
                SELECT COUNT(*) FROM information_schema.triggers
                WHERE trigger_schema = DATABASE() AND event_object_table = 'game_config'
                  AND trigger_name IN ('game_config_revision_insert', 'game_config_revision_update',
                                       'game_config_revision_delete')
                """).query(Integer.class).single();
        if (installed != 3)
            throw new IllegalStateException("Install db/optional/game-config-cache.sql before enabling the rule cache");
        String revision = jdbc.sql("SELECT revision FROM game_config_revision WHERE singleton = 1")
                .query(String.class).single();
        if (direct) load(revision);
        else snapshots.get(revision);
    }

    Map<String, String> peek(String revision) {
        if (!enabled) return null;
        if (direct) {
            var copy = redis.read(revision);
            if (copy.isPresent()) return copy.get();
            // GameConfig falls back to the current transaction. Only one background fill
            // may be in flight, with no queued tasks or retained snapshots during an outage.
            if (refilling.compareAndSet(false, true)) {
                loader.execute(() -> {
                    try {
                        load(revision);
                    } finally {
                        refilling.set(false);
                    }
                });
            }
            return null;
        }
        Map<String, String> rules = snapshots.getIfPresent(revision);
        if (rules == null) {
            miss.increment();
            // Caffeine coalesces concurrent refreshes of the same revision.
            snapshots.refresh(revision);
        } else {
            hit.increment();
        }
        return rules;
    }

    private Map<String, String> load(String revision) {
        if (redis != null) {
            var copy = redis.read(revision);
            if (copy.isPresent()) return copy.get();
        }
        // One consistent statement. If a different revision has committed, don't populate this key.
        loads.increment();
        Map<String, String> values = new HashMap<>();
        jdbc.sql("""
                SELECT c.`key`, c.`value` FROM game_config c CROSS JOIN game_config_revision r
                WHERE r.singleton = 1 AND r.revision = ?
                """).param(revision).query(rs -> {
                    values.put(rs.getString(1), rs.getString(2));
                });
        if (values.isEmpty()) return null;
        Map<String, String> snapshot = Map.copyOf(values);
        if (redis != null) redis.write(revision, snapshot);
        return snapshot;
    }

    @Override
    public void close() {
        loader.shutdownNow();
    }
}
