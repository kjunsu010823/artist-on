package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.time.LocalDate;
import java.util.concurrent.CompletableFuture;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.batch.core.BatchStatus;
import org.springframework.batch.core.ExitStatus;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;

class MarketWorkerLockTest extends IntegrationTest {
    @Autowired MarketWorkerLock lock;
    @Autowired MarketBatch batch;
    @Autowired JobRepository repository;
    @Autowired @Qualifier("marketSnapshotJob") Job job;

    @Test
    void competingWorkerCannotLaunchOrRecoverWhileOwnerHoldsLock() {
        LocalDate day = LocalDate.of(2023, 7, 3);
        var parameters = MarketBatch.snapshotParameters(MarketAggregation.Kind.DAILY, day).toJobParameters();
        lock.exclusive(() -> {
            lock.verifyOwner();
            var other = CompletableFuture.runAsync(() -> batch.aggregate(MarketAggregation.Kind.DAILY, day));
            assertThatThrownBy(other::join).hasRootCauseMessage("Another market worker owns the database lock");
            var recover = CompletableFuture.runAsync(() -> batch.recoverInterrupted(job));
            assertThatThrownBy(recover::join).hasRootCauseMessage("Another market worker owns the database lock");
            assertThat(repository.getLastJobExecution(job.getName(),parameters)).isNull();
            return null;
        });
        batch.aggregate(MarketAggregation.Kind.DAILY, day);
        assertThat(repository.getLastJobExecution(job.getName(),parameters).getStatus().toString())
                .isEqualTo("COMPLETED");
    }

    @Test
    void recoveryFindsInterruptedSnapshotEvenWhenItsBusinessMarkerWasCommitted() {
        LocalDate day = LocalDate.of(2023, 7, 4);
        var parameters = MarketBatch.snapshotParameters(MarketAggregation.Kind.DAILY, day).toJobParameters();
        batch.aggregate(MarketAggregation.Kind.DAILY, day);
        var orphan = repository.getLastJobExecution(job.getName(), parameters);
        // Simulates termination after the transaction and step completed but before the final job status committed.
        orphan.setStatus(BatchStatus.STARTED);
        orphan.setEndTime(null);
        repository.update(orphan);
        batch.recoverInterrupted(job);
        var recovered = repository.getLastJobExecution(job.getName(), parameters);
        assertThat(recovered.getStatus()).isEqualTo(BatchStatus.COMPLETED);
        assertThat(recovered.getId()).isNotEqualTo(orphan.getId());
        assertThat(recovered.getJobInstance().getId()).isEqualTo(orphan.getJobInstance().getId());
        assertThat(jdbc.sql("SELECT COUNT(*) FROM market_snapshot WHERE kind='DAILY' AND period_start=?")
                .param(day).query(Long.class).single()).isEqualTo(1);
    }

    @Test
    void recoveryAlsoContinuesIfSecondTerminationOccurredAfterFailedMarkerWasWritten() {
        LocalDate day = LocalDate.of(2023, 7, 5);
        var parameters = MarketBatch.snapshotParameters(MarketAggregation.Kind.DAILY, day).toJobParameters();
        batch.aggregate(MarketAggregation.Kind.DAILY, day);
        var interrupted = repository.getLastJobExecution(job.getName(), parameters);
        interrupted.setStatus(BatchStatus.FAILED);
        interrupted.setExitStatus(ExitStatus.FAILED.addExitDescription("Recovered interrupted market worker"));
        repository.update(interrupted);
        batch.recoverInterrupted(job);
        assertThat(repository.getLastJobExecution(job.getName(), parameters).getStatus())
                .isEqualTo(BatchStatus.COMPLETED);
    }
}
