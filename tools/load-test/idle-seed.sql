-- Only the newly restored, isolated synthetic test DB, after a 50-VU warmup.
SET time_zone='+00:00';
INSERT INTO agency_settlement (agency_id,artist_id,settled_through,work_ticks,rest_ticks,support_ticks,bill_carry)
SELECT a.id, MIN(r.id), UTC_TIMESTAMP(),25,0,2880,0 FROM agency a
JOIN artist r ON r.owner_agency_id=a.id AND r.status='IDLE'
WHERE (a.tutorial_done_at IS NOT NULL OR a.tutorial_skipped_at IS NOT NULL)
AND NOT EXISTS(SELECT 1 FROM agency_settlement z WHERE z.agency_id=a.id) GROUP BY a.id;
-- Deterministic age bins, independent of player actions and all multiples of 30s.
UPDATE agency_settlement SET settled_through = TIMESTAMPADD(SECOND,
 CASE WHEN MOD(FLOOR(agency_id/10),10)=0 THEN -2678400
      WHEN MOD(FLOOR(agency_id/10),10)<3 THEN -21600 ELSE -300 END,UTC_TIMESTAMP());
SELECT COUNT(*) contracts, SUM(TIMESTAMPDIFF(SECOND,settled_through,UTC_TIMESTAMP())>=2678400) long_returns,
(SELECT COUNT(*) FROM settlement_history) history_before,(SELECT COUNT(*) FROM currency_ledger) ledger_before
FROM agency_settlement;