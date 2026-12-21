package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicInteger;

import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.support.DefaultListableBeanFactory;

/** QA-D-002: an api process (jobs off) still runs the tasks on its own memory, and only those. */
class OpsTasksTest {
    @Test
    void anApiProcessRunsOnlyTheEveryProcessTasks() throws Exception {
        CountDownLatch local = new CountDownLatch(1);
        AtomicInteger shared = new AtomicInteger();
        OpsTasks.Source source = () -> List.of(
                OpsTasks.Task.everyProcess("own memory", Duration.ofMillis(50), local::countDown),
                new OpsTasks.Task("shared state", Duration.ofMillis(50), shared::incrementAndGet));
        DefaultListableBeanFactory beans = new DefaultListableBeanFactory();
        beans.registerSingleton("source", source);

        OpsTasks api = new OpsTasks(false, beans.getBeanProvider(OpsTasks.Source.class));
        api.start();
        try {
            assertThat(api.isRunning()).isTrue();
            assertThat(local.await(5, TimeUnit.SECONDS)).isTrue();
            Thread.sleep(300);
            assertThat(shared.get()).isZero();
        } finally {
            api.stop();
        }
    }

    @Test
    void aProcessWithNothingToRunStartsNoThreads() {
        OpsTasks.Source source = () -> List.of(new OpsTasks.Task("shared state", Duration.ofSeconds(1), () -> {}));
        DefaultListableBeanFactory beans = new DefaultListableBeanFactory();
        beans.registerSingleton("source", source);
        OpsTasks api = new OpsTasks(false, beans.getBeanProvider(OpsTasks.Source.class));
        api.start();
        assertThat(api.isRunning()).isFalse();
    }
}
