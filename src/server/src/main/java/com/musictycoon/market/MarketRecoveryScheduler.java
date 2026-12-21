package com.musictycoon.market;

import org.springframework.batch.core.job.Job;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

@Component
class MarketRecoveryScheduler {
    private final MarketBatch batch;
    private final Job snapshot;

    MarketRecoveryScheduler(MarketBatch batch, @Qualifier("marketSnapshotJob") Job snapshot) {
        this.batch = batch;
        this.snapshot = snapshot;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-recovery-ms:5000}")
    void recoverSnapshots() {
        batch.recoverInterrupted(snapshot);
    }
}
