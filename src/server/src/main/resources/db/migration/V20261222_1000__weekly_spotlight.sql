-- Promotional recordings never participate in song unlocks or ending progress.
CREATE TABLE spotlight_track (
    id BIGINT AUTO_INCREMENT PRIMARY KEY,
    genre_id BIGINT NOT NULL,
    title VARCHAR(160) NOT NULL,
    asset_key VARCHAR(160) NOT NULL UNIQUE,
    price BIGINT NOT NULL CHECK (price > 0),
    active BOOLEAN NOT NULL DEFAULT FALSE,
    FOREIGN KEY (genre_id) REFERENCES genre(id),
    UNIQUE KEY uq_track_genre (id,genre_id)
) ENGINE=InnoDB;

CREATE TABLE weekly_spotlight (
    week_start DATE PRIMARY KEY,
    genre_id BIGINT NOT NULL,
    track_id BIGINT NOT NULL,
    draw_bps INT NOT NULL CHECK (draw_bps BETWEEN 0 AND 9999),
    created_at TIMESTAMP NOT NULL,
    KEY ix_track_week (track_id, week_start),
    FOREIGN KEY (track_id,genre_id) REFERENCES spotlight_track(id,genre_id)
) ENGINE=InnoDB;

CREATE TABLE spotlight_weight (
    week_start DATE NOT NULL,
    genre_id BIGINT NOT NULL,
    share_bps INT NOT NULL,
    weight_bps INT NOT NULL,
    PRIMARY KEY (week_start, genre_id),
    FOREIGN KEY (week_start) REFERENCES weekly_spotlight(week_start),
    FOREIGN KEY (genre_id) REFERENCES genre(id)
) ENGINE=InnoDB;
