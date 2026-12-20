package com.musictycoon.ai;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.time.Instant;
import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.ZoneId;
import java.time.temporal.ChronoUnit;
import java.util.HexFormat;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

/**
 * ARTIST ON installs and their AI usage (ai-manager.md 15.2 AI-5/AI-6). Install ids and client addresses are stored
 * only as SHA-256. Every count change is one conditional statement, like {@link AiUsage}.
 */
@Repository
class AiInstalls {
    private final JdbcClient jdbc;

    AiInstalls(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    static String sha256(String prefix, String value) {
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256")
                    .digest((prefix + ":" + value).getBytes(StandardCharsets.UTF_8));
            return HexFormat.of().formatHex(digest);
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    /** The row for this install, created on first use. */
    long upsert(String installId) {
        String hash = sha256("ai-install", installId);
        jdbc.sql("INSERT IGNORE INTO ai_install (install_hash) VALUES (?)").param(hash).update();
        long id = jdbc.sql("SELECT id FROM ai_install WHERE install_hash = ?").param(hash).query(Long.class).single();
        touch(id);
        return id;
    }

    /** @return false when the install was cleaned up (inactive for 30 days): the app must get a new token */
    boolean touch(long installId) {
        return jdbc.sql("UPDATE ai_install SET last_seen_at = CURRENT_TIMESTAMP(3) WHERE id = ?").param(installId)
                .update() == 1;
    }

    /** One token issue for this address in the current hour, if under the limit. */
    boolean reserveIssue(String clientAddress, Instant now, ZoneId zone, int limit) {
        if (limit <= 0) return false;
        String ip = sha256("ai-ip", clientAddress == null ? "" : clientAddress);
        LocalDateTime hour = LocalDateTime.ofInstant(now, zone).truncatedTo(ChronoUnit.HOURS);
        jdbc.sql("INSERT IGNORE INTO ai_install_issue (ip_hash, hour_start) VALUES (?, ?)").params(ip, hour).update();
        return jdbc.sql("UPDATE ai_install_issue SET issued = issued + 1 WHERE ip_hash = ? AND hour_start = ? AND issued < ?")
                .params(ip, hour, limit).update() == 1;
    }

    boolean reserve(long installId, LocalDate day, int limit) {
        if (limit <= 0) return false;
        jdbc.sql("INSERT IGNORE INTO ai_install_usage (install_id, day) VALUES (?, ?)").params(installId, day).update();
        return jdbc.sql("UPDATE ai_install_usage SET questions = questions + 1 WHERE install_id = ? AND day = ? AND questions < ?")
                .params(installId, day, limit).update() == 1;
    }

    void release(long installId, LocalDate day) {
        jdbc.sql("UPDATE ai_install_usage SET questions = GREATEST(questions - 1, 0) WHERE install_id = ? AND day = ?")
                .params(installId, day).update();
    }

    void addCost(long installId, LocalDate day, long input, long output, long cacheRead, long costMicros) {
        jdbc.sql("""
                        UPDATE ai_install_usage SET input_tokens = input_tokens + ?, output_tokens = output_tokens + ?,
                               cache_read_tokens = cache_read_tokens + ?, cost_micros = cost_micros + ?
                        WHERE install_id = ? AND day = ?
                        """).params(input, output, cacheRead, costMicros, installId, day).update();
    }

    boolean feedback(long installId, String traceId, int score, String reason) {
        return jdbc.sql("INSERT IGNORE INTO ai_install_feedback (install_id, trace_id, score, reason) VALUES (?, ?, ?, ?)")
                .params(installId, traceId, score, reason).update() == 1;
    }

    int questions(long installId, LocalDate day) {
        return jdbc.sql("SELECT questions FROM ai_install_usage WHERE install_id = ? AND day = ?").params(installId, day)
                .query(Integer.class).optional().orElse(0);
    }

    /** ADR-027: nothing about an install is kept past 30 days of inactivity; issue counters past a day. */
    int[] cleanup(Instant now, LocalDate today, ZoneId zone) {
        int installs = jdbc.sql("DELETE FROM ai_install WHERE last_seen_at < ?").param(now.minus(30, ChronoUnit.DAYS))
                .update();
        int usage = jdbc.sql("DELETE FROM ai_install_usage WHERE day < ?").param(today.minusDays(30)).update();
        int issues = jdbc.sql("DELETE FROM ai_install_issue WHERE hour_start < ?")
                .param(LocalDateTime.ofInstant(now.minus(1, ChronoUnit.DAYS), zone)).update();
        return new int[] {installs, usage, issues};
    }
}
