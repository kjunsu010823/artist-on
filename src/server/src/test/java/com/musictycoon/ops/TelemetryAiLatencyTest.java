package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Instant;
import java.util.Arrays;

import org.junit.jupiter.api.Test;

/** QA-D-013: AI questions count in the fleet total but stay out of its latency percentiles (the p95 alert). */
class TelemetryAiLatencyTest {
    private static long timed(RollingSeries.Totals t) {
        return Arrays.stream(t.bins).sum();
    }

    @Test
    void aiQuestionsCountButDoNotSetTheFleetP95() {
        Telemetry telemetry = new Telemetry();
        RequestTrace ai = RequestTrace.start("t-ai");
        ai.route = "/api/v1/ai/chat";
        telemetry.record("POST", "/api/v1/ai/chat", 503, ai);
        RequestTrace hub = RequestTrace.start("t-hub");
        hub.route = "/api/v1/hub/hud";
        telemetry.record("GET", "/api/v1/hub/hud", 200, hub);
        RequestTrace.clear();

        long now = Instant.now().getEpochSecond();
        RollingSeries.Totals total = telemetry.total.window(now, 60);
        assertThat(total.count).isEqualTo(2);
        assertThat(total.serverErrors).isEqualTo(1);
        assertThat(timed(total)).as("only the hub request is timed").isEqualTo(1);
        assertThat(timed(telemetry.domain(Domain.AI).window(now, 60))).as("the AI channel keeps its time").isEqualTo(1);
    }
}
