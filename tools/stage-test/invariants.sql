-- Ledger invariants (deploy-cicd 8, ADR-022 8, T-L9, T-L5-3). One row per check: (check_name, violations).
-- Any violation > 0 fails the test or migration rehearsal and freezes deploys in operation (S2).
-- Money only moves through WalletService (earn/spend), which updates agency.currency and appends currency_ledger
-- in one transaction, so the checks below hold for every agency that was created by the game.
-- Read-only: safe on a live database (plain SELECTs, no locks beyond a consistent read).

-- 1. Wallet = ledger: the balance equals the sum of its ledger rows.
SELECT 'wallet_equals_ledger_sum' AS check_name, COUNT(*) AS violations
FROM agency a
LEFT JOIN (SELECT agency_id, SUM(delta) total FROM currency_ledger GROUP BY agency_id) l ON l.agency_id = a.id
WHERE a.currency <> COALESCE(l.total, 0)

UNION ALL
-- 2. The newest ledger row's balance_after is the current balance (catches rows written out of order).
SELECT 'last_balance_after_is_balance', COUNT(*)
FROM agency a
JOIN (SELECT agency_id, MAX(id) last_id FROM currency_ledger GROUP BY agency_id) m ON m.agency_id = a.id
JOIN currency_ledger l ON l.id = m.last_id
WHERE l.balance_after <> a.currency

UNION ALL
-- 3. One-shot money events happen at most once per source (completion -> one reward, claim -> one payout ...).
SELECT 'one_shot_event_once', COUNT(*)
FROM (SELECT reason, ref_type, ref_id FROM currency_ledger
      WHERE reason IN ('GIG_PAY', 'MAIL_CLAIM', 'RELEASE_REVENUE', 'PRODUCTION_COST', 'PRODUCTION_REFUND',
                       'TRAINING_COST', 'RECRUIT_COST', 'START_FUNDS', 'ADMIN_REVOKE')
      GROUP BY reason, ref_type, ref_id HAVING COUNT(*) > 1) d

UNION ALL
-- 4. A paid gig has exactly one GIG_PAY of its pay; an unpaid one has none.
SELECT 'gig_paid_once', COUNT(*)
FROM gig_assignment g
LEFT JOIN (SELECT ref_id, COUNT(*) n, SUM(delta) s FROM currency_ledger
           WHERE reason = 'GIG_PAY' AND ref_type = 'gig_assignment' GROUP BY ref_id) p ON p.ref_id = g.id
WHERE (g.paid_at IS NOT NULL AND g.pay > 0 AND (p.n IS NULL OR p.n <> 1 OR p.s <> g.pay))
   OR (g.paid_at IS NULL AND p.n IS NOT NULL)

UNION ALL
-- 5. A claimed mail with money paid exactly its amount once; an unclaimed one paid nothing.
SELECT 'mail_claimed_once', COUNT(*)
FROM mail m
LEFT JOIN (SELECT ref_id, COUNT(*) n, SUM(delta) s FROM currency_ledger
           WHERE reason = 'MAIL_CLAIM' AND ref_type = 'mail' GROUP BY ref_id) p ON p.ref_id = m.id
WHERE (m.claimed_at IS NOT NULL AND m.currency_amount > 0 AND (p.n IS NULL OR p.n <> 1 OR p.s <> m.currency_amount))
   OR (m.claimed_at IS NULL AND p.n IS NOT NULL)

UNION ALL
-- 6. What a bid holds in the ledger is its amount (a raise holds only the difference, D-35).
SELECT 'bid_hold_equals_amount', COUNT(*)
FROM bid b
LEFT JOIN (SELECT ref_id, -SUM(delta) held FROM currency_ledger
           WHERE reason = 'BID_HOLD' AND ref_type = 'bid' GROUP BY ref_id) h ON h.ref_id = b.id
WHERE COALESCE(h.held, 0) <> b.amount

UNION ALL
-- 7. An outbid bid gets back exactly what it held, in one refund mail; a top or won bid gets none.
SELECT 'outbid_refunded_once', COUNT(*)
FROM bid b
LEFT JOIN mail r ON r.type = 'AUCTION_REFUND' AND r.source_type = 'BID' AND r.source_id = b.id
WHERE (b.status = 'OUTBID' AND (r.id IS NULL OR r.currency_amount <> b.amount OR r.agency_id <> b.agency_id))
   OR (b.status <> 'OUTBID' AND r.id IS NOT NULL)

UNION ALL
-- 8. A sold lot is settled once: exactly one WON bid, from the winner, at the final price.
SELECT 'sold_lot_settled_once', COUNT(*)
FROM auction_lot l
LEFT JOIN (SELECT lot_id, COUNT(*) n, MAX(agency_id) agency, MAX(amount) amount FROM bid
           WHERE status = 'WON' GROUP BY lot_id) w ON w.lot_id = l.id
WHERE (l.status = 'SOLD' AND (w.n IS NULL OR w.n <> 1 OR w.agency <> l.winner_agency_id OR w.amount <> l.current_price))
   OR (l.status <> 'SOLD' AND w.n IS NOT NULL)

UNION ALL
-- 9. No artist works two jobs at once (ArtistLock gives one job at a time; the per-table unique keys only see
--    their own table, so a training and a gig together would slip past them).
SELECT 'artist_busy_once', COUNT(*)
FROM (SELECT artist_id FROM (SELECT artist_id FROM training WHERE status = 'IN_PROGRESS'
                             UNION ALL SELECT artist_id FROM gig_assignment WHERE status = 'IN_PROGRESS') busy
      GROUP BY artist_id HAVING COUNT(*) > 1) twice;
