package com.musictycoon.mail;

import java.sql.Timestamp;
import java.time.temporal.ChronoUnit;
import java.util.List;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.RowMapper;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-007. The mailbox, claim-all and the auction shortcut share one lock order and one payout path. */
@Service
public class MailClaims {
    private record Attachment(long id, long currency, long itemId, int qty, Timestamp deadline, boolean claimed, String type, long sourceId) {}

    private static final String SELECT = """
            SELECT m.id, m.currency_amount, m.item_id, m.item_qty, %s, m.claimed_at IS NOT NULL, m.type, m.source_id
            FROM mail m WHERE m.agency_id = ? AND
            """.formatted(JdbcMailbox.DEADLINE);
    private static final RowMapper<Attachment> ATTACHMENT = (r, n) -> new Attachment(
            r.getLong(1), r.getLong(2), r.getLong(3), r.getInt(4), r.getTimestamp(5), r.getBoolean(6),r.getString(7),r.getLong(8));

    private final String sourceFilter;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final WalletService wallet;

    MailClaims(JdbcClient jdbc, GameClock clock, WalletService wallet, com.musictycoon.market.WeeklyCompetition competition) {
        sourceFilter=competition.enabled()?"":JdbcMailbox.EXCLUDE_WEEKLY;
        this.jdbc = jdbc;
        this.clock = clock;
        this.wallet = wallet;
    }

    @Transactional
    public void claim(long agency, long mailId) {
        claimOne(agency, mailId, false);
    }

    @Transactional
    public void claimRefund(long agency, long mailId) {
        claimOne(agency, mailId, true);
    }

    private void claimOne(long agency, long mailId, boolean refundOnly) {
        long balance = lockAgency(agency);
        String filter = refundOnly ? " AND m.type = 'AUCTION_REFUND'" : "";
        Attachment mail = jdbc.sql(SELECT + JdbcMailbox.VALID + sourceFilter + " AND m.id = ?" + filter + " FOR UPDATE")
                .params(agency, mailId).query(ATTACHMENT).optional()
                .orElseThrow(() -> refundOnly
                        ? new ApiException(HttpStatus.NOT_FOUND, "REFUND_NOT_FOUND", "반환 우편을 찾을 수 없어요.")
                        : new ApiException(HttpStatus.NOT_FOUND, "MAIL_NOT_FOUND", "우편을 찾을 수 없어요."));
        if (mail.claimed()) throw refundOnly
                ? new ApiException(HttpStatus.CONFLICT, "REFUND_CLAIMED", "이미 받은 반환금이에요.")
                : new ApiException(HttpStatus.CONFLICT, "MAIL_CLAIMED", "이미 받은 우편이에요.");
        Timestamp now = now();
        if (mail.deadline() != null && !mail.deadline().after(now))
            throw new ApiException(HttpStatus.CONFLICT, "MAIL_EXPIRED", "수령 기한이 지난 우편이에요.");
        pay(agency, balance, mail, now);
    }

    @Transactional
    public int claimAll(long agency) {
        long balance = lockAgency(agency);
        // Use one server timestamp after the agency lock. No other claim can split this batch.
        Timestamp now = now();
        List<Attachment> pending = jdbc.sql(SELECT + JdbcMailbox.VISIBLE + sourceFilter
                        + " AND m.claimed_at IS NULL ORDER BY m.id FOR UPDATE")
                .params(agency, now).query(ATTACHMENT).list();
        for (Attachment mail : pending) balance = pay(agency, balance, mail, now);
        return pending.size();
    }

    private long pay(long agency, long balance, Attachment mail, Timestamp now) {
        if (mail.currency() > Long.MAX_VALUE - balance) throw overflow();
        if (mail.itemId() != 0) {
            // Operator grants and revocations also take the agency lock before changing inventory.
            int held = jdbc.sql("SELECT quantity FROM item_inventory WHERE agency_id = ? AND item_id = ?")
                    .params(agency, mail.itemId()).query(Integer.class).optional().orElse(0);
            if (mail.qty() > Integer.MAX_VALUE - held) throw overflow();
            jdbc.sql("""
                            INSERT INTO item_inventory (agency_id, item_id, quantity) VALUES (?, ?, ?)
                            ON DUPLICATE KEY UPDATE quantity = quantity + ?
                            """).params(agency, mail.itemId(), mail.qty(), mail.qty()).update();
        }
        if(mail.type().equals("AUCTION_WON")) {
            long artist=jdbc.sql("SELECT artist_id FROM auction_lot WHERE id=? AND winner_agency_id=? AND status='SOLD'")
                    .params(mail.sourceId(),agency).query(Long.class).single();
            if(jdbc.sql("UPDATE artist SET owner_agency_id=? WHERE id=? AND owner_agency_id IS NULL AND status='IDLE'")
                    .params(agency,artist).update()!=1)throw new IllegalStateException("Award already assigned");
        }
        jdbc.sql("UPDATE mail SET claimed_at = ? WHERE id = ?").params(now, mail.id()).update();
        return mail.currency() == 0 ? balance
                : wallet.earn(agency, mail.currency(), "MAIL_CLAIM", new WalletService.Ref("mail", mail.id()));
    }

    private long lockAgency(long agency) {
        return jdbc.sql("SELECT currency FROM agency WHERE id = ? FOR UPDATE")
                .param(agency).query(Long.class).single();
    }

    private Timestamp now() {
        return Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS));
    }

    private static ApiException overflow() {
        return new ApiException(HttpStatus.CONFLICT, "MAIL_OVERFLOW", "재화 또는 아이템 보유 한도를 초과해 받을 수 없어요.");
    }
}
