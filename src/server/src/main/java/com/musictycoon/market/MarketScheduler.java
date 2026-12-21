package com.musictycoon.market;

import java.time.LocalDate;

import com.musictycoon.market.MarketAggregation.Kind;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

@Component
class MarketScheduler {
    private static final Logger log = LoggerFactory.getLogger(MarketScheduler.class);
    private final MarketAggregation aggregation;
    private final MarketBatch batch;

    MarketScheduler(MarketAggregation aggregation, MarketBatch batch) {
        this.aggregation = aggregation;
        this.batch = batch;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-daily-ms:300000}")
    void daily() {
        catchUp(Kind.DAILY, 1);
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.market-weekly-ms:300000}")
    void weekly() {
        if (aggregation.weeklyEnabled()) catchUp(Kind.WEEKLY, 7);
    }

    private void catchUp(Kind kind, int stepDays) {
        LocalDate end = aggregation.latestClosed(kind);
        LocalDate next = aggregation.lastCompleted(kind).map(d -> d.plusDays(stepDays)).orElse(end);
        // First deployment starts with the last closed period. Subsequent outages catch up in bounded passes.
        for (int i = 0; i < 7 && !next.isAfter(end); i++, next = next.plusDays(stepDays)) {
            batch.aggregate(kind, next);
            log.info("Market {} snapshot completed for {}", kind, next);
        }
    }
}
