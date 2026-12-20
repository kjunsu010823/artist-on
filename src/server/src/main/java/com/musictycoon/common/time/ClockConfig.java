package com.musictycoon.common.time;

import java.time.Clock;
import java.time.Instant;
import java.time.ZoneOffset;

import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.autoconfigure.condition.ConditionalOnMissingBean;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

@Configuration(proxyBeanMethods = false)
class ClockConfig {
    /**
     * A clock that never moves, for the AI evaluation server (compose project aieval): the same fixture data gives the
     * same auction round, streak window and remaining times on every run. Never set in production.
     */
    @Bean
    @ConditionalOnProperty("musictycoon.clock.fixed")
    Clock fixedClock(@Value("${musictycoon.clock.fixed}") String instant) {
        return Clock.fixed(Instant.parse(instant), ZoneOffset.UTC);
    }

    /** Tests replace this with a fixed or movable clock. */
    @Bean
    @ConditionalOnMissingBean
    Clock clock() {
        return Clock.systemUTC();
    }
}
