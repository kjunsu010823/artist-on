-- FR-003, D-31 and D-33. FIRST_OPEN stays out of the public, rotating OPEN pool.
-- Keep the one-per-agency record after confirmation even if the artist leaves.
ALTER TABLE `recruit_candidate` DROP CHECK `ck_recruit_status`;
ALTER TABLE `recruit_candidate`
    ADD COLUMN `selected_roll` SMALLINT UNSIGNED DEFAULT NULL COMMENT '일반 영입 NULL, 첫 무료 영입 선택 전 0, 선택 후 회차 번호',
    ADD COLUMN `first_agency_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `selected_roll` IS NOT NULL THEN `agency_id` ELSE NULL END) STORED,
    ADD UNIQUE KEY `uq_recruit_first_agency` (`first_agency_id`),
    ADD CONSTRAINT `ck_recruit_status` CHECK (`status` IN ('OPEN', 'FIRST_OPEN', 'RECRUITED', 'EXPIRED')),
    ADD CONSTRAINT `ck_recruit_first` CHECK (
        (`selected_roll` IS NULL AND `status` <> 'FIRST_OPEN') OR
        (`selected_roll` IS NOT NULL AND `cost` = 0 AND
            ((`selected_roll` = 0 AND `status` = 'FIRST_OPEN') OR (`selected_roll` > 0 AND `status` = 'RECRUITED')))
    );

CREATE TABLE `recruit_roll` (
    `candidate_id` BIGINT NOT NULL,
    `roll_number` SMALLINT UNSIGNED NOT NULL COMMENT '초기 결과는 1, 재굴림마다 1 증가',
    `session_id` BIGINT NOT NULL,
    `exp` INT NOT NULL COMMENT '선택 가능한 초기 경험치 스냅샷. 성장 한계는 artist_skill에만 저장',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`candidate_id`, `roll_number`, `session_id`),
    CONSTRAINT `fk_recruit_roll_candidate` FOREIGN KEY (`candidate_id`) REFERENCES `recruit_candidate` (`id`),
    CONSTRAINT `fk_recruit_roll_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_recruit_roll_number` CHECK (`roll_number` >= 1),
    CONSTRAINT `ck_recruit_roll_exp` CHECK (`exp` >= 0)
) ENGINE=InnoDB;

INSERT INTO `game_config` (`key`, `value`) VALUES
    ('artist.first.exp', '210'),
    ('artist.first.rerolls', '3');
