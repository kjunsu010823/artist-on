package com.musictycoon.market;

import java.time.LocalDate;
import java.time.LocalDateTime;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.batch.core.BatchStatus;
import org.springframework.batch.core.ExitStatus;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.JobExecution;
import org.springframework.batch.core.job.parameters.JobParameters;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.batch.core.launch.JobOperator;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

@Service
class MarketBatch {
    private static final Logger log = LoggerFactory.getLogger(MarketBatch.class);
    private static final String INTERRUPTED = "Recovered interrupted market worker";
    private final JobOperator operator;
    private final JobRepository repository;
    private final Job marketSnapshotJob;
    private final MarketWorkerLock lock;
    private final TransactionTemplate transactions;
    private final JdbcClient jdbc;

    MarketBatch(JobOperator operator, JobRepository repository, @Qualifier("marketSnapshotJob") Job marketSnapshotJob,
                MarketWorkerLock lock, PlatformTransactionManager transactionManager, JdbcClient jdbc) {
        this.operator = operator;
        this.repository = repository;
        this.marketSnapshotJob = marketSnapshotJob;
        this.lock = lock;
        this.transactions = new TransactionTemplate(transactionManager);
        this.jdbc = jdbc;
    }

    void aggregate(MarketAggregation.Kind kind, LocalDate period) {
        execute(marketSnapshotJob, snapshotParameters(kind, period).toJobParameters());
    }

    static JobParametersBuilder snapshotParameters(MarketAggregation.Kind kind, LocalDate period) {
        return new JobParametersBuilder().addString("kind", kind.name()).addString("period", period.toString());
    }

    JobExecution execute(Job job, JobParameters parameters) {
        return lock.exclusive(() -> executeLocked(job, parameters));
    }

    /** Also recovers executions whose domain completion row was committed before the process died. */
    void recoverInterrupted(Job job) {
        lock.exclusive(() -> {
            for (JobExecution interrupted : repository.findRunningJobExecutions(job.getName())) {
                executeLocked(job, interrupted.getJobParameters());
            }
            // If a second termination happened after marking FAILED but before creating the
            // replacement execution, the recovery description still identifies this instance.
            var pending = jdbc.sql("""
                    SELECT e.JOB_EXECUTION_ID FROM BATCH_JOB_EXECUTION e
                    JOIN BATCH_JOB_INSTANCE i ON i.JOB_INSTANCE_ID=e.JOB_INSTANCE_ID
                    WHERE i.JOB_NAME=? AND e.STATUS IN ('FAILED','STOPPED')
                      AND EXISTS (SELECT 1 FROM BATCH_JOB_EXECUTION h
                                  WHERE h.JOB_INSTANCE_ID=e.JOB_INSTANCE_ID AND h.EXIT_MESSAGE LIKE ?)
                      AND NOT EXISTS (SELECT 1 FROM BATCH_JOB_EXECUTION n
                                      WHERE n.JOB_INSTANCE_ID=e.JOB_INSTANCE_ID AND n.JOB_EXECUTION_ID>e.JOB_EXECUTION_ID)
                    ORDER BY e.JOB_EXECUTION_ID LIMIT 7
                    """).params(job.getName(), "%" + INTERRUPTED + "%").query(Long.class).list();
            for (long id : pending) {
                JobExecution interrupted = repository.getJobExecution(id);
                if (interrupted != null) executeLocked(job, interrupted.getJobParameters());
            }
            return null;
        });
    }

    private JobExecution executeLocked(Job job, JobParameters parameters) {
        try {
            lock.verifyOwner();
            JobExecution previous = repository.getLastJobExecution(job.getName(), parameters);
            if (previous != null && previous.getStatus() == BatchStatus.COMPLETED) return previous;
            if (previous != null && previous.getStatus().isRunning()) markInterrupted(previous);
            JobExecution result = previous == null ? operator.start(job, parameters) : operator.restart(previous);
            if (result.getStatus() != BatchStatus.COMPLETED) {
                throw new IllegalStateException("Batch execution " + result.getId() + " ended " + result.getStatus());
            }
            return result;
        } catch (Exception failure) {
            throw new IllegalStateException("Market batch " + job.getName() + " failed for " + parameters, failure);
        }
    }

    private void markInterrupted(JobExecution execution) {
        // Acquiring the session lock excludes other launchers. Preserve completed steps.
        lock.verifyOwner();
        transactions.executeWithoutResult(status -> {
            LocalDateTime now = LocalDateTime.now();
            ExitStatus interrupted = ExitStatus.FAILED.addExitDescription(INTERRUPTED);
            for (var step : execution.getStepExecutions()) {
                if (step.getStatus().isRunning()) {
                    step.setStatus(BatchStatus.FAILED);
                    step.setExitStatus(interrupted);
                    step.setEndTime(now);
                    repository.update(step);
                }
            }
            execution.setStatus(BatchStatus.FAILED);
            execution.setExitStatus(interrupted);
            execution.setEndTime(now);
            repository.update(execution);
        });
        log.warn("Recovered interrupted market JobExecution {}", execution.getId());
    }
}
