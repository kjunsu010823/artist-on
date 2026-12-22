ALTER TABLE auction_round ADD COLUMN budget_required BOOLEAN NOT NULL DEFAULT FALSE;
UPDATE auction_round SET budget_required = TRUE WHERE status = 'SCHEDULED';
ALTER TABLE auction_round ALTER COLUMN budget_required SET DEFAULT TRUE;
ALTER TABLE auction_lot ADD INDEX idx_auction_lot_round (round_id);
ALTER TABLE auction_lot DROP INDEX uq_auction_lot_round_winner;
CREATE TABLE auction_budget (
  round_id BIGINT NOT NULL,
  agency_id BIGINT NOT NULL,
  initial_amount BIGINT NOT NULL,
  available_amount BIGINT NOT NULL,
  returned_amount BIGINT NULL,
  studio_owner VARCHAR(64) NULL,
  PRIMARY KEY (round_id, agency_id),
  FOREIGN KEY (round_id) REFERENCES auction_round(id),
  FOREIGN KEY (agency_id) REFERENCES agency(id),
  CHECK (initial_amount > 0 AND available_amount >= 0 AND available_amount <= initial_amount),
  CHECK (returned_amount IS NULL OR returned_amount >= 0)
);
ALTER TABLE mail DROP CHECK ck_mail_type,
  ADD CONSTRAINT ck_mail_type CHECK (type IN ('AUCTION_REFUND','ADMIN_GRANT','REWARD','AUCTION_WON'));
