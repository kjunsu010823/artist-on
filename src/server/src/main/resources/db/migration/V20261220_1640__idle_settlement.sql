-- No backfill. The first eligible event establishes time zero at server time.
CREATE TABLE agency_settlement (
    agency_id BIGINT PRIMARY KEY,
    artist_id BIGINT NOT NULL UNIQUE,
    settled_through DATETIME NOT NULL,
    work_ticks INT NOT NULL,
    rest_ticks INT NOT NULL,
    support_ticks INT NOT NULL,
    bill_carry INT NOT NULL,
    rule_version INT NOT NULL DEFAULT 1,
    FOREIGN KEY (agency_id) REFERENCES agency(id),
    FOREIGN KEY (artist_id) REFERENCES artist(id),
    CHECK (work_ticks BETWEEN 0 AND 149 AND rest_ticks BETWEEN 0 AND 8 AND (rest_ticks=0 OR work_ticks=0)),
    CHECK (support_ticks BETWEEN 0 AND 2880 AND bill_carry BETWEEN 0 AND 2879),
    CHECK (rule_version=1)
);

-- The ledger reference is (agency_id, 'settlement_history', through_epoch).
CREATE TABLE settlement_history (
    agency_id BIGINT NOT NULL,
    through_epoch BIGINT NOT NULL,
    from_epoch BIGINT NOT NULL,
    applied_ticks INT NOT NULL,
    skipped_ticks BIGINT NOT NULL,
    paused_ticks INT NOT NULL,
    earned BIGINT NOT NULL,
    paid BIGINT NOT NULL,
    rule_version INT NOT NULL DEFAULT 1,
    PRIMARY KEY (agency_id, through_epoch),
    UNIQUE KEY uq_idle_start (agency_id, from_epoch),
    FOREIGN KEY (agency_id) REFERENCES agency_settlement(agency_id),
    CHECK (applied_ticks BETWEEN 1 AND 86400 AND skipped_ticks >= 0),
    CHECK (through_epoch - from_epoch = 30 * (applied_ticks + skipped_ticks)),
    CHECK (paused_ticks BETWEEN 0 AND applied_ticks),
    CHECK (earned BETWEEN 0 AND (applied_ticks - paused_ticks) * 279 AND MOD(earned,279)=0),
    CHECK (paid BETWEEN 0 AND applied_ticks * 66 AND rule_version=1)
);
