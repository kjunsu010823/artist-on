-- Ballad short song 2: 안녕 그대 안녕. Tempo from its kick drum, bar 1 where the keyboard changes chords. Owner: Junsu.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id`
SET so.`title` = '안녕 그대 안녕', so.`bpm` = 67.54, so.`first_beat_ms` = 720
WHERE g.`code` = 'BALLAD' AND so.`unlock_order` = 2;
