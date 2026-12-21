-- Periods use the game calendar (Asia/Seoul); release timestamps remain UTC.
CREATE TABLE market_snapshot (
    kind VARCHAR(16) NOT NULL,
    period_start DATE NOT NULL,
    completed_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (kind, period_start),
    CONSTRAINT ck_market_snapshot_kind CHECK (kind IN ('DAILY', 'WEEKLY'))
) ENGINE=InnoDB;

CREATE TABLE trend_daily (
    trend_date DATE NOT NULL,
    genre_id BIGINT NOT NULL,
    release_count BIGINT NOT NULL,
    revenue DECIMAL(38,0) NOT NULL,
    share_bps INT NOT NULL,
    previous_share_bps INT NOT NULL,
    PRIMARY KEY (trend_date, genre_id),
    CONSTRAINT fk_trend_genre FOREIGN KEY (genre_id) REFERENCES genre(id),
    CONSTRAINT ck_trend_share CHECK (share_bps BETWEEN 0 AND 10000 AND previous_share_bps BETWEEN 0 AND 10000)
) ENGINE=InnoDB;
