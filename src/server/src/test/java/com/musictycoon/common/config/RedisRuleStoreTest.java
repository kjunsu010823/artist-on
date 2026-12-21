package com.musictycoon.common.config;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.util.Map;
import java.util.UUID;

import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import org.junit.jupiter.api.Test;
import org.testcontainers.containers.GenericContainer;
import org.testcontainers.utility.DockerImageName;
import redis.clients.jedis.RedisClient;
import tools.jackson.databind.json.JsonMapper;

class RedisRuleStoreTest {
    @Test
    void sharesOnlyCompleteMatchingRevisionsAndToleratesAnOutage() {
        String password = UUID.randomUUID().toString();
        String revision = UUID.randomUUID().toString();
        String key = "ao:v1:rules:" + revision;
        var rules = Map.of("agency.level.exp", "0,10,100", "training.exp", "5");
        var json = JsonMapper.builder().build();

        var metrics = new SimpleMeterRegistry();
        try (var server = new GenericContainer<>(DockerImageName.parse("redis:7.4-alpine"))
                .withExposedPorts(6379).withCommand("redis-server", "--requirepass", password)) {
            server.start();
            String host = server.getHost();
            int port = server.getMappedPort(6379);
            try (var writer = new RedisRuleStore(host, port, password, "redis", json, metrics);
                 var reader = new RedisRuleStore(host, port, password, "redis-only", json, metrics);
                 var inspect = RedisClient.create(host, port, "default", password)) {
                assertThat(reader.read(revision)).isEmpty();
                writer.write(revision, rules);
                assertThat(inspect.ttl(key)).isBetween(86390L, 95040L);
                Map<String, String> copy = reader.read(revision).orElseThrow();
                assertThat(copy).isEqualTo(rules);
                assertThatThrownBy(() -> copy.put("training.exp", "1")).isInstanceOf(UnsupportedOperationException.class);
                assertThat(reader.read(UUID.randomUUID().toString())).isEmpty();

                inspect.set(key, inspect.get(key).replace(revision, UUID.randomUUID().toString()));
                assertThat(reader.read(revision)).isEmpty();
                inspect.set(key, json.writeValueAsString(Map.of("revision", revision, "size", 54, "values", rules)));
                assertThat(reader.read(revision)).isEmpty();
                inspect.set(key, "truncated");
                assertThat(reader.read(revision)).isEmpty();

                server.stop();
                assertThat(reader.read(revision)).isEmpty();
                writer.write(revision, rules);
                assertThat(metrics.get("game.rules.redis.hit").counter().count()).isEqualTo(1);
                assertThat(metrics.get("game.rules.redis.miss").counter().count()).isEqualTo(2);
                assertThat(metrics.get("game.rules.redis.write").counter().count()).isEqualTo(1);
                assertThat(metrics.get("game.rules.redis.error").counter().count()).isEqualTo(5);
            }
        } finally {
            metrics.close();
        }
    }
}
