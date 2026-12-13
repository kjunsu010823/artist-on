package com.musictycoon.mail;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

@Service
class JdbcMailbox implements MailService, MailQuery {
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;

    JdbcMailbox(JdbcClient jdbc, GameClock clock, GameConfig config) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
    }

    @Override
    public void send(long agencyId, MailType type, long amount, String sourceType, long sourceId) {
        if (amount <= 0) throw new IllegalArgumentException("우편 지급액은 양수여야 합니다.");
        if (sourceType == null || sourceType.isBlank()) throw new IllegalArgumentException("우편 출처가 필요합니다.");

        String title = switch (type) {
            case AUCTION_REFUND -> "경매 입찰금 반환";
            case ADMIN_GRANT -> "운영자 지급";
            case REWARD -> "보상";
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
    public long countUnclaimed(long agencyId) {
        return jdbc.sql("""
                        SELECT COUNT(*) FROM mail WHERE agency_id = ? AND claimed_at IS NULL
                        AND (expires_at IS NULL OR expires_at > ?)
                        """)
                .params(agencyId, Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)))
                .query(Long.class).single();
    }
}
