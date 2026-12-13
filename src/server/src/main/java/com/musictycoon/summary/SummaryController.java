package com.musictycoon.summary;

import java.sql.Timestamp;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.notification.NotificationQuery;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * The away summary (FR-019, SCR-027). The client sends the previousLoginAt it got at login, so the same news never
 * shows twice: the next login moves that time forward. Nothing new means {@code show=false}.
 */
@RestController
@RequestMapping("/api/v1/summary")
class SummaryController {
    record Summary(boolean show, Instant since, List<Item> items) {}

    /** linkTarget is the UIRouter route the shortcut opens. */
    record Item(String kind, String label, long count, String linkTarget) {}

    private final JdbcClient jdbc;
    private final CurrentAgency currentAgency;
    private final GameClock clock;
    private final NotificationQuery notifications;
    private final MailQuery mail;

    SummaryController(JdbcClient jdbc, CurrentAgency currentAgency, GameClock clock, NotificationQuery notifications,
                      MailQuery mail) {
        this.jdbc = jdbc;
        this.currentAgency = currentAgency;
        this.clock = clock;
        this.notifications = notifications;
        this.mail = mail;
    }

    @GetMapping
    ResponseEntity<Summary> summary(@RequestParam(required = false) Instant since) {
        long agencyId = currentAgency.id();
        List<Item> items = new ArrayList<>();
        if (since != null) {
            Timestamp from = Timestamp.from(since);
            long productions = jdbc.sql("""
                            SELECT COUNT(*) FROM production WHERE agency_id = ? AND ends_at > ? AND ends_at <= ?
                            """)
                    .params(agencyId, from, Timestamp.from(clock.now())).query(Long.class).single();
            if (productions > 0) items.add(new Item("PRODUCTION", "끝난 곡 제작", productions, "Production"));
            // Training, gigs and auction results arrive as notifications from Seyoung's features.
            long ownNotices = jdbc.sql("""
                            SELECT COUNT(*) FROM notification WHERE agency_id = ? AND type = 'PRODUCTION_DONE' AND created_at > ?
                            """)
                    .params(agencyId, from).query(Long.class).single();
            long others = Math.max(0, notifications.countSince(agencyId, since) - ownNotices);
            if (others > 0) items.add(new Item("NEWS", "훈련 · 일감 · 경매 소식", others, "Notification"));
        }
        long unclaimed = mail.countUnclaimed(agencyId);
        if (unclaimed > 0) items.add(new Item("MAIL", "받지 않은 우편", unclaimed, "Mail"));
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(new Summary(!items.isEmpty(), since, items));
    }
}
