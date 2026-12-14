package com.musictycoon.notification;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

@Service
class JdbcNotifications implements NotificationService, NotificationQuery {
    private final JdbcClient jdbc;
    private final GameClock clock;

    JdbcNotifications(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    @Override
    public void push(long agencyId, String type, String linkTarget) {
        // The summary API uses AUCTION_NOTICE for the pre-opening notice in the ERD.
        String event = "AUCTION_OPENING_SOON".equals(type) ? "AUCTION_NOTICE" : type;
        String message = switch (event) {
            case "PRODUCTION_DONE" -> "곡 제작이 끝났어요. 녹음실에서 발매해 주세요.";
            case "TRAINING_DONE" -> "아티스트 훈련이 끝났어요.";
            case "GIG_DONE" -> "맡긴 일감이 끝났어요.";
            case "RANK_UP" -> "아티스트의 세션 랭크가 올랐어요.";
            case "AUCTION_NOTICE" -> "곧 경매가 시작돼요.";
            case "AUCTION_OPEN" -> "경매가 시작됐어요.";
            case "AUCTION_OUTBID" -> "더 높은 입찰가가 나왔어요. 경매 화면의 반환 우편에서 받아 주세요.";
            case "AUCTION_WON" -> "경매에서 아티스트를 낙찰받았어요.";
            case "AUCTION_LOST" -> "다른 기획사가 아티스트를 낙찰받았어요.";
            case "AUCTION_UNSOLD" -> "입찰 없이 경매가 끝났어요.";
            default -> type;
        };
        insert(agencyId, event, message, linkTarget);
    }

    @Override
    public void pushGigDone(long agencyId, String artist, String gig, long pay) {
        insert(agencyId, "GIG_DONE", artist + " · " + gig + " · 보수 +" + pay, "Gig");
    }

    @Override
    public void pushRankUp(long agencyId, String artist, String session, boolean nextRankPossible, String linkTarget) {
        String outlook = nextRankPossible ? "다음 랭크에도 도전할 수 있어요." : "이 세션의 마지막 랭크에 도달했어요.";
        insert(agencyId, "RANK_UP", artist + " · " + session + " 랭크가 올랐어요. " + outlook, linkTarget);
    }

    private void insert(long agencyId, String event, String message, String linkTarget) {
        jdbc.sql("""
                        INSERT INTO notification (agency_id, type, message, link_target, created_at)
                        VALUES (?, ?, ?, ?, ?)
                        """)
                .params(agencyId, event, message, linkTarget, Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)))
                .update();
    }

    @Override
    public long countSince(long agencyId, Instant time) {
        return jdbc.sql("""
                        SELECT COUNT(*) FROM notification WHERE agency_id = ? AND created_at > ?
                        AND type NOT IN ('AUCTION_NOTICE', 'AUCTION_OPENING_SOON', 'AUCTION_OPEN')
                        """)
                .params(agencyId, Timestamp.from(time.truncatedTo(ChronoUnit.SECONDS)))
                .query(Long.class).single();
    }
}
