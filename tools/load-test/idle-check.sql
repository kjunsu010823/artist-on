SELECT COUNT(*) AS periods, COUNT(DISTINCT agency_id) AS settled, SUM(applied_ticks) AS ticks,
 SUM(skipped_ticks>0) AS capped, SUM(earned) AS earned,SUM(paid) AS paid,
 (SELECT COUNT(*) FROM training WHERE status='IN_PROGRESS') AS trainings,
 (SELECT COUNT(*) FROM gig_assignment WHERE status='IN_PROGRESS') AS gigs,
 (SELECT SUM(currency) FROM agency) AS gold,
 (SELECT COUNT(*) FROM currency_ledger WHERE id>=292109 AND reason='TRAINING_COST' AND delta=-50) AS expenses
FROM settlement_history;
SELECT COUNT(*) posting_errors FROM (
 SELECT h.agency_id,h.through_epoch, h.earned, h.paid, SUM(IF(l.reason='IDLE_WORK',l.delta,0)) inc,
     SUM(IF(l.reason='IDLE_BILL',-l.delta,0)) cost, COUNT(l.id) n
 FROM settlement_history h LEFT JOIN currency_ledger l ON l.agency_id=h.agency_id AND l.ref_type='settlement_history'
 AND l.ref_id=h.through_epoch GROUP BY h.agency_id,h.through_epoch
 HAVING inc<>h.earned OR cost<>h.paid OR n<>((h.earned>0)+(h.paid>0))
) t;
SELECT COUNT(*) gaps FROM (
 SELECT agency_id, from_epoch, LAG(through_epoch) OVER (PARTITION BY agency_id ORDER BY through_epoch) AS prev FROM settlement_history
) t WHERE prev IS NOT NULL AND from_epoch<>prev;
SELECT COUNT(*) stray FROM currency_ledger l LEFT JOIN settlement_history s ON l.agency_id=s.agency_id AND l.ref_id=s.through_epoch
WHERE l.reason IN ('IDLE_WORK','IDLE_BILL') AND s.agency_id IS NULL;