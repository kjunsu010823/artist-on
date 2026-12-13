-- 12/13: short songs get temporary titles 임시 1~4 until the real songs arrive (D-41),
-- and the agency name banned-word list is set (D-54). Owner: Junsu.
UPDATE `song` s JOIN `genre` g ON g.`id` = s.`genre_id`
SET s.`title` = CASE
    WHEN g.`code` = 'BALLAD' AND s.`unlock_order` = 1 THEN '임시 1'
    WHEN g.`code` = 'BALLAD' AND s.`unlock_order` = 2 THEN '임시 2'
    WHEN g.`code` = 'RNB' AND s.`unlock_order` = 1 THEN '임시 3'
    WHEN g.`code` = 'RNB' AND s.`unlock_order` = 2 THEN '임시 4'
    ELSE s.`title` END
WHERE s.`is_flagship` = FALSE;

-- Matched anywhere in the name after removing spaces and digits, ignoring case.
-- Reserved names (impersonating staff or the game) and common Korean / English profanity.
UPDATE `game_config` SET `value` = CONCAT_WS(',',
    '운영자', '관리자', '운영팀', '개발자', '개발팀', '공식', '음악타이쿤', 'admin', 'administrator', 'operator', 'official',
    'musictycoon', 'gm',
    '시발', '씨발', '씨빨', '씨팔', '시팔', '쓰발', '병신', '븅신', '빙신', '좆', '존나', '졸라', '개새', '개색', '새끼', '새기',
    '지랄', '염병', '썅', '닥쳐', '등신', '니미', '니애미', '느금', '엠창', '호로', '쌍년', '썅년', '걸레', '보지', '자지',
    '섹스', '야동', '창녀', '씹', '좃', '뻐큐', '애미뒤', '틀딱', '한남', '김치녀', '일베', '메갈',
    'fuck', 'shit', 'bitch', 'sex', 'porn', 'nigger', 'asshole')
WHERE `key` = 'agency.name.banned';
