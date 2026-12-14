package com.musictycoon.summary;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

import com.musictycoon.auction.AuctionRounds;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.mail.MailQuery;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * The away summary (FR-019, SCR-027): one line per thing that finished since the last visit, each with a shortcut,
 * plus what is still running. The client sends the previousLoginAt it got at login, so the same news never shows
 * twice: the next login moves that time forward. Nothing new means {@code show=false}.
 * Training, gig and auction news are Seyoung's notification rows, read here without changing them.
 */
@RestController
@RequestMapping("/api/v1/summary")
class SummaryController {
    /** awayMinutes is 0 without a since time. inProgress is empty when nothing runs. */
    record Summary(boolean show, Instant since, long awayMinutes, List<Item> items, String inProgress) {}

    /** linkTarget is the UIRouter route the shortcut opens; action is its button caption. */
    record Item(String kind, String label, String detail, long count, String linkTarget, String action) {}

    private static final int MAX_NEWS = 5;
    private static final Map<String, String> NEWS_LABELS = Map.of(
            "TRAINING_DONE", "훈련 완료",
            "GIG_DONE", "일감 완료",
            "AUCTION_WON", "경매 결과",
            "AUCTION_OUTBID", "경매 상회",
            "AUCTION_UNSOLD", "경매 결과",
            "RANK_UP", "랭크 승급");
    private static final String HIDDEN_TYPES = "'PRODUCTION_DONE', 'AUCTION_NOTICE', 'AUCTION_OPEN'";

    private final JdbcClient jdbc;
    private final CurrentAgency currentAgency;
    private final GameClock clock;
    private final MailQuery mail;
    private final GigCompletion gigs;
    private final AuctionRounds auctions;

    SummaryController(JdbcClient jdbc, CurrentAgency currentAgency, GameClock clock, MailQuery mail,
                      GigCompletion gigs, AuctionRounds auctions) {
        this.jdbc = jdbc;
        this.currentAgency = currentAgency;
        this.clock = clock;
        this.mail = mail;
        this.gigs = gigs;
        this.auctions = auctions;
    }

    @GetMapping
    ResponseEntity<Summary> summary(@RequestParam(required = false) Instant since) {
        long agencyId = currentAgency.id();
        // A returning player can reconnect between the deadline and the next scheduler tick.
        auctions.settleExpired();
        gigs.completeDue(agencyId);
        Instant now = clock.now();
        List<Item> items = new ArrayList<>();
        long away = 0;
        if (since != null && since.isBefore(now)) {
            away = Duration.between(since, now).toMinutes();
            Timestamp from = Timestamp.from(since);
            jdbc.sql("""
                            SELECT g.name, p.status FROM production p JOIN genre g ON g.id = p.genre_id
                            WHERE p.agency_id = ? AND p.status <> 'CANCELLED' AND p.ends_at > ? AND p.ends_at <= ? ORDER BY p.ends_at
                            """)
                    .params(agencyId, from, Timestamp.from(now))
                    .query((rs, n) -> new Item("PRODUCTION", "제작 완료", rs.getString(1) + " 곡 제작이 끝났어요", 1,
                            "Production", "RELEASED".equals(rs.getString(2)) ? "녹음실" : "발매하기"))
                    .list()
                    .forEach(items::add);

            List<Item> news = jdbc.sql("""
                            SELECT type, message, link_target FROM notification
                            WHERE agency_id = ? AND created_at > ? AND type NOT IN (%s)
                            ORDER BY created_at DESC, id DESC
                            """.formatted(HIDDEN_TYPES))
                    .params(agencyId, from)
                    .query((rs, n) -> new Item("NEWS", NEWS_LABELS.getOrDefault(rs.getString(1), "소식"), rs.getString(2),
                            1, rs.getString(3) == null ? "Notification" : rs.getString(3), "보기"))
                    .list();
            items.addAll(news.subList(0, Math.min(MAX_NEWS, news.size())));
            if (news.size() > MAX_NEWS)
                items.add(new Item("NEWS", "소식", "그 밖의 소식 " + (news.size() - MAX_NEWS) + "건",
                        news.size() - MAX_NEWS, "Notification", "알림함"));
        }
        long unclaimed = mail.countUnclaimed(agencyId);
        if (unclaimed > 0)
            items.add(new Item("MAIL", "우편 도착", "받지 않은 우편 " + unclaimed + "건", unclaimed, "Mail", "받기"));

        String running = jdbc.sql("SELECT ends_at FROM production WHERE agency_id = ? AND status = 'IN_PROGRESS'")
                .param(agencyId)
                .query((rs, n) -> rs.getTimestamp(1).toInstant())
                .optional()
                .filter(ends -> ends.isAfter(now))
                .map(ends -> {
                    long left = Duration.between(now, ends).toSeconds();
                    return "진행 중: 녹음실 제작 1건 · %d:%02d 남음".formatted(left / 60, left % 60);
                })
                .orElse("");
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(new Summary(!items.isEmpty(), since, away, items, running));
    }
}
