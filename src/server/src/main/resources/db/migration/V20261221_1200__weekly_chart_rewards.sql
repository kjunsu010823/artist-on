CREATE TABLE weekly_reward_period (
    week_start DATE PRIMARY KEY,
    completed_at TIMESTAMP NULL
) ENGINE=InnoDB;

CREATE TABLE weekly_chart_reward (
    id BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
    week_start DATE NOT NULL,
    agency_id BIGINT NOT NULL,
    chart_rank INT NOT NULL,
    amount BIGINT NOT NULL,
    sent_at TIMESTAMP NULL,
    UNIQUE KEY uq_weekly_reward_agency (week_start, agency_id),
    KEY ix_weekly_reward_pending (week_start, sent_at, id),
    CONSTRAINT fk_weekly_reward_period FOREIGN KEY (week_start) REFERENCES weekly_reward_period(week_start),
    CONSTRAINT fk_weekly_reward_agency FOREIGN KEY (agency_id) REFERENCES agency(id),
    CONSTRAINT ck_weekly_reward_rank CHECK (chart_rank BETWEEN 1 AND 50),
    CONSTRAINT ck_weekly_reward_amount CHECK (amount > 0)
) ENGINE=InnoDB;

INSERT INTO game_config (`key`, `value`) VALUES
    ('market.reward.first', '1000'),
    ('market.reward.top3', '600'),
    ('market.reward.top10', '300'),
    ('market.reward.top50', '100');
