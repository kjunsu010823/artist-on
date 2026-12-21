package com.musictycoon.common.config;

import static org.assertj.core.api.Assertions.assertThat;
import static org.mockito.Mockito.mock;
import static org.mockito.Mockito.times;
import static org.mockito.Mockito.verify;
import static org.mockito.Mockito.verifyNoInteractions;
import static org.mockito.Mockito.when;

import java.util.Map;
import java.util.Optional;

import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.support.StaticListableBeanFactory;
import org.springframework.jdbc.core.simple.JdbcClient;

class RedisOnlySnapshotsTest {
    @Test
    void everyLookupOfTheSameRevisionReadsRedisWithoutUsingLocalCache() {
        var jdbc = mock(JdbcClient.class);
        var redis = mock(RedisRuleStore.class);
        var beans = new StaticListableBeanFactory();
        beans.addBean("redis", redis);
        var rules = Map.of("agency.level.exp", "0,100,300");
        when(redis.read("v1")).thenReturn(Optional.of(rules));

        var metrics = new SimpleMeterRegistry();
        try (var snapshots = new RuleSnapshots(jdbc, "redis-only", beans.getBeanProvider(RedisRuleStore.class), metrics)) {
            assertThat(snapshots.enabled()).isTrue();
            assertThat(snapshots.peek("v1")).isEqualTo(rules);
            assertThat(snapshots.peek("v1")).isEqualTo(rules);
            verify(redis, times(2)).read("v1");
            verifyNoInteractions(jdbc);
            assertThat(metrics.get("game.rules.local.hit").counter().count()).isZero();
            assertThat(metrics.get("game.rules.local.miss").counter().count()).isZero();
        } finally {
            metrics.close();
        }
    }
}
