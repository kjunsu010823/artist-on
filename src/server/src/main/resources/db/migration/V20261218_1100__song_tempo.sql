-- Each song keeps its own tempo, so parts switch on its bar lines (FR-008, NFR-007). Owner: Junsu.
-- bpm: 4/4 tempo. first_beat_ms: where the first bar starts in every stem of the song.
ALTER TABLE `song`
    ADD COLUMN `bpm` DECIMAL(5, 2) NOT NULL DEFAULT 90.00 COMMENT '4/4 템포. 마디마다 세션을 켜고 끈다' AFTER `reward_video_key`,
    ADD COLUMN `first_beat_ms` SMALLINT NOT NULL DEFAULT 0 COMMENT '스템에서 첫 마디가 시작하는 위치 (ms)' AFTER `bpm`,
    ADD CONSTRAINT `ck_song_tempo` CHECK (`bpm` BETWEEN 30 AND 300 AND `first_beat_ms` >= 0);

-- Genre defaults from the asset list until a song's real stems are measured.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id` SET so.`bpm` = 72.00 WHERE g.`code` = 'BALLAD';

-- 얼어 죽어도 아이스: tempo from its kick drum, bar 1 where the keyboard and bass change chords.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id`
SET so.`bpm` = 98.00, so.`first_beat_ms` = 1065
WHERE g.`code` = 'RNB' AND so.`unlock_order` = 1;
