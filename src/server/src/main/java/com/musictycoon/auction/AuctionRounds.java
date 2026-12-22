package com.musictycoon.auction;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.notification.NotificationService;
import org.springframework.jdbc.core.RowMapper;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;

/** FR-012. Bids and lifecycle changes both serialize on the round before acquiring any agency locks. */
@Service
public class AuctionRounds {
    private record Round(long id, Instant opensAt, Instant closesAt, String status, boolean announced, Instant firstClose, boolean rolling) {
        boolean due(Instant now, int noticeSeconds) {
            return !now.isBefore(closesAt) || (firstClose != null && !now.isBefore(firstClose)) || (status.equals("SCHEDULED")
                    && (!now.isBefore(opensAt) || (!announced && !now.isBefore(opensAt.minusSeconds(noticeSeconds)))));
        }
    }

    private record Lot(long id, long artistId, Long bidId, Long winnerId) {}
    private static final String SELECT_ROUND =
            "SELECT id, opens_at, closes_at, status, notice_sent_at, first_closes_at, rolling_mode FROM auction_round ";
    private static final RowMapper<Round> ROUND = (r, i) -> new Round(r.getLong(1), r.getTimestamp(2).toInstant(),
            r.getTimestamp(3).toInstant(), r.getString(4), r.getTimestamp(5) != null,
            r.getTimestamp(6) == null ? null : r.getTimestamp(6).toInstant(), r.getBoolean(7));

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final AuctionPool pool;
    private final AuctionBudget budgets;
    private final NotificationService notifications;

