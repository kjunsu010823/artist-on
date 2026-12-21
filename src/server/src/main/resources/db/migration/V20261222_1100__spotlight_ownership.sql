CREATE TABLE spotlight_ownership (
    agency_id BIGINT NOT NULL,
    track_id BIGINT NOT NULL,
    paid BIGINT NOT NULL CHECK (paid>0),
    purchased_at TIMESTAMP NOT NULL,
    PRIMARY KEY (agency_id,track_id),
    FOREIGN KEY (agency_id) REFERENCES agency(id),
    FOREIGN KEY (track_id) REFERENCES spotlight_track(id)
) ENGINE=InnoDB;
