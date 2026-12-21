package com.musictycoon.market;

import java.time.LocalDate;

import org.springframework.batch.core.BatchStatus;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.JobExecution;
import org.springframework.batch.core.job.parameters.JobParameters;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.batch.core.launch.JobOperator;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.stereotype.Service;

@Service
class MarketBatch {
    private final JobOperator operator;
    private final JobRepository repository;
    private final Job marketSnapshotJob;

    MarketBatch(JobOperator operator, JobRepository repository, @Qualifier("marketSnapshotJob") Job marketSnapshotJob) {
        this.operator = operator;
        this.repository = repository;
        this.marketSnapshotJob = marketSnapshotJob;
    }

    void aggregate(MarketAggregation.Kind kind, LocalDate period) {
        execute(marketSnapshotJob, snapshotParameters(kind, period).toJobParameters());
    }

    static JobParametersBuilder snapshotParameters(MarketAggregation.Kind kind, LocalDate period) {
        return new JobParametersBuilder().addString("kind", kind.name()).addString("period", period.toString());
    }

    JobExecution execute(Job job, JobParameters parameters) {
        try {
            JobExecution previous = repository.getLastJobExecution(job.getName(), parameters);
            if (previous != null && previous.getStatus() == BatchStatus.COMPLETED) return previous;
            JobExecution result = previous == null ? operator.start(job, parameters) : operator.restart(previous);
            if (result.getStatus() != BatchStatus.COMPLETED) {
                throw new IllegalStateException("Batch execution " + result.getId() + " ended " + result.getStatus());
            }
            return result;
        } catch (Exception failure) {
            throw new IllegalStateException("Market batch " + job.getName() + " failed for " + parameters, failure);
        }
    }
}
