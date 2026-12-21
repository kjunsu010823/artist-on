package com.musictycoon.wallet;

import java.util.NoSuchElementException;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.transaction.support.TransactionSynchronizationManager;

/**
 * Conditional UPDATE so two requests can never take the same money: the row lock from the UPDATE also makes the
 * balance read that follows it exact. agency.version is left alone; it belongs to the agency feature.
 */
@Service
class JdbcWalletService implements WalletService {
    private final IdleSettlement idle;
    private final JdbcClient jdbc;

    JdbcWalletService(IdleSettlement idle, JdbcClient jdbc) {
        this.idle = idle;
        this.jdbc = jdbc;
    }

    @Override
    @Transactional
    public long spend(long agencyId, long amount, String reason, Ref ref) {
        check(amount, reason);
        idle.settle(agencyId);
        int changed = jdbc.sql("UPDATE agency SET currency = currency - ? WHERE id = ? AND currency >= ?")
                .params(amount, agencyId, amount)
                .update();
        if (changed == 0) {
            stored(agencyId); // throws when the agency does not exist
            throw new InsufficientCurrencyException();
        }
        return record(agencyId, -amount, reason, ref);
    }

    @Override
    @Transactional
    public long earn(long agencyId, long amount, String reason, Ref ref) {
        check(amount, reason);
        idle.settle(agencyId);
        int changed = jdbc.sql("UPDATE agency SET currency = currency + ? WHERE id = ?")
                .params(amount, agencyId)
                .update();
        if (changed == 0) throw new NoSuchElementException("No agency " + agencyId);
        return record(agencyId, amount, reason, ref);
    }

    @Override
    public long balance(long agencyId) {
        if (TransactionSynchronizationManager.isCurrentTransactionReadOnly())
            return idle.preview(agencyId, stored(agencyId));
        if (TransactionSynchronizationManager.isActualTransactionActive()) idle.settle(agencyId);
        return stored(agencyId);
    }

    private long stored(long agencyId) {
        return jdbc.sql("SELECT currency FROM agency WHERE id = ?")
                .param(agencyId)
                .query(Long.class)
                .optional()
                .orElseThrow(() -> new NoSuchElementException("No agency " + agencyId));
    }

    private long record(long agencyId, long delta, String reason, Ref ref) {
        long balance = stored(agencyId);
        jdbc.sql("""
                        INSERT INTO currency_ledger (agency_id, delta, balance_after, reason, ref_type, ref_id)
                        VALUES (?, ?, ?, ?, ?, ?)
                        """)
                .params(agencyId, delta, balance, reason, ref == null ? null : ref.type(), ref == null ? null : ref.id())
                .update();
        return balance;
    }

    private static void check(long amount, String reason) {
        if (amount <= 0) throw new IllegalArgumentException("amount must be positive: " + amount);
        if (reason == null || reason.isBlank() || reason.length() > 64) {
            throw new IllegalArgumentException("reason must be 1~64 characters");
        }
    }
}
