package com.musictycoon.common.config;

import java.time.Duration;
import java.util.Map;
import java.util.Optional;
import java.util.concurrent.ThreadLocalRandom;

import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.autoconfigure.condition.ConditionalOnExpression;
import org.springframework.stereotype.Component;
import redis.clients.jedis.ConnectionPoolConfig;
import redis.clients.jedis.DefaultJedisClientConfig;
import redis.clients.jedis.RedisClient;
import redis.clients.jedis.exceptions.JedisException;
import redis.clients.jedis.params.SetParams;
import tools.jackson.core.JacksonException;
import tools.jackson.databind.json.JsonMapper;

/** Optional shared copies of committed snapshots. MySQL alone selects the active revision. */
@Component
@ConditionalOnExpression("environment.getProperty('game.rules.mode') == 'redis' or "
        + "environment.getProperty('game.rules.mode') == 'redis-only'")
final class RedisRuleStore implements AutoCloseable {
    private static final String PREFIX = "ao:v1:rules:";
    private static final long DAY = Duration.ofDays(1).toSeconds();

    private record Snapshot(String revision, int size, Map<String, String> values) {
        boolean validFor(String expected) {
            return expected.equals(revision) && values != null && !values.isEmpty() && size == values.size()
                    && values.entrySet().stream().noneMatch(e -> e.getKey().isBlank() || e.getValue() == null);
        }
    }

    private final RedisClient redis;
    private final JsonMapper json;
    private final Counter hit, miss, write, error;

    RedisRuleStore(@Value("${game.rules.redis.host}") String host,
                   @Value("${game.rules.redis.port:6379}") int port,
                   @Value("${game.rules.redis.password}") String password,
                   @Value("${game.rules.mode}") String mode,
                   JsonMapper json, MeterRegistry metrics) {
        if (host.isBlank() || password.isBlank()) throw new IllegalArgumentException("Redis host and password required");
        var config = DefaultJedisClientConfig.builder().password(password)
                .connectionTimeoutMillis(200).socketTimeoutMillis(200).build();
        var pool = new ConnectionPoolConfig();
        // Direct reads can run on all ten JDBC connections, plus the background loader.
        boolean direct = "redis-only".equals(mode);
        pool.setMaxTotal(direct ? 11 : 2);
        pool.setMaxIdle(direct ? 11 : 1);
        pool.setBlockWhenExhausted(false);
        redis = RedisClient.builder().hostAndPort(host, port).clientConfig(config).poolConfig(pool).build();
        this.json = json;
        hit = metrics.counter("game.rules.redis.hit");
        miss = metrics.counter("game.rules.redis.miss");
        write = metrics.counter("game.rules.redis.write");
        error = metrics.counter("game.rules.redis.error");
    }

    Optional<Map<String, String>> read(String revision) {
        try {
            String raw = redis.get(PREFIX + revision);
            if (raw == null) {
                miss.increment();
                return Optional.empty();
            }
            Snapshot snapshot = json.readValue(raw, Snapshot.class);
            if (snapshot == null || !snapshot.validFor(revision)) {
                error.increment();
                return Optional.empty();
            }
            hit.increment();
            return Optional.of(Map.copyOf(snapshot.values()));
        } catch (JedisException | JacksonException unavailable) {
            error.increment();
            return Optional.empty();
        }
    }

    void write(String revision, Map<String, String> values) {
        if (values.isEmpty()) return;
        try {
            long ttl = DAY + ThreadLocalRandom.current().nextLong(DAY / 10 + 1);
            String value = json.writeValueAsString(new Snapshot(revision, values.size(), values));
            redis.set(PREFIX + revision, value, SetParams.setParams().ex(ttl));
            write.increment();
        } catch (JedisException | JacksonException unavailable) {
            // The caller already has the verified DB copy. A failed cache fill must not undo that work.
            error.increment();
        }
    }

    @Override
    public void close() {
        redis.close();
    }
}
