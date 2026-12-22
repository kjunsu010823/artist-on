package com.musictycoon.mail;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.List;

import com.musictycoon.common.ItemNames;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.wallet.WalletService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
class JdbcMailbox implements MailService, MailQuery {
    record Board(long currency, long unclaimedCount, int claimedCount, List<Message> mails, List<Item> inventory) {}
    record RankingTitle(String code,String name,int rank,Instant startsAt,Instant expiresAt) {}
    record Message(long mailId, String type, String title, long currencyAmount, long itemId, String itemName,
                   int itemQty, String createdAt, String expiresAt, long remainingSeconds, boolean claimed, RankingTitle rankingTitle) {}
    record Item(long itemId, String name, int quantity) {}

    // Only auction refunds can live forever. Older mail without a stored deadline uses the original 30 days.
    static final String DEADLINE = """
            CASE WHEN m.type NOT IN ('AUCTION_REFUND','AUCTION_WON') THEN COALESCE(m.expires_at, m.created_at + INTERVAL 30 DAY) END
            """;
    static final String EXCLUDE_WEEKLY = " AND m.source_type NOT IN ('WEEKLY_FANS','WEEKLY_CHART')";
    static final String VALID = """
            (m.currency_amount > 0 OR m.item_id IS NOT NULL OR (m.type='AUCTION_WON' AND m.source_type='AUCTION_LOT'))
            AND (m.type <> 'AUCTION_REFUND' OR (m.source_type = 'BID' AND m.item_id IS NULL))
            """;
    static final String VISIBLE = VALID + " AND (m.type IN ('AUCTION_REFUND','AUCTION_WON') OR " + DEADLINE + " > ?)";
    private static final String MESSAGES = """
            SELECT m.id, m.type, m.title, m.currency_amount, m.item_id, i.name AS item_name, i.code AS item_code,
                   m.item_qty, m.created_at, %s AS deadline, a.name AS artist_name,
                   r.week_start,r.chart_rank,r.title_code,r.title_name
            FROM mail m LEFT JOIN item i ON i.id = m.item_id
            LEFT JOIN weekly_chart_reward r ON m.source_type='WEEKLY_FANS' AND m.source_id=r.id
                 AND m.agency_id=r.agency_id
            LEFT JOIN bid b ON m.type = 'AUCTION_REFUND' AND b.id = m.source_id AND b.agency_id = m.agency_id
            LEFT JOIN auction_lot l ON l.id = b.lot_id OR (m.type='AUCTION_WON' AND m.source_type='AUCTION_LOT' AND l.id=m.source_id AND l.winner_agency_id=m.agency_id) LEFT JOIN artist a ON a.id = l.artist_id
            WHERE m.agency_id = ? AND %s
            """.formatted(DEADLINE, VISIBLE);

    private final String sourceFilter;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final WalletService wallet;
    private final DateTimeFormatter dates;

    JdbcMailbox(JdbcClient jdbc, GameClock clock, GameConfig config, WalletService wallet, com.musictycoon.market.WeeklyCompetition competition) {
        sourceFilter=competition.enabled()?"":JdbcMailbox.EXCLUDE_WEEKLY;
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.wallet = wallet;
        this.dates = DateTimeFormatter.ofPattern("MM.dd HH:mm").withZone(clock.zone());
    }

    @Override
    public void send(long agencyId, MailType type, long amount, String sourceType, long sourceId) {
        if (amount <= 0) throw new IllegalArgumentException("우편 지급액은 양수여야 합니다.");
        if (sourceType == null || sourceType.isBlank()) throw new IllegalArgumentException("우편 출처가 필요합니다.");

        String title = switch (type) {
            case AUCTION_REFUND -> "경매 입찰금 반환";
            case ADMIN_GRANT -> "운영자 지급";
            case REWARD -> switch (sourceType) {
                case "WEEKLY_CHART" -> "주간 음원 차트 보상";
                case "WEEKLY_FANS" -> "주간 팬 랭킹 보상";
                default -> "보상";
            };
        };
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        Timestamp expires = type == MailType.AUCTION_REFUND ? null
                : Timestamp.from(now.plus(config.getInt("mail.expire.days"), ChronoUnit.DAYS));

        // uq_mail_source prevents a retry from replacing the recipient, amount, expiry or claim state.
        jdbc.sql("""
                        INSERT INTO mail (agency_id, type, title, currency_amount, source_type, source_id, created_at, expires_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE id = id
                        """)
                .params(agencyId, type.name(), title, amount, sourceType, sourceId, Timestamp.from(now), expires)
                .update();
    }

