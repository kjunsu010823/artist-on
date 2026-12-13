package com.musictycoon.artist;

import java.sql.Timestamp;
import java.time.temporal.ChronoUnit;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Component;

/** Each agency settles in its own transaction, even when no client is connected. */
@Component
class TrainingCompletionJob {
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final TrainingCompletion completion;

    TrainingCompletionJob(JdbcClient jdbc, GameClock clock, TrainingCompletion completion) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.completion = completion;
    }

    @Scheduled(fixedDelayString = "${musictycoon.jobs.training-complete-ms:15000}")
    void run() {
        jdbc.sql("""
                        SELECT a.owner_agency_id FROM training t JOIN artist a ON a.id = t.artist_id
                        WHERE t.status = 'IN_PROGRESS' AND t.ends_at <= ? AND a.owner_agency_id IS NOT NULL
                        ORDER BY t.ends_at, t.id LIMIT 200
                        """)
                .param(Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)))
                .query(Long.class).list().stream().distinct().forEach(completion::completeDue);
    }
}
