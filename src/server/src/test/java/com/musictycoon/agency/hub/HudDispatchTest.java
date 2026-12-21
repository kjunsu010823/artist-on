package com.musictycoon.agency.hub;

import java.util.Map;

import com.musictycoon.common.LoginBacklog;
import com.zaxxer.hikari.HikariConfig;
import io.micrometer.core.instrument.simple.SimpleMeterRegistry;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.CsvSource;
import org.springframework.boot.context.properties.bind.Binder;
import org.springframework.boot.test.context.runner.ApplicationContextRunner;
import org.springframework.core.env.SystemEnvironmentPropertySource;

import static org.assertj.core.api.Assertions.assertThat;

class HudDispatchTest {
    private final ApplicationContextRunner runner = new ApplicationContextRunner()
            .withBean(SimpleMeterRegistry.class, SimpleMeterRegistry::new)
            .withBean(LoginBacklog.class)
            .withBean(HubHudService.class, () -> () -> { throw new AssertionError("Unexpected read"); })
            .withBean(HudDispatch.class);

    @ParameterizedTest
    @CsvSource({"4,4", "10,10", "25,10"})
    void defaultWorkerLimitFollowsSmallPoolsAndCapsAtTen(int pool, int expected) {
        runner.withPropertyValues("spring.datasource.hikari.maximum-pool-size=" + pool)
                .run(context -> assertThat(context.getBean(SimpleMeterRegistry.class)
                        .get("game.hud.workers.limit").gauge().value()).isEqualTo(expected));
    }

    @ParameterizedTest
    @CsvSource({"25,10", "10,24", "15,15"})
    void composeEnvironmentCanSetEachLimitIndependently(int pool, int workers) {
        runner.withInitializer(context -> context.getEnvironment().getPropertySources().addFirst(
                new SystemEnvironmentPropertySource("systemEnvironment", Map.of(
                        "SPRING_DATASOURCE_HIKARI_MAXIMUM_POOL_SIZE", Integer.toString(pool),
                        "GAME_HUD_WORKERS", Integer.toString(workers)))))
                .run(context -> {
                    var hikari = Binder.get(context.getEnvironment())
                            .bind("spring.datasource.hikari", HikariConfig.class).get();
                    assertThat(hikari.getMaximumPoolSize()).isEqualTo(pool);
                    var meters = context.getBean(SimpleMeterRegistry.class);
                    assertThat(meters.get("game.hud.workers.limit").gauge().value()).isEqualTo(workers);
                    assertThat(meters.get("game.hud.workers.active").gauge().value()).isZero();
                });
    }

    @Test
    void negativeWorkerLimitFailsAtStartup() {
        runner.withPropertyValues("game.hud.workers=-1")
                .run(context -> assertThat(context.getStartupFailure())
                        .hasRootCauseMessage("game.hud.workers must be >= 0"));
    }
}
