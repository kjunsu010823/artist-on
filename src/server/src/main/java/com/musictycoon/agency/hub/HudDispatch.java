package com.musictycoon.agency.hub;

import java.sql.SQLException;
import java.util.concurrent.TimeUnit;

import com.musictycoon.common.LoginBacklog;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.ops.RequestTrace;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import jakarta.annotation.PreDestroy;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.scheduling.concurrent.ThreadPoolTaskExecutor;
import org.springframework.stereotype.Component;
import org.springframework.web.context.request.async.WebAsyncTask;

/** Keep login rendering on Tomcat responsive while a reconnect wave is also fetching its HUD. */
@Component
final class HudDispatch {
    private static final int QUEUE_LIMIT = 3072;
    private final HubHudService service;
    private final LoginBacklog logins;
    private final int threshold;
    private final ThreadPoolTaskExecutor reads = new ThreadPoolTaskExecutor();
    private final Counter offloaded;

    HudDispatch(HubHudService service, LoginBacklog logins, MeterRegistry registry,
                @Value("${game.hud.login-threshold:24}") int threshold,
                @Value("${spring.datasource.hikari.maximum-pool-size:10}") int connections,
                @Value("${game.hud.workers:0}") int configuredWorkers) {
        this.service = service;
        this.logins = logins;
        this.threshold = threshold;
        if (configuredWorkers < 0) throw new IllegalArgumentException("game.hud.workers must be >= 0");
        // Zero preserves the original pool-aware default. An explicit count can be tuned independently.
        int workers = configuredWorkers == 0 ? Math.max(1, Math.min(10, connections)) : configuredWorkers;
        reads.setCorePoolSize(workers);
        reads.setMaxPoolSize(workers);
        reads.setQueueCapacity(QUEUE_LIMIT);
        reads.setRejectedExecutionHandler((task, executor) -> {
            // A concurrent submission can fill the last slot after our capacity check.
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "HUD_BUSY", "잠시 후 다시 시도해 주세요.");
        });
        reads.setThreadNamePrefix("hud-read-");
        reads.setWaitForTasksToCompleteOnShutdown(true);
        reads.setAwaitTerminationSeconds(30);
        Timer wait = registry.timer("game.hud.worker.wait");
        reads.setTaskDecorator(task -> {
            var context = RequestTrace.capture();
            long start = System.nanoTime();
            return () -> {
                wait.record(System.nanoTime() - start, TimeUnit.NANOSECONDS);
                context.accept(task);
            };
        });
        reads.initialize();
        registry.gauge("game.hud.workers.limit", reads, ThreadPoolTaskExecutor::getMaxPoolSize);
        registry.gauge("game.hud.workers.active", reads, ThreadPoolTaskExecutor::getActiveCount);
        registry.gauge("game.hud.reads.pending", reads, ThreadPoolTaskExecutor::getQueueSize);
        offloaded = registry.counter("game.hud.offloaded");
    }

    Object read() throws SQLException {
        // Normal polling needs no extra dispatch. At capacity use the same direct path as backpressure.
        // Drain the reconnect wave in order. Direct readers must not bypass a long worker queue.
        int queued = reads.getQueueSize();
        if (threshold <= 0 || (logins.pending() < threshold && queued < threshold) || queued >= QUEUE_LIMIT)
            return response();
        offloaded.increment();
        // MVC binds the original security and request contexts around this callable.
        return new WebAsyncTask<>(null, reads, this::response);
    }

    private ResponseEntity<HubHudService.Hud> response() throws SQLException {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(service.read());
    }

    @PreDestroy
    void close() {
        reads.shutdown();
    }
}
