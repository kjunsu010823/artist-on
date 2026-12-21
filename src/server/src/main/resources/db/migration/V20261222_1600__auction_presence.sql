CREATE TABLE auction_presence (
    round_id BIGINT NOT NULL,
    agency_id BIGINT NOT NULL,
    last_seen TIMESTAMP(3) NOT NULL,
    PRIMARY KEY (round_id, agency_id),
    KEY idx_auction_presence_active (round_id, last_seen),
    FOREIGN KEY (round_id) REFERENCES auction_round(id) ON DELETE CASCADE,
    FOREIGN KEY (agency_id) REFERENCES agency(id) ON DELETE CASCADE
) ENGINE=InnoDB;
