-- R&B short song 2: Just Right. Tempo from its kick drum, bar 1 where the keyboard and bass change chords.
-- The beat wavers by about 0.1 s mid-song; the grid is the average over the song. Owner: Junsu.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id`
SET so.`title` = 'Just Right', so.`bpm` = 85.66, so.`first_beat_ms` = 308
WHERE g.`code` = 'RNB' AND so.`unlock_order` = 2;
