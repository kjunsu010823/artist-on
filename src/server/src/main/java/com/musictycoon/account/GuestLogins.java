package com.musictycoon.account;

import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ArrayBlockingQueue;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.CompletionStage;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.RejectedExecutionException;
import java.util.concurrent.ThreadPoolExecutor;
import java.util.concurrent.TimeUnit;
import java.util.function.Consumer;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.ops.RequestTrace;
import com.musictycoon.wallet.IdleSettlement;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import jakarta.annotation.PreDestroy;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;

/** Let the servlet return while a bounded number of writers commit returning guest visits. */
@Component
final class GuestLogins {
    static final int MAX_GROUP = 32;
    private static final int WRITERS = 4;
    private static final int MAX_QUEUED_GROUPS = 128;
    private final ThreadPoolExecutor writers = new ThreadPoolExecutor(WRITERS, WRITERS, 0L,
            TimeUnit.MILLISECONDS, new ArrayBlockingQueue<>(MAX_QUEUED_GROUPS),
            Thread.ofPlatform().name("guest-login-", 0).factory());
    private final AccountService accounts;
    private final boolean enabled;
    private Timer waitTime;
    private Group collecting;
    private boolean closed;

    private record Visit(String hash, Consumer<Runnable> context, CompletableFuture<AccountService.Session> reply) {}

    private static final class Group {
        final long created = System.nanoTime();
        final Map<String, Visit> visits = new LinkedHashMap<>();
        final CountDownLatch full = new CountDownLatch(1);
    }

    GuestLogins(AccountService accounts, @Value("${game.login.group-enabled:true}") boolean enabled) {
        this.accounts = accounts;
        this.enabled = enabled;
    }

    @Autowired
    void observe(MeterRegistry registry) {
        registry.gauge("game.login.groups.pending", writers, pool -> pool.getQueue().size());
        registry.gauge("game.login.writers.active", writers, ThreadPoolExecutor::getActiveCount);
        waitTime = registry.timer("game.login.group.wait");
    }

    CompletionStage<AccountService.Session> login(String key) {
        if (!enabled) return CompletableFuture.completedFuture(accounts.loginGuest(key));
        var visit = new Visit(AccountService.hash(key), RequestTrace.capture(), new CompletableFuture<>());
        synchronized (this) {
            if (closed) throw busy();
            if (collecting == null || collecting.visits.containsKey(visit.hash())) {
                // A repeated key gets a distinct locked read of previousLoginAt.
                var group = new Group();
                group.visits.put(visit.hash(), visit);
                try {
                    writers.execute(() -> process(group));
                } catch (RejectedExecutionException full) {
                    throw busy();
                }
                if (collecting != null) collecting.full.countDown();
                collecting = group;
            } else {
                collecting.visits.put(visit.hash(), visit);
                if (collecting.visits.size() == MAX_GROUP) {
                    collecting.full.countDown();
                    collecting = null;
                }
            }
        }
        return visit.reply();
    }

    private void process(Group group) {
        long waited = System.nanoTime() - group.created;
        if (waitTime != null) waitTime.record(waited, TimeUnit.NANOSECONDS);
        try {
            // Under load the queue wait already gives other requests time to join this group.
            long remaining = TimeUnit.MILLISECONDS.toNanos(1) - (System.nanoTime() - group.created);
            if (remaining > 0) group.full.await(remaining, TimeUnit.NANOSECONDS);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
        synchronized (this) {
            if (collecting == group) collecting = null;
        }
        var visits = List.copyOf(group.visits.values());
        try {
            // Do not begin stale queued writes during a prolonged database outage.
            if (waited >= TimeUnit.SECONDS.toNanos(5)) throw busy();
            visits.getFirst().context().accept(() -> {
                if (visits.size() == 1) return;
                Map<String, AccountService.Session> sessions;
                try {
                    sessions = accounts.loginActiveGuests(List.copyOf(group.visits.keySet()));
                } catch (IdleSettlement.InvalidContract rolledBack) {
                    // A broken ledger in one account must not lock out unrelated visitors.
                    return;
                }
                // The Spring proxy has committed. Release successful visits before any blocked fallback.
                for (Visit visit : visits) {
                    var session = sessions.get(visit.hash());
                    if (session != null) visit.reply().complete(session);
                }
            });
            for (Visit visit : visits) {
                if (visit.reply().isDone()) continue;
                try {
                    visit.context().accept(() -> visit.reply().complete(accounts.loginGuestHash(visit.hash())));
                } catch (RuntimeException failure) {
                    visit.reply().completeExceptionally(failure);
                }
            }
        } catch (RuntimeException | Error failure) {
            // Never replay an uncertain commit or return one player's token to another player.
            for (Visit visit : visits) visit.reply().completeExceptionally(failure);
            if (failure instanceof Error fatal) throw fatal;
        }
    }

    private static ApiException busy() {
        return new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "LOGIN_BUSY",
                "로그인 요청이 많습니다. 잠시 후 다시 시도해 주세요.");
    }

    @PreDestroy
    void close() {
        synchronized (this) {
            closed = true;
            if (collecting != null) collecting.full.countDown();
            writers.shutdown();
        }
        try {
            writers.awaitTermination(30, TimeUnit.SECONDS);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }
}