    @Override
    public void sendItemRewards(List<ItemReward> rewards) {
        if (rewards.isEmpty()) return;
        Timestamp now = Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS));
        Timestamp expires = Timestamp.from(now.toInstant().plus(config.getInt("mail.expire.days"),ChronoUnit.DAYS));
        List<Object> params = new ArrayList<>();
        for (ItemReward reward : rewards) {
            if (reward.itemId()<=0 || reward.quantity()<=0 || reward.sourceType()==null || reward.sourceType().isBlank())
                throw new IllegalArgumentException("Invalid item reward");
            params.addAll(List.of(reward.agencyId(),reward.title(),reward.itemId(),reward.quantity(),
                    reward.sourceType(),reward.sourceId(),now,expires));
        }
        String values = String.join(",",java.util.Collections.nCopies(rewards.size(), "(?,'REWARD',?,?,?,?,?,?,?)"));
        jdbc.sql("""
                INSERT INTO mail(agency_id,type,title,item_id,item_qty,source_type,source_id,created_at,expires_at)
                VALUES
                """+values+" ON DUPLICATE KEY UPDATE id=id").params(params).update();
    }

    @Override
    public long countUnclaimed(long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM mail m WHERE m.agency_id = ? AND m.claimed_at IS NULL AND " + VISIBLE + sourceFilter)
                .params(agencyId, Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)))
                .query(Long.class).single();
    }

    @Transactional(readOnly = true)
    public Board board(long agencyId, int claimedCount) {
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        var mails = new ArrayList<>(messages(agencyId, now, false));
        int unclaimed = mails.size();
        mails.addAll(messages(agencyId, now, true));
        List<Item> inventory = jdbc.sql("""
                        SELECT i.id, i.code, i.name, v.quantity FROM item_inventory v JOIN item i ON i.id = v.item_id
                        WHERE v.agency_id = ? AND v.quantity > 0 ORDER BY i.id
                        """).param(agencyId).query((r, n) -> new Item(r.getLong(1),
                        ItemNames.display(r.getString(2), r.getString(3)), r.getInt(4))).list();
        return new Board(wallet.balance(agencyId), unclaimed, claimedCount, mails, inventory);
    }

    private List<Message> messages(long agencyId, Instant now, boolean claimed) {
        String order = claimed ? " AND m.claimed_at IS NOT NULL AND m.archived_at IS NULL ORDER BY m.claimed_at DESC, m.id DESC LIMIT 30"
                : " AND m.claimed_at IS NULL ORDER BY m.created_at DESC, m.id DESC";
        return jdbc.sql(MESSAGES + sourceFilter + order).params(agencyId, Timestamp.from(now)).query((r, n) -> {
            Timestamp deadline = r.getTimestamp("deadline");
            String artist = r.getString("artist_name");
            String title = r.getString("title") + (artist == null ? "" : " · " + artist);
            String item = ItemNames.display(r.getString("item_code"), r.getString("item_name"));
            if (item != null && title.strip().equals("운영자 지급 ·")) title = "운영자 지급 · " + item;
            LocalDate week = r.getObject("week_start",LocalDate.class);
            RankingTitle rankingTitle = r.getString("title_code")==null ? null : new RankingTitle(
                    r.getString("title_code"),r.getString("title_name"),r.getInt("chart_rank"),
                    week.plusWeeks(1).atStartOfDay(clock.zone()).toInstant(),
                    week.plusWeeks(2).atStartOfDay(clock.zone()).toInstant());
            return new Message(r.getLong("id"), r.getString("type"), title, r.getLong("currency_amount"),
                    r.getLong("item_id"), item == null ? "" : item, r.getInt("item_qty"),
                    dates.format(r.getTimestamp("created_at").toInstant()),
                    deadline == null ? "" : dates.format(deadline.toInstant()),
                    deadline == null ? -1 : deadline.toInstant().getEpochSecond() - now.getEpochSecond(), claimed, rankingTitle);
        }).list();
    }

    // Retain claimed rows for source deduplication and transaction history.
    @Transactional
    public void archiveClaimed(long agencyId) {
        jdbc.sql("UPDATE mail m SET archived_at = ? WHERE m.agency_id = ? AND m.claimed_at IS NOT NULL AND m.archived_at IS NULL" + sourceFilter)
                .params(Timestamp.from(clock.now()), agencyId).update();
    }
}
