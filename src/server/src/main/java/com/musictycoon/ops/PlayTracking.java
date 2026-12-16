package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;

/** Stores what the app reports: one row per session, kept up to date, and the events in order. */
@Service
class PlayTracking implements OpsTasks.Source {
    /** The app reports at least every 30 seconds while it is open; after this long without a report it is gone. */
    static final int LIVE_SECONDS = 75;
    /** A session of hours stays far below this. It bounds what one account can write. */
    private static final int MAX_SEQ = 20_000;
    private static final Duration EVENTS_KEPT = Duration.ofDays(30);
    private static final Duration SESSIONS_KEPT = Duration.ofDays(90);
    private static final Duration TRAFFIC_KEPT = Duration.ofDays(60);
    private static final int CLEAN_BATCH = 5000;

    private record Known(long id, long userId, int lastSeq) {}

    private final JdbcClient jdbc;
    private final JdbcTemplate template;
    private final GameClock clock;
    private final Telemetry telemetry;
    private final TransactionTemplate tx;

    PlayTracking(JdbcClient jdbc, JdbcTemplate template, GameClock clock, Telemetry telemetry, TransactionTemplate tx) {
        this.jdbc = jdbc;
        this.template = template;
        this.clock = clock;
        this.telemetry = telemetry;
        this.tx = tx;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(new OpsTasks.Task("앱 사용 기록 정리", Duration.ofHours(1), this::clean));
    }

    /** Returns how many events were new. */
    int store(long userId, String client, PlayTelemetryController.Report report) {
        telemetry.seen(userId);
        Instant now = clock.now();
        String platform = client.equals(Telemetry.UNKNOWN_CLIENT) ? "unknown" : client.substring(0, client.indexOf(' '));
        String version = client.equals(Telemetry.UNKNOWN_CLIENT) ? "" : client.substring(client.indexOf(' ') + 1);
        Instant started = now.minusMillis(report.events().stream().mapToLong(PlayTelemetryController.Event::ago).max().orElse(0));
        return tx.execute(s -> {
            jdbc.sql("""
                            INSERT IGNORE INTO play_session (client_key, user_id, platform, app_version, device, os, started_at, last_at)
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                            """)
                    .params(report.session(), userId, platform, version, cut(report.device(), 60), cut(report.os(), 60),
                            Timestamp.from(started), Timestamp.from(now)).update();
            Known known = jdbc.sql("SELECT id, user_id, last_seq FROM play_session WHERE client_key = ? FOR UPDATE")
                    .param(report.session()).query((r, n) -> new Known(r.getLong(1), r.getLong(2), r.getInt(3))).single();
            if (known.userId() != userId) return 0; // not this player's session: nothing to add
            return append(known, now, report);
        });
    }

    private int append(Known known, Instant now, PlayTelemetryController.Report report) {
        List<Object[]> rows = new ArrayList<>();
        int seq = known.lastSeq();
        int screens = 0, taps = 0, errors = 0, exceptions = 0;
        Integer startMs = null;
        for (PlayTelemetryController.Event e : report.events()) {
            if (e.seq() <= seq || e.seq() > MAX_SEQ) continue; // stored by an earlier try of the same report
            seq = e.seq();
            switch (e.kind()) {
                case "SCREEN" -> screens++;
                case "TAP" -> taps++;
                case "API_ERROR" -> errors++;
                case "EXCEPTION" -> exceptions++;
                case "START" -> startMs = Math.max(0, e.ms());
                // The app starts again and finds that the session before never said goodbye.
                case "CRASH" -> jdbc.sql("UPDATE play_session SET crashed = TRUE, foreground = FALSE WHERE client_key = ? AND user_id = ?")
                        .params(cut(e.detail(), 32), known.userId()).update();
                default -> { }
            }
            rows.add(new Object[] {known.id(), e.seq(), Timestamp.from(now.minusMillis(e.ago())), e.kind(), cut(e.name(), 120),
                    cut(e.prev(), 40), Math.max(0, e.ms()), Double.isFinite(e.value()) ? e.value() : 0, e.extra(),
                    e.detail() == null || e.detail().isBlank() ? null : cut(e.detail(), 2000)});
        }
        if (!rows.isEmpty())
            template.batchUpdate("""
                    INSERT INTO play_event (session_id, seq, `at`, kind, name, prev, ms, `value`, extra, detail)
                    VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                    """, rows);
        jdbc.sql("""
                        UPDATE play_session SET last_at = GREATEST(last_at, ?), play_ms = GREATEST(play_ms, ?), foreground = ?,
                               screen = IF(? = '', screen, ?), last_seq = ?, screens = screens + ?, taps = taps + ?,
                               api_errors = api_errors + ?, exceptions = exceptions + ?, start_ms = COALESCE(start_ms, ?)
                        WHERE id = ?
                        """)
                .params(Arrays.asList(Timestamp.from(now), report.playMs(), report.foreground(), cut(report.screen(), 40),
                        cut(report.screen(), 40), seq, screens, taps, errors, exceptions, startMs, known.id())).update();
        return rows.size();
    }

    void clean() {
        Instant now = clock.now();
        delete("play_event WHERE `at` < ?", now.minus(EVENTS_KEPT));
        delete("play_session WHERE last_at < ?", now.minus(SESSIONS_KEPT));
        delete("ops_traffic WHERE minute_at < ?", Instant.now().minus(TRAFFIC_KEPT));
    }

    /** In small steps, so that the game never waits behind one long delete. */
    private void delete(String what, Instant before) {
        int gone;
        do gone = jdbc.sql("DELETE FROM " + what + " LIMIT " + CLEAN_BATCH).param(Timestamp.from(before)).update();
        while (gone == CLEAN_BATCH);
    }

    private static String cut(String text, int length) {
        if (text == null) return "";
        String clean = text.strip();
        return clean.length() <= length ? clean : clean.substring(0, length);
    }
}
