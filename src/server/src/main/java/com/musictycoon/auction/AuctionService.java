package com.musictycoon.auction;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.format.DateTimeFormatter;
import java.util.List;

import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.artist.OfficeRoster;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.mail.MailService;
import com.musictycoon.notification.NotificationService;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-012. The round serializes all bids and settlement. The agency serializes signing and spending. */
@Service
class AuctionService {
    record Board(long roundId, String status, int remainingSeconds, String nextOpen, int extendCount,
                 long currency, long held, int ownedCount, int capacity, boolean firstWinGuest,
                 List<Lot> lots, List<Lot> preview, List<Refund> refunds, int participantCount, boolean budgetRequired, long walletBalance, AuctionBudget.Entry budget, boolean studioBudgetEnabled, boolean rollingMode, long nextRoundId, boolean preEntryOpen, AuctionBudget.Entry upcomingBudget) {}
    record Lot(long id, int version, long artistId, String name, String potentialGrade, String session, int rank,
               long startPrice, long currentPrice, long minimumBid, long bidStep, String status, boolean mine, boolean outbid,
               boolean hasBid, String blockedReason, String winnerName, List<Skill> skills, List<Bidder> bidders) {}
    record Skill(String name, int rank) {}
    record Bidder(String name, long amount, boolean mine) {}
    record Refund(long mailId, String name, long amount) {}
    private record Round(long id, Instant closesAt, int extensions, String status, Instant firstClose, boolean rolling) {
        Instant deadline() { return firstClose == null ? closesAt : firstClose; }
    }
    private record Price(long floor, long percent) {
        long step(long current) {
            // ceil without multiplying the entire balance by the percentage.
            return Math.max(floor, (current / 100) * percent + (current % 100 * percent + 99) / 100);
        }

        long minimum(long current, boolean hasBid) {
            return hasBid ? Math.addExact(current, step(current)) : current;
        }
    }
    private record Player(long id, long balance, int owned, int capacity, long topLot, long held, boolean guest, int pending) {
        String restriction(long lotId) {
            if (owned == 0) return "하람을 먼저 무료로 영입해 주세요.";
            if (topLot != 0 && topLot != lotId) return "다른 출품에 최고 입찰 중이에요.";
            if (owned + pending >= capacity) return "기획실 정원이 가득 찼어요.";
            return "";
        }
    }

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final WalletService wallet;
    private final AuctionBudget budgets;
    @org.springframework.beans.factory.annotation.Value("${musictycoon.dev.fixtures:false}") private boolean devFixtures;
    private final MailService mail;
    private final NotificationService notifications;

