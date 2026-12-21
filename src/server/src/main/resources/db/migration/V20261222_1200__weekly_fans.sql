-- Freeze the first complete competition week at deployment (Monday, KST).
CREATE TABLE fan_policy (
    id TINYINT PRIMARY KEY CHECK (id=1),
    first_week DATE NOT NULL
) ENGINE=InnoDB;
INSERT INTO fan_policy
SELECT 1, DATE_ADD(d, INTERVAL (7-WEEKDAY(d)) DAY)
FROM (SELECT DATE(UTC_TIMESTAMP() + INTERVAL 9 HOUR) d) calendar;

CREATE TABLE encore_ticket (
    release_id BIGINT PRIMARY KEY,
    agency_id BIGINT NOT NULL,
    fan_award INT NOT NULL CHECK (fan_award>0),
    completed_at TIMESTAMP NULL,
    KEY ix_pending_encore (agency_id,completed_at,release_id),
    FOREIGN KEY (release_id,agency_id) REFERENCES `release`(id,agency_id)
) ENGINE=InnoDB;

CREATE TABLE fan_event (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    agency_id BIGINT NOT NULL,
    source_type VARCHAR(32) NOT NULL,
    source_id BIGINT NOT NULL,
    delta INT NOT NULL CHECK (delta<>0),
    occurred_at TIMESTAMP NOT NULL,
    UNIQUE KEY uq_fan_source (agency_id,source_type,source_id),
    KEY ix_fan_closed (occurred_at,agency_id,delta),
    KEY ix_fan_agency (agency_id,occurred_at,delta),
    FOREIGN KEY (agency_id) REFERENCES agency(id)
) ENGINE=InnoDB;

CREATE TABLE fan_week (
    week_start DATE PRIMARY KEY,
    closed BOOLEAN NOT NULL DEFAULT FALSE
) ENGINE=InnoDB;

CREATE TABLE fan_ranking (
    week_start DATE NOT NULL,
    agency_id BIGINT NOT NULL,
    net_fans BIGINT NOT NULL CHECK (net_fans>0),
    position_no INT NOT NULL CHECK (position_no>0),
    PRIMARY KEY (week_start,agency_id),
    KEY ix_fan_rank (week_start,position_no,agency_id),
    FOREIGN KEY (week_start) REFERENCES fan_week(week_start),
    FOREIGN KEY (agency_id) REFERENCES agency(id)
) ENGINE=InnoDB;

ALTER TABLE weekly_chart_reward
    ADD COLUMN reward_source VARCHAR(32) NOT NULL DEFAULT 'WEEKLY_CHART';
