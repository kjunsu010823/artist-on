-- Songs, stems and the balance draft (docs/02-game-design/economy.md, 가안). Owner: Junsu.
-- Short-song titles are placeholders until D-41 is decided; change them with a later migration.
-- Asset keys are paths under the Unity Resources/Audio and Resources/Video folders, without extension.

INSERT INTO `song` (`genre_id`, `unlock_order`, `is_flagship`, `title`, `required_score`, `required_revenue`, `full_mix_key`, `reward_video_key`)
SELECT g.`id`, v.unlock_order, v.is_flagship, v.title, v.required_score, v.required_revenue, v.full_mix_key, v.reward_video_key
FROM (
    SELECT 'BALLAD' AS genre_code, 1 AS unlock_order, FALSE AS is_flagship, '발라드 짧은 곡 1 (가제)' AS title,
           66 AS required_score, 650 AS required_revenue, 'mix/ballad/1' AS full_mix_key, NULL AS reward_video_key
    UNION ALL SELECT 'BALLAD', 2, FALSE, '발라드 짧은 곡 2 (가제)', 78, 900, 'mix/ballad/2', NULL
    UNION ALL SELECT 'BALLAD', 3, TRUE, '그대 눈에 눈이 와요', 90, 1300, 'mix/ballad/3', NULL
    UNION ALL SELECT 'RNB', 1, FALSE, 'R&B 짧은 곡 1 (가제)', 66, 650, 'mix/rnb/1', NULL
    UNION ALL SELECT 'RNB', 2, FALSE, 'R&B 짧은 곡 2 (가제)', 78, 900, 'mix/rnb/2', NULL
    UNION ALL SELECT 'RNB', 3, TRUE, '불 꺼진 방', 90, 1300, 'mix/rnb/3', 'video/rnb/3'
) v
JOIN `genre` g ON g.`code` = v.genre_code;

-- 6 songs x 4 sessions x 2 sound levels = 48 stems, key stems/<genre>/<order>/<session>_<level>
INSERT INTO `song_stem` (`song_id`, `session_id`, `sound_level`, `audio_key`)
SELECT so.`id`, s.`id`, lv.sound_level,
       CONCAT('stems/', LOWER(g.`code`), '/', so.`unlock_order`, '/', LOWER(s.`code`), '_', lv.sound_level)
FROM `song` so
JOIN `genre` g ON g.`id` = so.`genre_id`
JOIN `genre_session` gs ON gs.`genre_id` = g.`id`
JOIN `session` s ON s.`id` = gs.`session_id`
CROSS JOIN (SELECT 1 AS sound_level UNION ALL SELECT 2) lv;

INSERT INTO `game_config` (`key`, `value`) VALUES
    -- production (D-11): parts 1..4
    ('production.cost', '100,180,250,320'),
    ('production.minutes', '3,4,5,6'),
    ('production.tutorial.seconds', '10'),
    -- score and revenue (D-12, D-13)
    ('score.base', '15'),
    ('score.rank.bonus', '0,3,6,10'),
    ('revenue.per.point', '10'),
    ('streak.window.minutes', '20'),
    ('streak.step', '0.10'),
    ('streak.max', '0.30'),
    ('release.artist.exp', '20'),
    ('release.cover.count', '3'),
    -- shared growth tables (D-16, D-19, D-17); Seyoung's features read the same keys
    ('artist.rank.exp', '0,120,480,1200'),
    ('agency.level.exp', '0,100,300,600,1000'),
    ('agency.revenue.step', '0.05'),
    ('facility.studio.booths', '1,1,2'),
    ('facility.studio.time', '1.0,0.8,0.6'),
    ('mail.expire.days', '30');
