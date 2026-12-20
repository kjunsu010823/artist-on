package com.musictycoon.ai;

import java.time.LocalDate;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

/** ai_usage: questions and cost per agency per day. Every change is one statement, so concurrent requests are safe. */
@Repository
class AiUsage {
    private final JdbcClient jdbc;

    AiUsage(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    /**
     * Takes one question from today's allowance. The conditional UPDATE is atomic on the row, so 30 concurrent
     * requests against a limit of 20 give exactly 20 successes (T-S05). Not an upsert: with the JDBC driver's default
     * "found rows" counting an unchanged upsert looks like an insert.
     */
    boolean reserve(long agencyId, LocalDate day, int limit) {
        if (limit <= 0) return false;
        jdbc.sql("INSERT IGNORE INTO ai_usage (agency_id, day) VALUES (?, ?)").params(agencyId, day).update();
        return jdbc.sql("UPDATE ai_usage SET questions = questions + 1 WHERE agency_id = ? AND day = ? AND questions < ?")
                .params(agencyId, day, limit).update() == 1;
    }

    /** Gives the question back when the AI could not answer (T-S06). */
    void release(long agencyId, LocalDate day) {
        jdbc.sql("UPDATE ai_usage SET questions = GREATEST(questions - 1, 0) WHERE agency_id = ? AND day = ?")
                .params(agencyId, day).update();
    }

    void addCost(long agencyId, LocalDate day, long input, long output, long cacheRead, long costMicros) {
        jdbc.sql("""
                        UPDATE ai_usage SET input_tokens = input_tokens + ?, output_tokens = output_tokens + ?,
                               cache_read_tokens = cache_read_tokens + ?, cost_micros = cost_micros + ?
                        WHERE agency_id = ? AND day = ?
                        """).params(input, output, cacheRead, costMicros, agencyId, day).update();
    }

    int questions(long agencyId, LocalDate day) {
        return jdbc.sql("SELECT questions FROM ai_usage WHERE agency_id = ? AND day = ?").params(agencyId, day)
                .query(Integer.class).optional().orElse(0);
    }

    /** Both games: the cap (ai.daily.cost.usd) is one budget (ai-manager.md 15.2 AI-6). */
    long dayCostMicros(LocalDate day) {
        return jdbc.sql("""
                        SELECT (SELECT COALESCE(SUM(cost_micros), 0) FROM ai_usage WHERE day = ?)
                             + (SELECT COALESCE(SUM(cost_micros), 0) FROM ai_install_usage WHERE day = ?)
                        """).params(day, day).query(Long.class).single();
    }

    /** @return false when this trace already has feedback from this agency */
    boolean feedback(long agencyId, String traceId, int score, String reason) {
        return jdbc.sql("INSERT IGNORE INTO ai_feedback (agency_id, trace_id, score, reason) VALUES (?, ?, ?, ?)")
                .params(agencyId, traceId, score, reason).update() == 1;
    }
}
