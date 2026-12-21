package com.musictycoon.ops;

import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.ObjectProvider;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.SmartLifecycle;
import org.springframework.scheduling.concurrent.ThreadPoolTaskScheduler;
import org.springframework.stereotype.Component;

/**
 * Runs the console's own background work on its own threads, one per task. The game's completion jobs share Spring's single
 * scheduler thread, so a slow console query must never run there.
 * <p>
 * Most tasks change shared state, so like the game's jobs they run only where jobs are on (the worker, ADR-001). Tasks that
 * read or serve this process's own memory (its request measurements, its console viewers, its copy of the maintenance
 * setting) run in every process: the worker never sees a player request (QA-D-002).
 */
@Component
class OpsTasks implements SmartLifecycle {
    /**
     * @param every        time between the end of one run and the start of the next
     * @param everyProcess run in every process (api colors too), not only where jobs are on
     */
    record Task(String name, Duration every, Runnable work, boolean everyProcess) {
        Task(String name, Duration every, Runnable work) {
            this(name, every, work, false);
        }

        /** For work on this process's own memory: its measurements, its viewers, its cached settings. */
        static Task everyProcess(String name, Duration every, Runnable work) {
            return new Task(name, every, work, true);
        }
    }

    /** Features publish their tasks by implementing this. */
    interface Source {
        List<Task> tasks();
    }

    record Health(String name, long everySeconds, Instant lastRunAt, double lastMs, long runs, long failures, String lastError) {}

    private static final class State {
        final Task task;
        volatile Instant lastRunAt;
        volatile double lastMs;
        volatile long runs;
        volatile long failures;
        volatile String lastError;

        State(Task task) {
            this.task = task;
        }
    }

    private static final Logger log = LoggerFactory.getLogger(OpsTasks.class);

    private final boolean enabled;
    private final ObjectProvider<Source> sources;
    private final List<State> states = new ArrayList<>();
    private ThreadPoolTaskScheduler scheduler;

    OpsTasks(@Value("${musictycoon.jobs.enabled:true}") boolean enabled, ObjectProvider<Source> sources) {
        this.enabled = enabled;
        this.sources = sources;
    }

    @Override
    public synchronized void start() {
        if (scheduler != null) return;
        if (states.isEmpty()) sources.orderedStream().flatMap(s -> s.tasks().stream()).map(State::new).forEach(states::add);
        List<State> here = states.stream().filter(s -> enabled || s.task.everyProcess()).toList();
        if (here.isEmpty()) return;
        ThreadPoolTaskScheduler created = new ThreadPoolTaskScheduler();
        created.setPoolSize(Math.max(2, here.size())); // a task that waits for the database must not hold up the others
        created.setThreadNamePrefix("ops-");
        created.setWaitForTasksToCompleteOnShutdown(true);
        created.setAwaitTerminationSeconds(5);
        created.initialize();
        scheduler = created;
        for (State state : here)
            created.scheduleWithFixedDelay(() -> run(state), Instant.now().plusMillis(1500), state.task.every());
    }

    private static void run(State state) {
        long started = System.nanoTime();
        try {
            state.task.work().run();
        } catch (RuntimeException e) {
            state.failures++;
            state.lastError = e.getClass().getSimpleName() + ": " + e.getMessage();
            log.error("Console task {} failed", state.task.name(), e);
        } finally {
            state.runs++;
            state.lastRunAt = Instant.now();
            state.lastMs = Telemetry.round((System.nanoTime() - started) / 1e6);
        }
    }

    List<Health> health() {
        return states.stream().map(s -> new Health(s.task.name(), s.task.every().toSeconds(), s.lastRunAt, s.lastMs,
                s.runs, s.failures, s.lastError)).toList();
    }

    @Override
    public synchronized void stop() {
        if (scheduler != null) scheduler.shutdown();
        scheduler = null;
    }

    @Override
    public synchronized boolean isRunning() {
        return scheduler != null;
    }
}
