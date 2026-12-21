package com.musictycoon.account;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.time.Instant;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.CompletableFuture;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;
import java.util.function.Function;

import com.musictycoon.common.error.ApiException;
import org.junit.jupiter.api.AfterEach;
import org.junit.jupiter.api.Test;
import org.springframework.http.HttpStatus;

class GuestLoginsTest {
    private final RecordingAccounts accounts = new RecordingAccounts();
    private GuestLogins logins;

    @AfterEach
    void stop() {
        accounts.release.countDown();
        if (logins != null) logins.close();
    }

    @Test
    void routesEachSessionToItsOwnerAndRecordsEachDuplicateVisitSeparately() throws Exception {
        logins = new GuestLogins(accounts, true);
        var keys = List.of("alice", "bob", "alice", "skipped", "bob", "carol", "alice", "dave");
        var visits = concurrently(keys, key -> logins.login(key).toCompletableFuture().orTimeout(5, TimeUnit.SECONDS).join());

        for (int i = 0; i < keys.size(); i++) {
            assertThat(visits.get(i).accessToken()).startsWith(AccountService.hash(keys.get(i)) + "/");
        }
        assertThat(visits).extracting(AccountService.Session::accessToken).doesNotHaveDuplicates();
        assertThat(accounts.visits.get(AccountService.hash("alice")).get()).isEqualTo(3);
        assertThat(accounts.visits.get(AccountService.hash("bob")).get()).isEqualTo(2);
        assertThat(accounts.visits.get(AccountService.hash("skipped")).get()).isOne();
    }

    @Test
    void aFailedCommitIsPropagatedToEveryCallerWithoutReplayingAnyVisit() throws Exception {
        accounts.fail = true;
        logins = new GuestLogins(accounts, true);
        var keys = List.of("alice", "bob", "carol", "dave", "eve", "fred");
        var failures = concurrently(keys, key -> {
            try {
                logins.login(key).toCompletableFuture().orTimeout(5, TimeUnit.SECONDS).join();
                throw new AssertionError("A failed commit returned a session");
            } catch (RuntimeException error) {
                return error.getCause() == null ? error : error.getCause();
            }
        });
        assertThat(failures).allMatch(error -> error == accounts.failure);
        assertThat(accounts.visits).hasSize(keys.size());
        assertThat(accounts.visits.values()).allMatch(count -> count.get() == 1);
    }

    @Test
    void disabledGroupingUsesTheOriginalGuestLogin() throws Exception {
        logins = new GuestLogins(accounts, false);
        var visit = logins.login("alice").toCompletableFuture().get(5, TimeUnit.SECONDS);
        assertThat(visit.accessToken()).isEqualTo(AccountService.hash("alice") + "/1");
        assertThat(accounts.direct.get()).isOne();
    }

    @Test
    void aFailedIndividualFallbackDoesNotFailAnotherMemberOfTheCommittedGroup() throws Exception {
        logins = new GuestLogins(accounts, true);
        accounts.rejectSkipped = true;
        holdAllWriters();
        // A single unstarted group will contain both keys even when this test thread is preempted.
        var missing = logins.login("skipped").toCompletableFuture();
        var valid = logins.login("alice").toCompletableFuture();
        accounts.release.countDown();
        assertThat(valid.get(5, TimeUnit.SECONDS).accessToken()).isEqualTo(AccountService.hash("alice") + "/1");
        assertThatThrownBy(() -> missing.get(5, TimeUnit.SECONDS)).hasCause(accounts.failure);
        assertThat(accounts.groups.get()).isOne();
        assertThat(accounts.visits).doesNotContainKey(AccountService.hash("skipped"));
    }

    @Test
    void aFullQueueRejectsBeforeWritingAndReleasesAllAcceptedVisits() throws Exception {
        logins = new GuestLogins(accounts, true);
        var pending = holdAllWriters();
        for (int i = 0; i < 128; i++) pending.add(logins.login("held").toCompletableFuture());
        assertThat(pending).noneMatch(CompletableFuture::isDone);
        assertThatThrownBy(() -> logins.login("held"))
                .isInstanceOfSatisfying(ApiException.class,
                        e -> assertThat(e.status()).isEqualTo(HttpStatus.SERVICE_UNAVAILABLE));
        accounts.release.countDown();
        CompletableFuture.allOf(pending.toArray(CompletableFuture[]::new)).get(5, TimeUnit.SECONDS);
        assertThat(pending).extracting(f -> f.join().accessToken()).doesNotHaveDuplicates();
        assertThat(accounts.visits.get(AccountService.hash("held")).get()).isEqualTo(pending.size());
    }

    private List<CompletableFuture<AccountService.Session>> holdAllWriters() throws InterruptedException {
        var pending = new ArrayList<CompletableFuture<AccountService.Session>>();
        // Repeating a single key forces a separate transaction for every visit.
        for (int i = 0; i < 4; i++) pending.add(logins.login("held").toCompletableFuture());
        assertThat(accounts.entered.await(5, TimeUnit.SECONDS)).isTrue();
        return pending;
    }

    // All assertions hold for every partition, including an entirely ungrouped scheduler run.
    private static <T> List<T> concurrently(List<String> keys, Function<String, T> login)
            throws Exception {
        var start = new CyclicBarrier(keys.size());
        List<Callable<T>> calls = new ArrayList<>();
        for (String key : keys) calls.add(() -> {
            start.await();
            return login.apply(key);
        });
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var results = new ArrayList<T>();
            for (var future : pool.invokeAll(calls, 5, TimeUnit.SECONDS)) results.add(future.get());
            return results;
        }
    }

    private static final class RecordingAccounts extends AccountService {
        private final Map<String, AtomicInteger> visits = new ConcurrentHashMap<>();
        private final AtomicInteger direct = new AtomicInteger();
        private final AtomicInteger groups = new AtomicInteger();
        private final CountDownLatch entered = new CountDownLatch(4);
        private final CountDownLatch release = new CountDownLatch(1);
        private final RuntimeException failure = new IllegalStateException("Commit outcome unknown");
        private boolean fail;
        private boolean rejectSkipped;

        RecordingAccounts() {
            super(null, null, null, null);
        }

        @Override
        public Session loginGuest(String key) {
            direct.incrementAndGet();
            return loginGuestHash(hash(key));
        }

        @Override
        public Session loginGuestHash(String keyHash) {
            if (rejectSkipped && keyHash.equals(hash("skipped"))) throw failure;
            if (keyHash.equals(hash("held"))) {
                entered.countDown();
                try {
                    if (!release.await(10, TimeUnit.SECONDS)) throw new AssertionError("Worker never released");
                } catch (InterruptedException e) {
                    Thread.currentThread().interrupt();
                    throw new AssertionError(e);
                }
            }
            var session = visit(keyHash);
            if (fail) throw failure;
            return session;
        }

        @Override
        public Map<String, Session> loginActiveGuests(List<String> hashes) {
            groups.incrementAndGet();
            assertThat(hashes).hasSizeBetween(2, GuestLogins.MAX_GROUP).doesNotHaveDuplicates();
            var sessions = new HashMap<String, Session>();
            for (String keyHash : hashes) {
                if (!keyHash.equals(hash("skipped"))) sessions.put(keyHash, visit(keyHash));
            }
            if (fail) throw failure;
            return sessions;
        }

        private Session visit(String hash) {
            int visit = visits.computeIfAbsent(hash, ignored -> new AtomicInteger()).incrementAndGet();
            return new Session(1, hash + "/" + visit, Instant.EPOCH, null, null, true);
        }
    }
}