    AuctionService(JdbcClient jdbc, GameClock clock, GameConfig config, WalletService wallet,
                   MailService mail, NotificationService notifications, AuctionBudget budgets) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.wallet = wallet;
        this.budgets = budgets;
        this.mail = mail;
        this.notifications = notifications;
    }

    private Player player(long agency) {
        return jdbc.sql("""
                        SELECT a.currency, COALESCE(f.level, 1), u.provider, b.lot_id, b.amount,
                               (SELECT COUNT(*) FROM artist WHERE owner_agency_id = a.id AND status <> 'DISCARDED'),
                               (SELECT COUNT(*) FROM mail WHERE agency_id=a.id AND type='AUCTION_WON' AND claimed_at IS NULL)
                        FROM agency a JOIN user_account u ON u.id = a.user_id
                        LEFT JOIN facility f ON f.agency_id = a.id AND f.type = 'OFFICE'
                        LEFT JOIN bid b ON b.agency_id = a.id AND b.status = 'TOP'
                        WHERE a.id = ?
                        """).param(agency).query((r, n) -> new Player(agency, r.getLong(1), r.getInt(6),
                        OfficeRoster.capacity(config, r.getInt(2)), r.getLong(4), r.getLong(5),
                        "GUEST".equals(r.getString(3)), r.getInt(7))).single();
    }

    private Price prices() {
        return new Price(config.getLong("auction.bid.min"), config.getLong("auction.bid.percent"));
    }

    @Transactional
    public void heartbeat(long agency) {
        Instant now = clock.now();
        jdbc.sql("""
                INSERT INTO auction_presence (round_id, agency_id, last_seen)
                SELECT id, ?, ? FROM auction_round WHERE status = 'OPEN' AND opens_at <= ? AND closes_at > ?
                ON DUPLICATE KEY UPDATE last_seen = VALUES(last_seen)
                """).params(agency, Timestamp.from(now), Timestamp.from(now), Timestamp.from(now)).update();
    }

    @Transactional(readOnly = true)
    public Board board(long agency) {
        Instant now = clock.now();
        Player p = player(agency);
        Round last = jdbc.sql("""
                        SELECT id, closes_at, extend_count, status, first_closes_at, rolling_mode FROM auction_round
                        WHERE status IN ('OPEN', 'CLOSED') AND opens_at <= ? ORDER BY (status='OPEN') DESC, opens_at DESC LIMIT 1
                        """).param(Timestamp.from(now)).query((r, n) -> new Round(r.getLong(1),
                        r.getTimestamp(2).toInstant(), r.getInt(3), r.getString(4),
                        r.getTimestamp(5) == null ? null : r.getTimestamp(5).toInstant(),r.getBoolean(6))).optional()
                .orElse(new Round(0, Instant.EPOCH, 0, "CLOSED", null, false));
        record Upcoming(long id, Instant time, boolean rolling) {}
        Upcoming next = jdbc.sql("""
                        SELECT id, opens_at,rolling_mode FROM auction_round WHERE status = 'SCHEDULED' ORDER BY opens_at LIMIT 1
                        """).query((r, n) -> new Upcoming(r.getLong(1), r.getTimestamp(2).toInstant(),r.getBoolean(3))).single();
        boolean open = last.status().equals("OPEN");
        boolean preEntry=!open && next.rolling() && now.isBefore(next.time()) &&
                !now.isBefore(next.time().minusSeconds(config.getInt("auction.notice.seconds")));
        Instant deadline = open ? last.deadline() : next.time();
        int remaining = Math.toIntExact(Math.max(0, deadline.getEpochSecond() - now.getEpochSecond()));
        Price price = prices();
        long walletBalance=p.balance();
        boolean required=budgets.required(last.id());
        var budget=budgets.find(last.id(),agency);
        if(required && open)p=new Player(p.id(),budget==null?0:budget.availableAmount(),p.owned(),p.capacity(),p.topLot(),p.held(),p.guest(),p.pending());
        List<Lot> lots = last.id() == 0 ? List.of() : lots(last.id(), p, price, open, last.firstClose() != null,last.rolling());
        boolean firstWin = p.guest() && !open && lots.stream().anyMatch(Lot::mine)
                && jdbc.sql("SELECT COUNT(*) FROM auction_lot WHERE winner_agency_id = ?")
                        .param(agency).query(Long.class).single() == 1;
        List<Refund> refunds = jdbc.sql("""
                        SELECT m.id, a.name, m.currency_amount FROM mail m
                        JOIN bid b ON b.id = m.source_id AND b.agency_id = m.agency_id
                        JOIN auction_lot l ON l.id = b.lot_id JOIN artist a ON a.id = l.artist_id
                        WHERE m.agency_id = ? AND m.type = 'AUCTION_REFUND' AND m.source_type = 'BID'
                        AND m.item_id IS NULL AND m.currency_amount > 0 AND m.claimed_at IS NULL ORDER BY m.id DESC
                        """).param(agency).query((r, n) -> new Refund(r.getLong(1), r.getString(2), r.getLong(3))).list();
        return new Board(last.id(), last.status(), remaining,
                DateTimeFormatter.ofPattern("MM.dd HH:mm").withZone(clock.zone()).format(next.time()),
                last.extensions(), p.balance(), p.held(), p.owned()+p.pending(), p.capacity(), firstWin, lots,
                open ? List.of() : lots(next.id(), p, price, false, false,next.rolling()), refunds,
                open ? jdbc.sql("SELECT COUNT(*) FROM auction_presence WHERE round_id = ? AND last_seen > ?")
                        .params(last.id(), Timestamp.from(now.minusSeconds(12))).query(Integer.class).single() : 0, required, walletBalance, budget, devFixtures && p.guest(),last.id()==0?next.rolling():last.rolling(), next.id(),preEntry, !open?budgets.find(next.id(),agency):null);
    }

    private List<Lot> lots(long roundId, Player p, Price price, boolean open, boolean firstOnly,boolean rolling) {
        boolean won=rolling && hasWon(roundId,p.id());
        ArtistRanks ranks = ArtistRanks.load(config);
        var skills = new java.util.HashMap<Long, List<Skill>>();
        jdbc.sql("""
                SELECT l.id, s.name, sk.exp FROM auction_lot l
                JOIN artist_skill sk ON sk.artist_id = l.artist_id JOIN session s ON s.id = sk.session_id
                WHERE l.round_id = ? ORDER BY l.id, s.id
                """).param(roundId).query((r, n) -> {
                    skills.computeIfAbsent(r.getLong(1), k -> new java.util.ArrayList<>())
                            .add(new Skill(r.getString(2), ranks.rankOf(r.getInt(3))));
                    return true;
                }).list();
        var bidders = new java.util.HashMap<Long, List<Bidder>>();
        if (open) {
            jdbc.sql("""
                    SELECT lot_id, name, amount, own FROM (
                        SELECT b.lot_id, a.name, MAX(b.amount) amount, b.agency_id = ? own,
                               ROW_NUMBER() OVER (PARTITION BY b.lot_id ORDER BY (b.agency_id = ?), MAX(b.amount) DESC) pos
                        FROM bid b JOIN agency a ON a.id = b.agency_id
                        WHERE b.round_id = ? GROUP BY b.lot_id, b.agency_id, a.name
                    ) ranked WHERE pos <= 3 OR own ORDER BY lot_id, pos
                    """).params(p.id(), p.id(), roundId).query((r, n) -> {
                        bidders.computeIfAbsent(r.getLong(1), k -> new java.util.ArrayList<>())
                                .add(new Bidder(r.getString(2), r.getLong(3), r.getBoolean(4)));
                        return true;
                    }).list();
        }
        return jdbc.sql("""
                        SELECT l.id, l.version, a.id, a.name, a.potential_grade, s.name, l.start_price,
                               l.current_price, l.status, l.top_bid_id, b.agency_id,
                               EXISTS(SELECT 1 FROM bid past WHERE past.lot_id = l.id
                                      AND past.agency_id = ? AND past.status = 'OUTBID'), winner.name
                        FROM auction_lot l JOIN artist a ON a.id = l.artist_id
                        JOIN session s ON s.id = l.main_session_id
                        LEFT JOIN agency winner ON winner.id = l.winner_agency_id
                        LEFT JOIN bid b ON b.id = l.top_bid_id WHERE l.round_id = ? ORDER BY l.id
                        """).params(p.id(), roundId).query((r, n) -> {
                    long id = r.getLong(1);
                    boolean hasBid = r.getLong(10) != 0;
                    boolean mine = r.getLong(11) == p.id();
                    boolean waiting = firstOnly && n > 0;
                    String status = waiting ? "WAITING" : r.getString(9);
                    boolean active = open && status.equals("OPEN");
                    long current=r.getLong(8);
                    long min=active?(rolling?(hasBid?AuctionRules.nextOffer(current):current):price.minimum(current,hasBid)):0;
                    String reason = active ? p.restriction(id) : waiting ? "다음 순서예요." : "경매가 종료됐어요.";
                    if(active && won)reason="이번 회차 영입 완료 · 관전 가능";
                    else if(active && rolling && mine)reason="현재 최고 입찰 중이에요.";
                    else if(active && min==0)reason="최대 입찰가에 도달했어요.";
                    long shortage = min - (mine ? p.held() : 0) - p.balance();
                    if (reason.isEmpty() && shortage > 0) {
                        reason = String.format(java.util.Locale.ROOT, "%,d원 부족", shortage);
                    }
                    return new Lot(id, r.getInt(2), r.getLong(3), r.getString(4), r.getString(5), r.getString(6),
                            "S".equals(r.getString(5)) ? 2 : 1, r.getLong(7), r.getLong(8), min,
                            active ? (rolling ? (min>current?min-current:0) : price.step(current)) : 0, status,
                            mine, !mine && r.getBoolean(12), hasBid, reason, r.getString(13), skills.getOrDefault(id, List.of()),
                            bidders.getOrDefault(id, List.of()));
                }).list();
    }

    @Transactional
    public void bid(long agency, long roundId, long lotId, int expectedVersion, long amount) {
        Round round = jdbc.sql("""
                        SELECT id, closes_at, extend_count, status, first_closes_at, rolling_mode FROM auction_round
                        WHERE id = ? AND status = 'OPEN' FOR UPDATE
                        """).param(roundId).query((r, n) -> new Round(r.getLong(1), r.getTimestamp(2).toInstant(),
                        r.getInt(3), r.getString(4),
                        r.getTimestamp(5) == null ? null : r.getTimestamp(5).toInstant(),r.getBoolean(6))).optional().orElseThrow(AuctionService::closed);
        lockAgency(agency);
        Instant now = clock.now();
        if (!now.isBefore(round.deadline())) throw closed();
        if (round.firstClose() != null && lotId != jdbc.sql("SELECT MIN(id) FROM auction_lot WHERE round_id = ?")
                .param(roundId).query(Long.class).single()) {
            throw conflict("BID_BLOCKED", "아직 입찰 순서가 아니에요.");
        }
        // Take the first consistent read only after acquiring both locks, including on MySQL REPEATABLE READ.
        Player p = player(agency);
        boolean budgetMode=budgets.required(roundId);
        if(budgetMode && budgets.find(roundId,agency)==null)
            throw conflict("BUDGET_REQUIRED","경매 예산을 먼저 확정해 주세요.");
        record Current(long price, int version, long bidId, long bidder) {}
        Current top = jdbc.sql("""
                        SELECT l.current_price, l.version, l.top_bid_id, b.agency_id FROM auction_lot l
                        LEFT JOIN bid b ON b.id = l.top_bid_id
                        WHERE l.id = ? AND l.round_id = ? AND l.status = 'OPEN'
                        """).params(lotId, roundId).query((r, n) -> new Current(r.getLong(1), r.getInt(2),
                        r.getLong(3), r.getLong(4))).optional().orElseThrow(AuctionService::closed);
        if (expectedVersion != top.version())
            throw conflict("BID_CHANGED", "현재가가 바뀌었어요. 새 가격을 확인해 주세요.");
        String restriction = p.restriction(lotId);
        if (!restriction.isEmpty()) throw conflict("BID_BLOCKED", restriction);
        if(round.rolling() && hasWon(roundId,agency))
            throw conflict("BID_BLOCKED","이번 회차에 이미 영입했어요. 관전만 할 수 있어요.");
        if(round.rolling() && top.bidder()==agency)
            throw conflict("BID_ALREADY_LEADING","현재 최고 입찰 중이에요.");
        long minimum=round.rolling()?(top.bidId()==0?top.price():AuctionRules.nextOffer(top.price())):
                prices().minimum(top.price(),top.bidId()!=0);
        if(minimum==0)throw conflict("BID_BLOCKED","최대 입찰가에 도달했어요.");
        if(round.rolling() && amount>minimum)throw conflict("BID_CHANGED","다음 호가를 확인해 주세요.");
        if (amount < minimum) throw conflict("BID_TOO_LOW", "최소 입찰가는 " + minimum + "이에요.");
        long bidId = top.bidId();
        boolean raise = top.bidder() == agency;
        if (raise) {
            jdbc.sql("UPDATE bid SET amount = ?, raised_at = ? WHERE id = ? AND status = 'TOP'")
                    .params(amount, Timestamp.from(now), bidId).update();
        } else {
            if (bidId != 0) {
                jdbc.sql("UPDATE bid SET status = 'OUTBID', outbid_at = ? WHERE id = ? AND status = 'TOP'")
                        .params(Timestamp.from(now), bidId).update();
                if(budgetMode)budgets.refund(roundId,top.bidder(),top.price());
                else mail.send(top.bidder(), MailService.MailType.AUCTION_REFUND, top.price(), "BID", bidId);
                notifications.push(top.bidder(), "AUCTION_OUTBID", "Auction");
            }
            var key = new GeneratedKeyHolder();
            jdbc.sql("""
                            INSERT INTO bid (lot_id, round_id, agency_id, amount, status, created_at)
                            VALUES (?, ?, ?, ?, 'TOP', ?)
                            """).params(lotId, roundId, agency, amount, Timestamp.from(now)).update(key);
            bidId = key.getKey().longValue();
        }
        if(budgetMode)budgets.debit(roundId,agency,raise ? amount-top.price():amount);
        else wallet.spend(agency, raise ? amount - top.price() : amount, "BID_HOLD", new WalletService.Ref("bid", bidId));
        jdbc.sql("UPDATE auction_lot SET top_bid_id = ?, current_price = ?, version = version + 1 WHERE id = ?")
                .params(bidId, amount, lotId).update();
        if(round.rolling()) {
            Instant deadline=now.truncatedTo(java.time.temporal.ChronoUnit.SECONDS).plusSeconds(AuctionRules.WINDOW_SECONDS);
            boolean first=round.firstClose()!=null;
            jdbc.sql("""
                UPDATE auction_round SET closes_at=?,first_closes_at=?,extend_count=extend_count+1 WHERE id=?
                """).params(Timestamp.from(first?deadline.plusSeconds(AuctionRules.WINDOW_SECONDS):deadline),
                    first?Timestamp.from(deadline):null,roundId).update();
        } else if (round.extensions() < config.getInt("auction.extend.max") &&
                !now.isBefore(round.deadline().minusSeconds(config.getInt("auction.extend.window.seconds")))) {
            int extra = config.getInt("auction.extend.seconds");
            jdbc.sql("""
                    UPDATE auction_round SET closes_at = ?, first_closes_at = TIMESTAMPADD(SECOND, ?, first_closes_at),
                        extend_count = extend_count + 1 WHERE id = ?
                    """).params(Timestamp.from(round.closesAt().plusSeconds(extra)), extra, roundId).update();
        }
    }

    @Transactional
    public void join(long round,long agency,long amount,String owner,Long localBalance) {
        budgets.join(round,agency,amount,owner,localBalance);
    }

    @Transactional(readOnly=true)
    public AuctionBudget.Entry budget(long round,long agency) {
        return budgets.find(round,agency);
    }

    private boolean hasWon(long round,long agency) {
        return jdbc.sql("SELECT EXISTS(SELECT 1 FROM auction_lot WHERE round_id=? AND winner_agency_id=? AND status='SOLD')")
                .params(round,agency).query(Boolean.class).single();
    }

    private void lockAgency(long agency) {
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(agency).query(Long.class).single();
    }

    private static ApiException closed() {
        return conflict("AUCTION_CLOSED", "지금은 입찰할 수 없어요. 경매 상태를 다시 확인해 주세요.");
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
