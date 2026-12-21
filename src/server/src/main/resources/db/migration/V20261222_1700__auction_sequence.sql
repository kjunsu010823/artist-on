-- Existing live rounds retain their original terms. Stage two uses closes_at.
ALTER TABLE auction_round ADD COLUMN first_closes_at TIMESTAMP NULL DEFAULT NULL;
UPDATE auction_round r
SET first_closes_at = TIMESTAMPADD(SECOND, 300, r.opens_at)
WHERE r.status = 'SCHEDULED' AND (SELECT COUNT(*) FROM auction_lot l WHERE l.round_id = r.id) = 2;
