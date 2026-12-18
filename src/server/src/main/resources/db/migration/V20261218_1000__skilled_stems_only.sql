-- D-42 (12/18): songs keep only the skilled stem (sound_level 2), played for every rank. The rough takes are cut
-- for the schedule; the column and its CHECK stay so they can come back. Owner: Junsu.
DELETE FROM `song_stem` WHERE `sound_level` = 1;

-- The first R&B short song has its title now; the other short songs get theirs in the migrations after this one.
UPDATE `song` so JOIN `genre` g ON g.`id` = so.`genre_id`
SET so.`title` = '얼어 죽어도 아이스'
WHERE g.`code` = 'RNB' AND so.`unlock_order` = 1;
