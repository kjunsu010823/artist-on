-- Default lo-fi songs (no lyrics): every agency can play them as the hub BGM from the start, like an unlocked song.
-- They live outside `song` on purpose: no genre, no stems, no release, and they never count toward unlocks or the
-- true ending. Titles are placeholders until the final mixes arrive (Resources/Audio/mix/lofi/1..3). Owner: Junsu.
CREATE TABLE `default_track` (
    `id` BIGINT NOT NULL,
    `title` VARCHAR(150) NOT NULL,
    `full_mix_key` VARCHAR(255) NOT NULL,
    `sort_order` INT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_default_track_mix` (`full_mix_key`)
) ENGINE=InnoDB;

INSERT INTO `default_track` (`id`, `title`, `full_mix_key`, `sort_order`) VALUES
    (1, '새벽 연습실', 'mix/lofi/1', 1),
    (2, '비 오는 창가', 'mix/lofi/2', 2),
    (3, '퇴근길 버스', 'mix/lofi/3', 3);

-- The hub BGM is either an unlocked song or a default track, never both (SongController keeps one of them NULL).
ALTER TABLE `agency`
    ADD COLUMN `current_bgm_track_id` BIGINT DEFAULT NULL AFTER `current_bgm_song_id`,
    ADD CONSTRAINT `fk_agency_bgm_track` FOREIGN KEY (`current_bgm_track_id`) REFERENCES `default_track` (`id`),
    ADD CONSTRAINT `ck_agency_one_bgm` CHECK (`current_bgm_song_id` IS NULL OR `current_bgm_track_id` IS NULL);
