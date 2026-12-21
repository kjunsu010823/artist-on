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
    Job marketSnapshotJob(JobRepository repository, PlatformTransactionManager transactionManager,
                          MarketAggregation aggregation) {
        Step aggregate = new StepBuilder("aggregateMarket", repository)
                .tasklet((contribution, chunk) -> {
                    var parameters = contribution.getStepExecution().getJobExecution().getJobParameters();
                    aggregation.aggregate(MarketAggregation.Kind.valueOf(parameters.getString("kind")),
                            LocalDate.parse(parameters.getString("period")));
                    return RepeatStatus.FINISHED;
                }, transactionManager).build();
        return new JobBuilder("marketSnapshotJob", repository).start(aggregate).build();
    }

    @Bean
    Job weeklyRewardJob(JobRepository repository, PlatformTransactionManager transactionManager,
                        WeeklyRewards rewards) {
        Step plan = new StepBuilder("planWeeklyRewards", repository)
                .tasklet((contribution, chunk) -> {
                    LocalDate week = LocalDate.parse(contribution.getStepExecution().getJobExecution()
                            .getJobParameters().getString("period"));
                    rewards.plan(week);
                    return RepeatStatus.FINISHED;
                }, transactionManager).build();
        Step deliver = new StepBuilder("deliverWeeklyRewards", repository)
                .tasklet((contribution, chunk) -> {
                    LocalDate week = LocalDate.parse(contribution.getStepExecution().getJobExecution()
                            .getJobParameters().getString("period"));
                    int sent = rewards.deliverPage(week);
                    contribution.incrementWriteCount(sent);
                    return sent == WeeklyRewards.PAGE_SIZE ? RepeatStatus.CONTINUABLE : RepeatStatus.FINISHED;
                }, transactionManager).build();
        return new JobBuilder("weeklyRewardJob", repository).start(plan).next(deliver).build();
    }
}
