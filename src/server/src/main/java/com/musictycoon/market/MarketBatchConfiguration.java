package com.musictycoon.market;

import java.time.LocalDate;

import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.builder.JobBuilder;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.batch.core.step.Step;
import org.springframework.batch.core.step.builder.StepBuilder;
import org.springframework.batch.infrastructure.repeat.RepeatStatus;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.transaction.PlatformTransactionManager;

@Configuration
class MarketBatchConfiguration {
    @Bean
    Job spotlightJob(JobRepository repository, PlatformTransactionManager transactionManager,
                     WeeklySpotlight spotlight, MarketWorkerLock lock) {
        Step publish = new StepBuilder("publishSpotlight", repository)
                .tasklet((contribution, chunk) -> {
                    lock.verifyOwner();
                    spotlight.publish(LocalDate.parse(contribution.getStepExecution().getJobExecution()
                            .getJobParameters().getString("period")));
                    lock.verifyOwner();
                    return RepeatStatus.FINISHED;
                }, transactionManager).build();
        return new JobBuilder("spotlightJob", repository).start(publish).build();
    }

    @Bean
    Job marketSnapshotJob(JobRepository repository, PlatformTransactionManager transactionManager,
                          MarketAggregation aggregation, MarketWorkerLock lock) {
        Step aggregate = new StepBuilder("aggregateMarket", repository)
                .tasklet((contribution, chunk) -> {
                    lock.verifyOwner();
                    var parameters = contribution.getStepExecution().getJobExecution().getJobParameters();
                    aggregation.aggregate(MarketAggregation.Kind.valueOf(parameters.getString("kind")),
                            LocalDate.parse(parameters.getString("period")));
                    lock.verifyOwner();
                    return RepeatStatus.FINISHED;
                }, transactionManager).build();
        return new JobBuilder("marketSnapshotJob", repository).start(aggregate).build();
    }

    @Bean
    @org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(name="musictycoon.weekly-competition",havingValue="true")
    Job weeklyRewardJob(JobRepository repository, PlatformTransactionManager transactionManager,
                        WeeklyRewards rewards, MarketWorkerLock lock) {
        Step plan = new StepBuilder("planWeeklyRewards", repository)
                .tasklet((contribution, chunk) -> {
                    lock.verifyOwner();
                    LocalDate week = LocalDate.parse(contribution.getStepExecution().getJobExecution()
                            .getJobParameters().getString("period"));
                    rewards.plan(week);
                    lock.verifyOwner();
                    return RepeatStatus.FINISHED;
                }, transactionManager).build();
        Step deliver = new StepBuilder("deliverWeeklyRewards", repository)
                .tasklet((contribution, chunk) -> {
                    lock.verifyOwner();
                    LocalDate week = LocalDate.parse(contribution.getStepExecution().getJobExecution()
                            .getJobParameters().getString("period"));
                    var page = rewards.deliverPage(week);
                    lock.verifyOwner();
                    contribution.incrementWriteCount(page.sent());
                    return page.more() ? RepeatStatus.CONTINUABLE : RepeatStatus.FINISHED;
                }, transactionManager).build();
        return new JobBuilder("weeklyRewardJob", repository).start(plan).next(deliver).build();
    }
}
