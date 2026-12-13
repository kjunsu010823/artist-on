package com.musictycoon.production;

import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** Finishes productions whose time is up even when nobody has the app open, so the away summary can count them. */
@Component
class ProductionCompletionJob {
    private final ProductionService productions;

    ProductionCompletionJob(ProductionService productions) {
        this.productions = productions;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.production-complete-ms:15000}")
    void run() {
        productions.completeDue();
    }
}
