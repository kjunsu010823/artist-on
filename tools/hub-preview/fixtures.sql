USE music_agency_erd;

START TRANSACTION;
INSERT INTO user_account (id, provider, provider_uid) VALUES
    (101, 'GUEST', 'local-preview-primary'), (102, 'GUEST', 'local-preview-alternate');
INSERT INTO agency (id, user_id, name, currency) VALUES
    (201, 101, '테스트 기획사', 4200), (202, 102, '두번째 기획사', 120);
INSERT INTO mail (id, agency_id, type, title, source_type, source_id, claimed_at) VALUES
    (301, 201, 'REWARD', '첫 우편', 'PREVIEW', 1, NULL),
    (302, 201, 'REWARD', '두 번째 우편', 'PREVIEW', 2, NULL),
    (303, 201, 'REWARD', '수령한 우편', 'PREVIEW', 3, CURRENT_TIMESTAMP),
    (304, 202, 'REWARD', '별도 계정의 우편', 'PREVIEW', 4, NULL);
INSERT INTO mail (id, agency_id, type, title, source_type, source_id, expires_at) VALUES
    (305, 201, 'REWARD', '만료된 우편', 'PREVIEW', 5, CURRENT_TIMESTAMP - INTERVAL 1 DAY);
INSERT INTO notification (id, agency_id, type, message, read_at) VALUES
    (401, 201, 'TRAINING_DONE', '첫 번째 알림', NULL),
    (402, 201, 'TRAINING_DONE', '두 번째 알림', NULL),
    (403, 201, 'TRAINING_DONE', '세 번째 알림', NULL),
    (404, 201, 'TRAINING_DONE', '읽은 알림', CURRENT_TIMESTAMP);
INSERT INTO artist (id, name, origin, potential_grade) VALUES
    (501, '윤하람', 'RECRUIT', 'B'), (502, '플럼', 'RECRUIT', 'C'), (503, '네이비', 'RECRUIT', 'B');
INSERT INTO recruit_candidate (id, agency_id, artist_id, cost, required_level) VALUES
    (601, 201, 501, 600, 1), (602, 201, 502, 900, 2), (603, 202, 503, 800, 2);
INSERT INTO genre (id, code, name, released, sort_order) VALUES
    (701, 'BALLAD', '발라드', TRUE, 1), (702, 'RNB', 'R&B', TRUE, 2);
INSERT INTO session (id, code, name) VALUES
    (801, 'VOCAL', '보컬'), (802, 'PIANO', '피아노'), (803, 'STRINGS', '스트링'),
    (804, 'DRUM', '드럼'), (805, 'SYNTH_PAD', '신스패드'), (806, 'BASS', '베이스');
INSERT INTO genre_session (genre_id, session_id, slot_order) VALUES
    (701, 801, 1), (701, 802, 2), (701, 803, 3), (701, 804, 4),
    (702, 801, 1), (702, 805, 2), (702, 806, 3), (702, 804, 4);
COMMIT;
