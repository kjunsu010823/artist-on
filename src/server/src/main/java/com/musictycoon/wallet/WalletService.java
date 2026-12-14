package com.musictycoon.wallet;

/**
 * The only way to change agency.currency. Every change writes one currency_ledger row in the same transaction.
 * Call it inside your feature's transaction so the money and your own rows commit or roll back together.
 *
 * <pre>
 * wallet.spend(agencyId, cost, "RECRUIT_COST", new WalletService.Ref("recruit_candidate", candidateId));
 * </pre>
 *
 * Reasons in use: START_FUNDS, PRODUCTION_COST, PRODUCTION_REFUND, RELEASE_REVENUE, RECRUIT_COST, TRAINING_COST, FACILITY_UPGRADE, GIG_PAY,
 * BID_HOLD, MAIL_CLAIM, ADMIN_REVOKE. Add new ones here when a feature needs them.
 */
public interface WalletService {
    /** What caused the change, stored as currency_ledger.ref_type / ref_id. Usually the table name and row id. */
    record Ref(String type, long id) {}

    /**
     * Takes {@code amount} only if the balance covers it.
     *
     * @return the balance after the change
     * @throws InsufficientCurrencyException when the balance is short; nothing changes
     */
    long spend(long agencyId, long amount, String reason, Ref ref);

    /** @return the balance after the change */
    long earn(long agencyId, long amount, String reason, Ref ref);

    long balance(long agencyId);
}
