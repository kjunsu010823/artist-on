package com.musictycoon.market;

import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

@Component
@org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(name="musictycoon.weekly-competition",havingValue="true")
class WeeklyRewardScheduler {
    private final WeeklyRewards rewards;
    private final MarketBatch batch;
    private final Job job;

    WeeklyRewardScheduler(WeeklyRewards rewards, MarketBatch batch, @Qualifier("weeklyRewardJob") Job job) {
        this.rewards = rewards;
        this.batch = batch;
        this.job = job;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-recovery-ms:5000}")
    void recoverRewards() {
        batch.recoverInterrupted(job);
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-reward-ms:300000}")
    void run() {
        for (var week : rewards.pendingWeeks()) {
            batch.execute(job, new JobParametersBuilder().addString("period", week.toString()).toJobParameters());
        }
    }
}
