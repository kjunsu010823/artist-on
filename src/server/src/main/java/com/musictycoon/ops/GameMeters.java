package com.musictycoon.ops;

import java.util.function.ToDoubleFunction;

import io.micrometer.core.instrument.Gauge;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.binder.MeterBinder;
import org.springframework.stereotype.Component;

/** The game's own numbers for Prometheus, beside the HTTP, JVM and pool metrics that Spring Boot already exports. */
@Component
class GameMeters implements MeterBinder {
    private final Pulse pulse;
    private final Telemetry telemetry;

    GameMeters(Pulse pulse, Telemetry telemetry) {
        this.pulse = pulse;
        this.telemetry = telemetry;
    }

    @Override
    public void bindTo(MeterRegistry registry) {
        Gauge.builder("musictycoon.players.online", telemetry, t -> t.online(300)).description("Players seen in the last 5 minutes")
                .register(registry);
        game(registry, "productions.running", "Recordings in progress", Pulse.Game::productions);
        game(registry, "trainings.running", "Trainings in progress", Pulse.Game::trainings);
        game(registry, "gigs.running", "Gigs in progress", Pulse.Game::gigs);
        game(registry, "jobs.overdue.seconds", "Wait of the oldest finished job", Pulse.Game::overdueSeconds);
        game(registry, "releases.today", "Songs released today", Pulse.Game::releasesToday);
        game(registry, "currency.supply", "Currency held by all agencies", Pulse.Game::supply);
        game(registry, "currency.issued.today", "Currency issued today", Pulse.Game::issuedToday);
        game(registry, "currency.spent.today", "Currency spent today", Pulse.Game::spentToday);
    }

    private void game(MeterRegistry registry, String name, String description, ToDoubleFunction<Pulse.Game> value) {
        Gauge.builder("musictycoon." + name, pulse, p -> value.applyAsDouble(p.game())).description(description).register(registry);
    }
}
