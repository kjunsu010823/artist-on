package com.musictycoon.market;

import org.springframework.batch.core.job.Job;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

@Component
class MarketRecoveryScheduler {
    private final MarketBatch batch;
    private final Job snapshot;
    private final Job reward;

    MarketRecoveryScheduler(MarketBatch batch, @Qualifier("marketSnapshotJob") Job snapshot,
                            @Qualifier("weeklyRewardJob") Job reward) {
        this.batch = batch;
        this.snapshot = snapshot;
        this.reward = reward;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-recovery-ms:5000}")
    void recoverSnapshots() {
        batch.recoverInterrupted(snapshot);
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-recovery-ms:5000}")
    void recoverRewards() {
        batch.recoverInterrupted(reward);
    }
}
