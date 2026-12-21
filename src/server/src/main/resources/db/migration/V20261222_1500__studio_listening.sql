CREATE TABLE studio_listener (
    agency_id BIGINT NOT NULL,
    source_key CHAR(32) CHARACTER SET ascii NOT NULL,
    ballad BIGINT NOT NULL,
    rnb BIGINT NOT NULL,
    PRIMARY KEY (agency_id,source_key),
    FOREIGN KEY (agency_id) REFERENCES agency(id)
) ENGINE=InnoDB;

CREATE TABLE studio_listening (
    week_start DATE NOT NULL,
    agency_id BIGINT NOT NULL,
    ballad INT NOT NULL,
    rnb INT NOT NULL,
    CHECK (ballad >= 0 AND rnb >= 0 AND ballad + rnb <= 604800),
    PRIMARY KEY (week_start,agency_id),
    FOREIGN KEY (agency_id) REFERENCES agency(id)
) ENGINE=InnoDB;

CREATE INDEX ix_studio_show ON studio_release(performed_at,agency_id,genre_id);
CREATE INDEX ix_encore_show ON encore_ticket(completed_at,agency_id,release_id);
