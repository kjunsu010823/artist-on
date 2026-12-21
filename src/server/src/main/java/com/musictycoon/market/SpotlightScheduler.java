package com.musictycoon.market;

import java.time.LocalDate;

import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

@Component
class SpotlightScheduler {
    private final WeeklySpotlight spotlight;
    private final MarketBatch batch;
    private final Job job;

    SpotlightScheduler(WeeklySpotlight spotlight, MarketBatch batch, @Qualifier("spotlightJob") Job job) {
        this.spotlight=spotlight;
        this.batch=batch;
        this.job=job;
    }

    @Scheduled(fixedDelayString="${musictycoon.jobs.market-recovery-ms:5000}")
    void recover() {
        batch.recoverInterrupted(job);
    }

    @Scheduled(fixedDelayString="${musictycoon.jobs.spotlight-ms:300000}")
    void publish() {
        LocalDate week=spotlight.current();
        if (!spotlight.ready(week) && spotlight.hasCatalog()) {
            batch.execute(job,new JobParametersBuilder().addString("period",week.toString()).toJobParameters());
        }
    }
}
