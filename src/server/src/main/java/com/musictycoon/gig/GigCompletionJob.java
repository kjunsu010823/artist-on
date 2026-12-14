package com.musictycoon.gig;

import java.sql.Timestamp;
import java.time.temporal.ChronoUnit;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** A separate transaction for each agency, including players who are offline. */
@Component
class GigCompletionJob {
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GigCompletion completion;

    GigCompletionJob(JdbcClient jdbc, GameClock clock, GigCompletion completion) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.completion = completion;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.gig-complete-ms:15000}")
    void run() {
        jdbc.sql("""
                        SELECT agency_id FROM gig_assignment WHERE status = 'IN_PROGRESS' AND ends_at <= ?
                        ORDER BY ends_at, id LIMIT 200
                        """).param(Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)))
                .query(Long.class).list().stream().distinct().forEach(completion::completeDue);
    }
}
