package com.musictycoon.agency;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.common.LoginBacklog;
import com.musictycoon.support.IntegrationTest;
import io.micrometer.core.instrument.MeterRegistry;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.mock.web.MockHttpServletRequest;
import org.springframework.web.context.request.ServletWebRequest;
import org.springframework.web.context.request.async.DeferredResult;

class AsyncHudTest extends IntegrationTest {
    private static final String HUD = "/api/v1/hub/hud";

    @Autowired LoginBacklog logins;
    @Autowired MeterRegistry meters;
    @Value("${game.hud.login-threshold:24}") int threshold;

    @Test
    void concurrentHudReadsKeepTheirOwnersAndErrorsDuringLoginAndReturnToDirectPolling() throws Exception {
        Player alice = newPlayer(123);
        Player bob = newPlayer(987);
        String unregistered = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        var offloaded = meters.get("game.hud.offloaded").counter();
        var wait = meters.get("game.hud.worker.wait").timer();
        double initialCount = offloaded.count();
        long initialTasks = wait.count();
        assertThat(logins.pending()).isZero();
        assertThat(threshold).isPositive();
        Reply original = get(HUD, alice.token());
        assertThat(original.status()).isEqualTo(200);
        assertThat(offloaded.count()).isEqualTo(initialCount);

        // Hold only the login backlog at the threshold. Every HUD goes through the real HTTP server.
        var request = new ServletWebRequest(new MockHttpServletRequest("POST", "/api/v1/auth/guest/session"));
        var login = new DeferredResult<>();
        for (int i = 0; i < threshold; i++) logins.preProcess(request, login);
        try (var callers = Executors.newVirtualThreadPerTaskExecutor()) {
            var first = callers.submit(() -> get(HUD, alice.token()));
            var second = callers.submit(() -> get(HUD, bob.token()));
            Reply a = first.get(20, TimeUnit.SECONDS);
            Reply b = second.get(20, TimeUnit.SECONDS);
            assertThat(a.status()).as("%s", a.body()).isEqualTo(200);
            assertThat(b.status()).as("%s", b.body()).isEqualTo(200);
            assertThat(a.body()).isEqualTo(original.body());
            assertThat(a.body().get("balance").asLong()).isEqualTo(123);
            assertThat(b.body().get("balance").asLong()).isEqualTo(987);
            assertThat(b.body().get("agencyName")).isNotEqualTo(a.body().get("agencyName"));
            Reply missing = get(HUD, unregistered);
            assertThat(missing.status()).isEqualTo(403);
            assertThat(missing.code()).isEqualTo("NO_AGENCY");
            assertThat(get(HUD, null).status()).isEqualTo(401);
            assertThat(offloaded.count()).isEqualTo(initialCount + 3);
            assertThat(wait.count()).isEqualTo(initialTasks + 3);
        } finally {
            for (int i = 0; i < threshold; i++) logins.afterCompletion(request, login);
        }

        assertThat(logins.pending()).isZero();
        assertThat(get(HUD, alice.token())).isEqualTo(original);
        assertThat(offloaded.count()).isEqualTo(initialCount + 3);
        assertThat(wait.count()).isEqualTo(initialTasks + 3);
    }
}
