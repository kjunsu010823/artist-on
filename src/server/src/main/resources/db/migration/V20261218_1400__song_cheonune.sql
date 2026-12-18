-- Ballad short song 1: 첫눈에. Tempo from its kick drum; bar 1 on the beat with the most kicks. Owner: Junsu.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id`
SET so.`title` = '첫눈에', so.`bpm` = 74.85, so.`first_beat_ms` = 160
WHERE g.`code` = 'BALLAD' AND so.`unlock_order` = 1;
