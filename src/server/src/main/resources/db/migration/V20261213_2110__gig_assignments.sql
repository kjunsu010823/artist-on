-- FR-016 / D-16, D-19, D-21. Each session has its own offers, independent of genre slots.
INSERT INTO game_config (`key`, `value`) VALUES ('gig.agency.exp', '10');

INSERT INTO gig (code, kind, name, minutes, pay)
VALUES ('PART_TIME', 'PART_TIME', '알바', 10, 80);

INSERT INTO gig (code, kind, name, session_id, required_rank, minutes, pay, exp_gain, uses_booth)
SELECT CONCAT(o.prefix_code, s.code), o.kind, CONCAT(s.name, ' ', o.title), s.id,
       o.required_rank, o.minutes, o.pay, o.exp_gain, o.uses_booth
FROM `session` s CROSS JOIN (
    SELECT 'EVENT_' AS prefix_code, 'EVENT' AS kind, '행사 대타' AS title, 1 AS required_rank,
           20 AS minutes, 260 AS pay, 30 AS exp_gain, FALSE AS uses_booth
    UNION ALL SELECT 'DELIVERY_', 'DELIVERY', '파트 납품', 0, 15, 150, 30, TRUE
    UNION ALL SELECT 'PREMIUM_', 'DELIVERY', '상위 납품', 2, 25, 480, 60, TRUE
) o
ORDER BY s.id, o.required_rank;

-- Freeze rewards on assignment and retain the actual capped gain and promotion at settlement.
ALTER TABLE gig_assignment
    ADD COLUMN exp_gain INT NOT NULL DEFAULT 0 COMMENT '배정 시 세션 경험치',
    ADD COLUMN agency_exp INT NOT NULL DEFAULT 0 COMMENT '배정 시 기획사 경험치',
    ADD COLUMN awarded_exp INT DEFAULT NULL COMMENT '성장 한계 적용 후 실제 증가량',
    ADD COLUMN before_rank TINYINT DEFAULT NULL COMMENT '정산 직전 세션 랭크',
    ADD COLUMN after_rank TINYINT DEFAULT NULL COMMENT '정산 직후 세션 랭크',
    ADD KEY idx_gig_due (status, ends_at),
    ADD CONSTRAINT ck_gig_assignment_exp CHECK (exp_gain >= 0 AND agency_exp >= 0 AND awarded_exp BETWEEN 0 AND exp_gain);