    AuctionRounds(JdbcClient jdbc, GameClock clock, GameConfig config, AuctionPool pool,
                  NotificationService notifications, AuctionBudget budgets) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.pool = pool;
        this.budgets = budgets;
        this.notifications = notifications;
    }

    /** Also called before serving the board or a bid so a scheduler tick never decides the cutoff. */
    @Scheduled(fixedDelayString = "${musictycoon.jobs.auction-ms:3000}")
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public void sync() {
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        int duration = AuctionRules.WINDOW_SECONDS*2;
        int notice = config.getInt("auction.notice.seconds");
        // Ordinary polls read the active rows without taking write locks.
        List<Round> rounds = new ArrayList<>(jdbc.sql(SELECT_ROUND
                + "WHERE status IN ('SCHEDULED', 'OPEN', 'SETTLING') ORDER BY opens_at").query(ROUND).list());
        prepareSchedule(now, duration, rounds);
        for (Round round : rounds) {
            if (round.due(now, notice)) advance(round.id(), notice, now);
        }
    }

    /** Create the current slot on a cold start and persist one upcoming lineup, including across midnight. */
    private void prepareSchedule(Instant now, int duration, List<Round> rounds) {
        ZoneId zone = clock.zone();
        LocalDate today = now.atZone(zone).toLocalDate();
        int[] hours = Arrays.stream(config.get("auction.hours").split(",", -1))
                .map(String::trim).mapToInt(Integer::parseInt).distinct().sorted().toArray();
        for (int hour : hours) {
            Instant opens = today.atTime(hour, 0).atZone(zone).toInstant();
            if (!now.isBefore(opens.plusSeconds(duration))) continue;
            ensure(opens, duration, rounds);
            if (opens.isAfter(now)) return;
        }
        ensure(today.plusDays(1).atTime(hours[0], 0).atZone(zone).toInstant(), duration, rounds);
    }

    private void ensure(Instant opens, int duration, List<Round> rounds) {
        if (rounds.stream().anyMatch(r -> r.opensAt().equals(opens))) return;
        // The unique opening time serializes concurrent first visits. Only the creator builds the pool.
        jdbc.sql("""
                        INSERT INTO auction_round (opens_at, closes_at, first_closes_at,rolling_mode) VALUES (?, ?, ?, TRUE)
                        ON DUPLICATE KEY UPDATE id = id
                        """).params(Timestamp.from(opens), Timestamp.from(opens.plusSeconds(duration)),
                        Timestamp.from(opens.plusSeconds(duration / 2))).update();
        Round round = jdbc.sql(SELECT_ROUND + "WHERE opens_at = ? FOR UPDATE")
                .param(Timestamp.from(opens)).query(ROUND).single();
        if (round.status().equals("CLOSED")) return;
        if (jdbc.sql("SELECT id FROM auction_lot WHERE round_id = ? LIMIT 1")
                .param(round.id()).query(Long.class).optional().isEmpty()) pool.createLots(round.id());
        rounds.add(round);
    }

    /** Only settle overdue rounds when returning to the hub. Do not create unrelated rounds on login. */
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public void settleExpired() {
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        jdbc.sql("""
                        SELECT id FROM auction_round WHERE status IN ('OPEN', 'SETTLING', 'SCHEDULED')
                        AND (closes_at <= ? OR first_closes_at <= ?) ORDER BY opens_at
                        """).params(Timestamp.from(now), Timestamp.from(now)).query(Long.class).list()
                .forEach(id -> advance(id, 0, now));
    }

    private void advance(long id, int noticeSeconds, Instant now) {
        // A competing request might have announced, opened, extended or closed this round while we waited.
        Round round = jdbc.sql(SELECT_ROUND + "WHERE id = ? FOR UPDATE").param(id).query(ROUND).single();
        if (round.status().equals("CLOSED") || !round.due(now, noticeSeconds)) return;
        if(round.rolling()) {
            advanceRolling(round,noticeSeconds,now);
            return;
        }
        if (!now.isBefore(round.closesAt())) {
            settle(id, now);
        } else if (round.firstClose() != null && !now.isBefore(round.firstClose())) {
            // A single locked transaction awards the first artist and enables the next one.
            settleLots(id, true);
            jdbc.sql("UPDATE auction_round SET first_closes_at = NULL, status = 'OPEN' WHERE id = ?")
                    .param(id).update();
        } else if (!now.isBefore(round.opensAt())) {
            jdbc.sql("UPDATE auction_round SET status = 'OPEN' WHERE id = ?").param(id).update();
            announce("AUCTION_OPEN", "경매가 시작됐어요.", now);
        } else {
            jdbc.sql("UPDATE auction_round SET notice_sent_at = ? WHERE id = ?")
                    .params(Timestamp.from(now), id).update();
            announce("AUCTION_NOTICE", "곧 경매가 시작돼요.", now);
        }
    }

    private void advanceRolling(Round round,int noticeSeconds,Instant now) {
        long id=round.id();
        if(round.status().equals("SCHEDULED")) {
            if(now.isBefore(round.opensAt())) {
                if(!round.announced() && !now.isBefore(round.opensAt().minusSeconds(noticeSeconds))) {
                    jdbc.sql("UPDATE auction_round SET notice_sent_at=? WHERE id=?")
                            .params(Timestamp.from(now),id).update();
                    announce("AUCTION_NOTICE","곧 경매가 시작돼요.",now);
                }
                return;
            }
            // An unlimited rolling round may overlap a scheduled slot.
            // Do not allow a second round to open while another one is active.
            if(jdbc.sql("SELECT EXISTS(SELECT 1 FROM auction_round WHERE id<>? AND status IN ('OPEN','SETTLING'))")
                    .param(id).query(Boolean.class).single())return;
            if(!now.isBefore(round.closesAt())) {
                settle(id,now);
                return;
            }
            jdbc.sql("""
                    UPDATE auction_round SET status='OPEN',first_closes_at=?,closes_at=? WHERE id=?
                    """).params(Timestamp.from(now.plusSeconds(AuctionRules.WINDOW_SECONDS)),
                    Timestamp.from(now.plusSeconds(2L*AuctionRules.WINDOW_SECONDS)),id).update();
            announce("AUCTION_OPEN","경매가 시작됐어요.",now);
            return;
        }
        if(round.firstClose()!=null) {
            if(now.isBefore(round.firstClose()))return;
            // Settle the first candidate atomically and give the second a fresh window.
            // A delayed scheduler or restart must not silently discard the second candidate.
            settleLots(id,true);
            jdbc.sql("UPDATE auction_round SET first_closes_at=NULL,status='OPEN',closes_at=? WHERE id=?")
                    .params(Timestamp.from(now.plusSeconds(AuctionRules.WINDOW_SECONDS)),id).update();
            return;
        }
        if(!now.isBefore(round.closesAt()))settle(id,now);
    }

    private void settle(long id, Instant now) {
        jdbc.sql("UPDATE auction_round SET status = 'SETTLING' WHERE id = ?").param(id).update();
        settleLots(id, false);
        budgets.close(id);
        int unsold = jdbc.sql("SELECT COUNT(*) FROM auction_lot WHERE round_id = ? AND status = 'UNSOLD'")
                .param(id).query(Integer.class).single();
        if (unsold > 0) announce("AUCTION_UNSOLD", "입찰이 없던 아티스트 " + unsold + "명이 유찰됐어요.", now);
        jdbc.sql("UPDATE auction_round SET status = 'CLOSED', first_closes_at = NULL WHERE id = ?").param(id).update();
    }

    private void settleLots(long id, boolean firstOnly) {
        // Only unfinished lots participate in a retry. Acquire winners' agency locks in ascending order.
        List<Lot> lots = jdbc.sql("""
                        SELECT l.id, l.artist_id, l.top_bid_id AS bid_id, b.agency_id AS winner_id
                        FROM auction_lot l LEFT JOIN bid b ON b.id = l.top_bid_id
                        WHERE l.round_id = ? AND l.status = 'OPEN'
                        AND (? = FALSE OR l.id = (SELECT MIN(id) FROM auction_lot WHERE round_id = ?))
                        ORDER BY b.agency_id, l.id
                        """).params(id, firstOnly, id).query((r, i) -> new Lot(r.getLong(1), r.getLong(2),
                        r.getObject(3, Long.class), r.getObject(4, Long.class))).list();
        for (Lot lot : lots) {
            if (lot.bidId() == null) {
                requireOne(jdbc.sql("""
                                UPDATE artist SET status = 'DISCARDED'
                                WHERE id = ? AND owner_agency_id IS NULL AND origin = 'AUCTION' AND status = 'IDLE'
                                """).param(lot.artistId()).update());
                requireOne(jdbc.sql("UPDATE auction_lot SET status = 'UNSOLD', version = version + 1 WHERE id = ?")
                        .param(lot.id()).update());
            } else {
                award(lot, budgets.required(id));
            }
        }
    }

    /** BID_HOLD already charged the full winning price. Do not charge the buyer a second time. */
    private void award(Lot lot, boolean byMail) {
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(lot.winnerId()).query(Long.class).single();
        requireOne(jdbc.sql("UPDATE bid SET status = 'WON' WHERE id = ? AND status = 'TOP'")
                .param(lot.bidId()).update());
        requireOne(jdbc.sql("""
                        UPDATE auction_lot SET status = 'SOLD', winner_agency_id = ?, version = version + 1
                        WHERE id = ? AND status = 'OPEN'
                        """).params(lot.winnerId(), lot.id()).update());
        if (byMail) {
            jdbc.sql("""
                INSERT INTO mail(agency_id,type,title,source_type,source_id,created_at)
                VALUES (?,'AUCTION_WON','아티스트 낙찰','AUCTION_LOT',?,?)
                ON DUPLICATE KEY UPDATE id=id
                """).params(lot.winnerId(),lot.id(),Timestamp.from(clock.now())).update();
            notifications.push(lot.winnerId(), "AUCTION_WON", "Mail");
            return;
        }
        requireOne(jdbc.sql("""
                        UPDATE artist SET owner_agency_id = ?
                        WHERE id = ? AND owner_agency_id IS NULL AND origin = 'AUCTION' AND status = 'IDLE'
                        """).params(lot.winnerId(), lot.artistId()).update());
        notifications.push(lot.winnerId(), "AUCTION_WON", "Auction");
    }

    private static void requireOne(int affected) {
        if (affected != 1) throw new IllegalStateException("Invalid auction settlement state");
    }

    private void announce(String type, String message, Instant now) {
        // Save one row per agency in a single statement, atomically with the round transition.
        jdbc.sql("""
                        INSERT INTO notification (agency_id, type, message, link_target, created_at)
                        SELECT id, ?, ?, 'Auction', ? FROM agency ORDER BY id
                        """).params(type, message, Timestamp.from(now)).update();
    }
}
