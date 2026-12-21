-- Studio only unlocks a catalog track once. Retain the release even after its show.
CREATE TABLE studio_release (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    agency_id BIGINT NOT NULL,
    event_key CHAR(32) CHARACTER SET ascii NOT NULL UNIQUE,
    track_no TINYINT NOT NULL CHECK (track_no BETWEEN 1 AND 6),
    genre_id BIGINT NOT NULL,
    snapshot VARCHAR(12) NOT NULL,
    fan_award INT NOT NULL CHECK (fan_award BETWEEN 60 AND 84),
    released_at TIMESTAMP NOT NULL,
    performed_at TIMESTAMP NULL,
    UNIQUE KEY uq_studio_unlock (agency_id,track_no),
    KEY ix_studio_week (released_at,agency_id,genre_id),
    FOREIGN KEY (agency_id) REFERENCES agency(id),
    FOREIGN KEY (genre_id) REFERENCES genre(id)
) ENGINE=InnoDB;
