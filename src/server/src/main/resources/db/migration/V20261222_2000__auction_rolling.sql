-- Rolling rounds begin with 20 seconds per candidate and reset on each accepted bid.
-- Preserve the published conditions on rounds already open or settled.
ALTER TABLE auction_round ADD COLUMN rolling_mode BOOLEAN NOT NULL DEFAULT FALSE;
ALTER TABLE auction_round DROP CHECK ck_auction_round_extend, DROP CHECK ck_auction_round_duration;
ALTER TABLE auction_round MODIFY extend_count INT NOT NULL DEFAULT 0;
ALTER TABLE auction_round ADD CONSTRAINT ck_auction_round_extend CHECK (extend_count >= 0 AND (rolling_mode OR extend_count <= 5)),
  ADD CONSTRAINT ck_auction_round_duration CHECK (
    (rolling_mode AND closes_at >= opens_at) OR
    (NOT rolling_mode AND TIMESTAMPDIFF(SECOND, opens_at, closes_at) = 600 + 30 * extend_count)
  );
UPDATE auction_round SET rolling_mode=TRUE, first_closes_at=TIMESTAMPADD(SECOND,20,opens_at),
    closes_at=TIMESTAMPADD(SECOND,40,opens_at),extend_count=0
WHERE status='SCHEDULED';
ALTER TABLE auction_round ALTER COLUMN rolling_mode SET DEFAULT TRUE;
