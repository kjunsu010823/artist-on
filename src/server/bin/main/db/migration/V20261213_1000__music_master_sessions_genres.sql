-- Music master data owned by Junsu: six sessions, two released genres and their four slots (asset list AST-D01~D08).
-- Songs and stems come with the production feature, once the short-song titles (D-41) are fixed.
INSERT INTO `session` (`code`, `name`) VALUES
    ('VOCAL', '보컬'),
    ('PIANO', '피아노'),
    ('STRINGS', '스트링'),
    ('DRUM', '드럼'),
    ('SYNTH_PAD', '신스패드'),
    ('BASS', '베이스');

INSERT INTO `genre` (`code`, `name`, `released`, `sort_order`) VALUES
    ('BALLAD', '발라드', TRUE, 1),
    ('RNB', 'R&B', TRUE, 2);

INSERT INTO `genre_session` (`genre_id`, `session_id`, `slot_order`)
SELECT g.`id`, s.`id`, v.`slot_order`
FROM (
    SELECT 'BALLAD' AS genre_code, 'VOCAL' AS session_code, 1 AS slot_order
    UNION ALL SELECT 'BALLAD', 'PIANO', 2
    UNION ALL SELECT 'BALLAD', 'STRINGS', 3
    UNION ALL SELECT 'BALLAD', 'DRUM', 4
    UNION ALL SELECT 'RNB', 'VOCAL', 1
    UNION ALL SELECT 'RNB', 'SYNTH_PAD', 2
    UNION ALL SELECT 'RNB', 'BASS', 3
    UNION ALL SELECT 'RNB', 'DRUM', 4
) v
JOIN `genre` g ON g.`code` = v.genre_code
JOIN `session` s ON s.`code` = v.session_code;
