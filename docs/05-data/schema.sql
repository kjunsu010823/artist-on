-- 음악 타이쿤 DB 스키마 | MySQL 8.4 / InnoDB
-- 기준 문서: docs/05-data/erd.md (테이블·컬럼 설명, 처리 흐름, 사용처). 대표 산출물: 저장소 맨 앞의 ERD.mwb (MySQL Workbench 모델)
-- 그림: docs/05-data/erd/ (ERD-workbench.png = Workbench 화면, ERD.png · ERD.svg = 굵은 선 전체 ERD, 도메인별 그림)
-- 다시 만들기: tools/erd 에서 npm run build (그림), npm run mwb (ERD.mwb, Workbench 8.0 필요)
-- 테이블 48개(운영 콘솔 15개 포함). 보류 중인 trend_daily(ENT-26)는 만들지 않는다. 요구사항정의서 12/13 결정 (D-xx)을 반영했다.
-- 모든 테이블에 created_at이 있다. 시각은 서버 기준(한국 시간)으로 저장한다.
-- Workbench에서는 ERD.mwb를 연다. Workbench 8.0의 Reverse Engineer MySQL Create Script는 생성 컬럼(GENERATED)이 있는
-- recruit_candidate · training · production · bid를 읽지 못하므로, ERD.mwb는 tools/erd/workbench_build.py가 생성 컬럼을 따로 넣어 만든다.
-- CHECK 제약은 Workbench 모델에 담기지 않는다. 실제 DB는 이 파일로 만든다 (실행 전 새 스키마를 한 번 생성).
-- ERD.mwb를 Workbench에서 고쳤다면 이 파일에도 같은 변경을 반영한다.
CREATE SCHEMA `music_agency_erd` DEFAULT CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci;
USE `music_agency_erd`;

-- 음악 마스터
CREATE TABLE `session` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(32) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `icon_key` VARCHAR(255) DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_session_code` (`code`)
) ENGINE=InnoDB;

CREATE TABLE `genre` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(32) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `released` BOOLEAN NOT NULL DEFAULT FALSE,
    `sort_order` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_genre_code` (`code`),
    CONSTRAINT `ck_genre_released` CHECK (`released` IN (0, 1))
) ENGINE=InnoDB;

CREATE TABLE `genre_session` (
    `genre_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `slot_order` INT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`genre_id`, `session_id`),
    UNIQUE KEY `uq_genre_slot_order` (`genre_id`, `slot_order`),
    CONSTRAINT `fk_genre_session_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `fk_genre_session_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_genre_slot_order` CHECK (`slot_order` BETWEEN 1 AND 4)
) ENGINE=InnoDB;

CREATE TABLE `song` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `genre_id` BIGINT NOT NULL,
    `unlock_order` TINYINT NOT NULL COMMENT '장르 안 해금 순서 1~3. 뒤의 곡일수록 기준이 높다 (D-41)',
    `is_flagship` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '대표곡은 완성 길이, 나머지는 짧은 곡',
    `title` VARCHAR(150) NOT NULL,
    `required_score` INT NOT NULL,
    `required_revenue` BIGINT NOT NULL,
    `full_mix_key` VARCHAR(255) NOT NULL,
    `reward_video_key` VARCHAR(255) DEFAULT NULL COMMENT '보상 영상. 지금은 「불 꺼진 방」만, 나머지는 간단한 픽셀 연출 (D-46)',
    `bpm` DECIMAL(5, 2) NOT NULL DEFAULT 90.00 COMMENT '4/4 템포. 마디마다 세션을 켜고 끈다',
    `first_beat_ms` SMALLINT NOT NULL DEFAULT 0 COMMENT '스템에서 첫 마디가 시작하는 위치 (ms)',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_song_genre_order` (`genre_id`, `unlock_order`),
    CONSTRAINT `fk_song_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `ck_song_order` CHECK (`unlock_order` BETWEEN 1 AND 3),
    CONSTRAINT `ck_song_unlock_thresholds` CHECK (`required_score` >= 0 AND `required_revenue` >= 0),
    CONSTRAINT `ck_song_tempo` CHECK (`bpm` BETWEEN 30 AND 300 AND `first_beat_ms` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `song_stem` (
    `song_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `sound_level` TINYINT NOT NULL COMMENT '1 서툰 연주 (입문 · 실무), 2 능숙한 연주 (숙련 · 전문) (D-42)',
    `audio_key` VARCHAR(255) NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`song_id`, `session_id`, `sound_level`),
    CONSTRAINT `fk_song_stem_song` FOREIGN KEY (`song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `fk_song_stem_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_song_stem_level` CHECK (`sound_level` IN (1, 2))
) ENGINE=InnoDB;

-- 계정 및 기획사
CREATE TABLE `user_account` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `provider` VARCHAR(16) NOT NULL,
    `provider_uid` VARCHAR(255) CHARACTER SET utf8mb4 COLLATE utf8mb4_bin NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'ACTIVE',
    `last_login_at` TIMESTAMP NULL DEFAULT NULL COMMENT '세션 시작 때 갱신 전 값을 마지막 접속으로 읽는다 (SCR-027)',
    `linked_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_user_account_provider_uid` (`provider`, `provider_uid`),
    CONSTRAINT `ck_account_provider` CHECK (`provider` IN ('GOOGLE', 'GUEST')),
    CONSTRAINT `ck_account_status` CHECK (`status` IN ('ACTIVE', 'SUSPENDED', 'BANNED'))
) ENGINE=InnoDB;

CREATE TABLE `agency` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `name` VARCHAR(12) NOT NULL,
    `level` INT NOT NULL DEFAULT 1,
    `exp` INT NOT NULL DEFAULT 0,
    `currency` BIGINT NOT NULL DEFAULT 0,
    `current_bgm_song_id` BIGINT DEFAULT NULL,
    `game_started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `tutorial_done_at` TIMESTAMP NULL DEFAULT NULL,
    `tutorial_skipped_at` TIMESTAMP NULL DEFAULT NULL COMMENT '첫 발매 안내를 건너뛴 시각',
    `true_ending_at` TIMESTAMP NULL DEFAULT NULL,
    `best_chart_rank` INT DEFAULT NULL,
    `version` INT NOT NULL DEFAULT 0,
    `sfx_volume` TINYINT NOT NULL DEFAULT 80 COMMENT '설정: 효과음 볼륨 0~100 (FR-020)',
    `bgm_volume` TINYINT NOT NULL DEFAULT 80 COMMENT '설정: BGM 볼륨 0~100',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_agency_user` (`user_id`),
    UNIQUE KEY `uq_agency_name` (`name`),
    CONSTRAINT `fk_agency_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_agency_bgm` FOREIGN KEY (`current_bgm_song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `ck_agency_name_length` CHECK (CHAR_LENGTH(`name`) BETWEEN 2 AND 12),
    CONSTRAINT `ck_agency_currency` CHECK (`currency` >= 0),
    CONSTRAINT `ck_agency_volume` CHECK (`sfx_volume` BETWEEN 0 AND 100 AND `bgm_volume` BETWEEN 0 AND 100)
) ENGINE=InnoDB;

CREATE TABLE `facility` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(16) NOT NULL COMMENT 'OFFICE 기획실 (정원), STUDIO 녹음실 (제작 시간 · 부스), PRACTICE 연습실 (훈련 효율 · 좌석)',
    `level` INT NOT NULL DEFAULT 1,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_facility_agency_type` (`agency_id`, `type`),
    CONSTRAINT `fk_facility_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_facility_type` CHECK (`type` IN ('OFFICE', 'STUDIO', 'PRACTICE'))
) ENGINE=InnoDB;

-- 아티스트 및 훈련
CREATE TABLE `artist` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `owner_agency_id` BIGINT DEFAULT NULL COMMENT '영입 후보 또는 경매 출품 중이면 NULL',
    `name` VARCHAR(100) NOT NULL,
    `illustration_key` VARCHAR(255) DEFAULT NULL,
    `origin` VARCHAR(16) NOT NULL,
    `potential_grade` CHAR(1) NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IDLE',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_artist_owner` FOREIGN KEY (`owner_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_artist_origin` CHECK (`origin` IN ('RECRUIT', 'AUCTION')),
    CONSTRAINT `ck_artist_grade` CHECK (`potential_grade` IN ('S', 'A', 'B', 'C')),
    CONSTRAINT `ck_artist_status` CHECK (`status` IN ('IDLE', 'TRAINING', 'PRODUCING', 'ON_GIG', 'DISCARDED'))
) ENGINE=InnoDB;

CREATE TABLE `artist_skill` (
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `exp` INT NOT NULL DEFAULT 0 COMMENT '누적 경험치. 랭크 (입문 · 실무 · 숙련 · 전문)는 game_config의 기준으로 계산 (D-02)',
    `limit_rank` TINYINT NOT NULL COMMENT '성장 한계 랭크 0 입문 ~ 3 전문. 비공개, 랭크가 오를 때 다음 랭크 가능 여부만 공개',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`artist_id`, `session_id`),
    CONSTRAINT `fk_artist_skill_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_artist_skill_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_artist_skill_exp` CHECK (`exp` >= 0),
    CONSTRAINT `ck_artist_skill_limit` CHECK (`limit_rank` BETWEEN 0 AND 3)
) ENGINE=InnoDB;

CREATE TABLE `recruit_candidate` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `cost` BIGINT NOT NULL,
    `required_level` INT NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    `selected_roll` SMALLINT UNSIGNED DEFAULT NULL COMMENT '일반 영입 NULL, 첫 무료 영입 선택 전 0, 선택 후 회차 번호',
    `first_agency_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `selected_roll` IS NOT NULL THEN `agency_id` ELSE NULL END) STORED,
    `board_id` BIGINT DEFAULT NULL COMMENT '같이 교체되는 일반 후보 묶음 번호',
    `expires_at` TIMESTAMP NULL DEFAULT NULL COMMENT '일반 영입 후보의 교체 시각',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_recruit_candidate_artist` (`artist_id`),
    UNIQUE KEY `uq_recruit_first_agency` (`first_agency_id`),
    KEY `ix_recruit_board` (`agency_id`, `board_id`),
    CONSTRAINT `fk_recruit_candidate_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_recruit_candidate_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_recruit_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_recruit_status` CHECK (`status` IN ('OPEN', 'FIRST_OPEN', 'RECRUITED', 'EXPIRED')),
    CONSTRAINT `ck_recruit_board` CHECK (
        `board_id` IS NULL OR
        (`selected_roll` IS NULL AND `expires_at` IS NOT NULL AND `cost` > 0)
    ),
    CONSTRAINT `ck_recruit_first` CHECK (
        (`selected_roll` IS NULL AND `status` <> 'FIRST_OPEN') OR
        (`selected_roll` IS NOT NULL AND `cost` = 0 AND
            ((`selected_roll` = 0 AND `status` = 'FIRST_OPEN') OR (`selected_roll` > 0 AND `status` = 'RECRUITED')))
    )
) ENGINE=InnoDB;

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

CREATE TABLE `training` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `before_exp` INT NOT NULL,
    `exp_gain` INT NOT NULL COMMENT '시작할 때 연습실 효율을 곱해 정한 경험치',
    `after_exp` INT DEFAULT NULL COMMENT '완료 처리 때 기록. 한계 랭크의 끝을 넘지 않는다',
    `cost` BIGINT NOT NULL,
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `active_artist_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'IN_PROGRESS' THEN `artist_id` ELSE NULL END) STORED,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_training_active_artist` (`active_artist_id`),
    KEY `idx_training_due` (`status`, `ends_at`),
    CONSTRAINT `fk_training_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_training_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_training_status` CHECK (`status` IN ('IN_PROGRESS', 'COMPLETED')),
    CONSTRAINT `ck_training_values` CHECK (`before_exp` >= 0 AND `exp_gain` > 0 AND (`after_exp` IS NULL OR `after_exp` >= `before_exp`)),
    CONSTRAINT `ck_training_result` CHECK (`status` <> 'COMPLETED' OR `after_exp` IS NOT NULL),
    CONSTRAINT `ck_training_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_training_time` CHECK (`ends_at` >= `started_at`)
) ENGINE=InnoDB;

-- 일감 (FR-016)
CREATE TABLE `gig` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(40) NOT NULL,
    `kind` VARCHAR(16) NOT NULL COMMENT 'PART_TIME 알바, EVENT 행사 대타, DELIVERY 파트 납품',
    `name` VARCHAR(100) NOT NULL,
    `session_id` BIGINT DEFAULT NULL COMMENT '요구 세션. 알바는 NULL',
    `required_rank` TINYINT NOT NULL DEFAULT 0 COMMENT '그 세션의 최소 랭크 0~3',
    `minutes` INT NOT NULL,
    `pay` BIGINT NOT NULL,
    `exp_gain` INT NOT NULL DEFAULT 0 COMMENT '그 세션에 주는 경험치',
    `uses_booth` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '파트 납품은 녹음 부스를 쓴다',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_gig_code` (`code`),
    CONSTRAINT `fk_gig_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_gig_kind` CHECK (`kind` IN ('PART_TIME', 'EVENT', 'DELIVERY')),
    CONSTRAINT `ck_gig_session` CHECK ((`kind` = 'PART_TIME' AND `session_id` IS NULL) OR (`kind` <> 'PART_TIME' AND `session_id` IS NOT NULL)),
    CONSTRAINT `ck_gig_values` CHECK (`required_rank` BETWEEN 0 AND 3 AND `minutes` > 0 AND `pay` >= 0 AND `exp_gain` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `gig_assignment` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `gig_id` BIGINT NOT NULL,
    `pay` BIGINT NOT NULL COMMENT '배정할 때의 보수',
    `exp_gain` INT NOT NULL DEFAULT 0 COMMENT '배정 시 세션 경험치',
    `agency_exp` INT NOT NULL DEFAULT 0 COMMENT '배정 시 기획사 경험치',
    `awarded_exp` INT DEFAULT NULL COMMENT '성장 한계 적용 후 실제 증가량',
    `before_rank` TINYINT DEFAULT NULL COMMENT '정산 직전 세션 랭크',
    `after_rank` TINYINT DEFAULT NULL COMMENT '정산 직후 세션 랭크',
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `paid_at` TIMESTAMP NULL DEFAULT NULL COMMENT '보수를 준 시각. 한 번만',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `active_artist_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'IN_PROGRESS' THEN `artist_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_gig_assignment_active_artist` (`active_artist_id`),
    KEY `idx_gig_assignment_agency` (`agency_id`, `status`),
    KEY `idx_gig_due` (`status`, `ends_at`),
    CONSTRAINT `fk_gig_assignment_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_gig_assignment_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_gig_assignment_gig` FOREIGN KEY (`gig_id`) REFERENCES `gig` (`id`),
    CONSTRAINT `ck_gig_assignment_status` CHECK (`status` IN ('IN_PROGRESS', 'DONE')),
    CONSTRAINT `ck_gig_assignment_time` CHECK (`ends_at` > `started_at`),
    CONSTRAINT `ck_gig_assignment_exp` CHECK (exp_gain >= 0 AND agency_exp >= 0 AND awarded_exp BETWEEN 0 AND exp_gain),
    CONSTRAINT `ck_gig_assignment_paid` CHECK (`status` = 'DONE' OR `paid_at` IS NULL)
) ENGINE=InnoDB;

-- 제작 · 발매 · 해금
CREATE TABLE `production` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `genre_id` BIGINT NOT NULL,
    `target_song_id` BIGINT NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `cost` BIGINT NOT NULL,
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `active_slot` TINYINT GENERATED ALWAYS AS
        (CASE WHEN `status` IN ('IN_PROGRESS', 'DONE') THEN 1 ELSE NULL END) VIRTUAL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_production_active` (`agency_id`, `active_slot`),
    UNIQUE KEY `uq_production_context` (`id`, `agency_id`, `genre_id`),
    CONSTRAINT `fk_production_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_production_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `fk_production_song` FOREIGN KEY (`target_song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `ck_production_status` CHECK (`status` IN ('IN_PROGRESS', 'DONE', 'RELEASED', 'CANCELLED')),
    CONSTRAINT `ck_production_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_production_time` CHECK (`ends_at` >= `started_at`)
) ENGINE=InnoDB;

CREATE TABLE `production_slot` (
    `production_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `rank_snapshot` TINYINT NOT NULL COMMENT '제작 시작 때 담당자 랭크 0~3. 평점 보정과 스템 단계에 쓴다',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`production_id`, `session_id`),
    UNIQUE KEY `uq_production_slot_artist` (`production_id`, `artist_id`),
    CONSTRAINT `fk_production_slot_production` FOREIGN KEY (`production_id`) REFERENCES `production` (`id`),
    CONSTRAINT `fk_production_slot_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `fk_production_slot_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `ck_production_slot_rank` CHECK (`rank_snapshot` BETWEEN 0 AND 3)
) ENGINE=InnoDB;

CREATE TABLE `release` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `production_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `genre_id` BIGINT NOT NULL,
    `cover_key` VARCHAR(255) NOT NULL COMMENT '장르별 커버 프리셋 중 하나',
    `filled_sessions` INT NOT NULL,
    `score` INT NOT NULL,
    `revenue` BIGINT NOT NULL COMMENT '최근 같은 장르 발매에 따른 감소 (D-13) 적용 뒤 값',
    `streak_penalty_percent` TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '발매 당시 같은 장르 연속 발매 감소율(%)',
    `unlock_passed` BOOLEAN NOT NULL,
    `released_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_release_production` (`production_id`),
    UNIQUE KEY `uq_release_agency` (`id`, `agency_id`),
    CONSTRAINT `fk_release_production` FOREIGN KEY (`production_id`, `agency_id`, `genre_id`)
        REFERENCES `production` (`id`, `agency_id`, `genre_id`),
    CONSTRAINT `fk_release_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_release_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `ck_release_sessions` CHECK (`filled_sessions` BETWEEN 0 AND 4),
    CONSTRAINT `ck_release_revenue` CHECK (`revenue` >= 0),
    CONSTRAINT `ck_release_unlock` CHECK (
        `unlock_passed` IN (0, 1) AND (`unlock_passed` = 0 OR `filled_sessions` = 4)
    )
) ENGINE=InnoDB;

CREATE TABLE `unlocked_song` (
    `agency_id` BIGINT NOT NULL,
    `song_id` BIGINT NOT NULL,
    `release_id` BIGINT NOT NULL,
    `unlocked_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`agency_id`, `song_id`),
    UNIQUE KEY `uq_unlocked_song_release` (`release_id`),
    CONSTRAINT `fk_unlocked_song_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_unlocked_song_song` FOREIGN KEY (`song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `fk_unlocked_song_release` FOREIGN KEY (`release_id`, `agency_id`)
        REFERENCES `release` (`id`, `agency_id`)
) ENGINE=InnoDB;

-- 경매
CREATE TABLE `auction_round` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `opens_at` TIMESTAMP NOT NULL,
    `closes_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'SCHEDULED',
    `extend_count` TINYINT NOT NULL DEFAULT 0 COMMENT '마감 직전 입찰로 연장한 횟수 (D-38)',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `notice_sent_at` TIMESTAMP NULL DEFAULT NULL COMMENT '개장 예고를 발행한 시각',
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_auction_round_opens` (`opens_at`),
    KEY `idx_auction_round_status_open` (`status`, `opens_at`),
    CONSTRAINT `ck_auction_round_status` CHECK (`status` IN ('SCHEDULED', 'OPEN', 'SETTLING', 'CLOSED')),
    CONSTRAINT `ck_auction_round_extend` CHECK (`extend_count` BETWEEN 0 AND 5),
    CONSTRAINT `ck_auction_round_duration` CHECK (TIMESTAMPDIFF(SECOND, `opens_at`, `closes_at`) = 600 + 30 * `extend_count`)
) ENGINE=InnoDB;

CREATE TABLE `auction_lot` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `round_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `main_session_id` BIGINT NOT NULL COMMENT '출품 시 주력 세션',
    `start_price` BIGINT NOT NULL,
    `current_price` BIGINT NOT NULL,
    `top_bid_id` BIGINT NULL,
    `winner_agency_id` BIGINT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    `version` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_auction_lot_artist` (`artist_id`),
    UNIQUE KEY `uq_auction_lot_round_winner` (`round_id`, `winner_agency_id`),
    UNIQUE KEY `uq_auction_lot_round` (`id`, `round_id`),
    CONSTRAINT `fk_auction_lot_round` FOREIGN KEY (`round_id`) REFERENCES `auction_round` (`id`),
    CONSTRAINT `fk_auction_lot_winner` FOREIGN KEY (`winner_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_auction_lot_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_auction_lot_main_session` FOREIGN KEY (`main_session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_auction_lot_prices` CHECK (`start_price` >= 0 AND `current_price` >= 0),
    CONSTRAINT `ck_auction_lot_status` CHECK (`status` IN ('OPEN', 'SOLD', 'UNSOLD'))
) ENGINE=InnoDB;

CREATE TABLE `bid` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `lot_id` BIGINT NOT NULL,
    `round_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `amount` BIGINT NOT NULL COMMENT '묶인 금액 합계. 최고가인 출품에 다시 입찰하면 차액만 더 묶고 이 값을 올린다 (D-35)',
    `status` VARCHAR(16) NOT NULL,
    `raised_at` TIMESTAMP NULL DEFAULT NULL COMMENT '마지막으로 금액을 올린 시각',
    `outbid_at` TIMESTAMP NULL DEFAULT NULL,
    `top_slot` TINYINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'TOP' THEN 1 ELSE NULL END) VIRTUAL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_bid_round_agency_top` (`round_id`, `agency_id`, `top_slot`),
    UNIQUE KEY `uq_bid_lot_top` (`lot_id`, `top_slot`),
    UNIQUE KEY `uq_bid_id_lot` (`id`, `lot_id`),
    CONSTRAINT `fk_bid_lot` FOREIGN KEY (`lot_id`, `round_id`) REFERENCES `auction_lot` (`id`, `round_id`),
    CONSTRAINT `fk_bid_round` FOREIGN KEY (`round_id`) REFERENCES `auction_round` (`id`),
    CONSTRAINT `fk_bid_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_bid_amount` CHECK (`amount` >= 0),
    CONSTRAINT `ck_bid_status` CHECK (`status` IN ('TOP', 'OUTBID', 'WON'))
) ENGINE=InnoDB;

-- 출품 등록 시에는 최고 입찰이 없다. 입찰을 생성한 후 같은 출품의 입찰만 연결할 수 있다.
ALTER TABLE `auction_lot`
    ADD CONSTRAINT `fk_auction_lot_top_bid` FOREIGN KEY (`top_bid_id`, `id`)
        REFERENCES `bid` (`id`, `lot_id`);

-- 우편 · 재화 · 아이템

CREATE TABLE `item` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `code` VARCHAR(64) NOT NULL,
    `name` VARCHAR(100) NOT NULL,
    `type` VARCHAR(40) NULL COMMENT '아이템 분류가 정해지면 설정',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_item_code` (`code`)
) ENGINE=InnoDB;

CREATE TABLE `mail` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(32) NOT NULL,
    `title` VARCHAR(200) NOT NULL,
    `currency_amount` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `source_type` VARCHAR(40) NOT NULL,
    `source_id` BIGINT NOT NULL,
    `expires_at` TIMESTAMP NULL DEFAULT NULL,
    `claimed_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_mail_source` (`source_type`, `source_id`),
    KEY `idx_mail_agency_claimed` (`agency_id`, `claimed_at`),
    CONSTRAINT `fk_mail_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_mail_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_mail_type` CHECK (`type` IN ('AUCTION_REFUND', 'ADMIN_GRANT', 'REWARD')),
    CONSTRAINT `ck_mail_currency` CHECK (`currency_amount` >= 0),
    CONSTRAINT `ck_mail_item_qty` CHECK ((`item_id` IS NULL AND `item_qty` = 0)
                                         OR (`item_id` IS NOT NULL AND `item_qty` > 0)),
    CONSTRAINT `ck_mail_refund_expiry` CHECK (`type` <> 'AUCTION_REFUND' OR `expires_at` IS NULL)
) ENGINE=InnoDB;

CREATE TABLE `currency_ledger` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `delta` BIGINT NOT NULL COMMENT '획득은 양수, 지출은 음수',
    `balance_after` BIGINT NOT NULL,
    `reason` VARCHAR(64) NOT NULL,
    `ref_type` VARCHAR(40) NULL,
    `ref_id` BIGINT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_currency_ledger_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_currency_ledger_balance` CHECK (`balance_after` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `item_inventory` (
    `agency_id` BIGINT NOT NULL,
    `item_id` BIGINT NOT NULL,
    `quantity` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`agency_id`, `item_id`),
    CONSTRAINT `fk_item_inventory_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_item_inventory_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_item_inventory_quantity` CHECK (`quantity` >= 0)
) ENGINE=InnoDB;

-- 공통 · 운영

CREATE TABLE `notification` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(64) NOT NULL,
    `message` VARCHAR(500) NOT NULL,
    `link_target` VARCHAR(255) NULL,
    `read_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_notification_agency_created` (`agency_id`, `created_at`),
    CONSTRAINT `fk_notification_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`)
) ENGINE=InnoDB;

CREATE TABLE `chart_entry` (
    `week_start` TIMESTAMP NOT NULL,
    `genre_id` BIGINT NOT NULL COMMENT '0은 전체 차트, 그 외에는 장르 ID',
    `rank` INT NOT NULL,
    `release_id` BIGINT NOT NULL,
    `popularity` INT NOT NULL COMMENT '평점 50%와 매출 50%를 반영한 값',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`week_start`, `genre_id`, `rank`),
    CONSTRAINT `fk_chart_entry_release` FOREIGN KEY (`release_id`) REFERENCES `release` (`id`),
    CONSTRAINT `ck_chart_entry_genre` CHECK (`genre_id` >= 0),
    CONSTRAINT `ck_chart_entry_rank` CHECK (`rank` >= 1)
) ENGINE=InnoDB;

CREATE TABLE `admin_user` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `login_id` VARCHAR(100) NOT NULL,
    `password_hash` VARCHAR(255) NOT NULL,
    `role` VARCHAR(16) NOT NULL COMMENT 'VIEWER 조회 전용, OPERATOR 지급 · 회수 · 제재, ADMIN 운영자 계정 관리 (D-53)',
    `enabled` BOOLEAN NOT NULL DEFAULT TRUE COMMENT '끄면 발급된 토큰도 바로 막힌다',
    `last_login_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_admin_user_login_id` (`login_id`),
    CONSTRAINT `ck_admin_user_role` CHECK (`role` IN ('VIEWER', 'OPERATOR', 'ADMIN'))
) ENGINE=InnoDB;

CREATE TABLE `admin_audit_log` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `admin_id` BIGINT NOT NULL,
    `target_agency_id` BIGINT NOT NULL,
    `action` VARCHAR(16) NOT NULL,
    `currency_delta` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `reason` VARCHAR(500) NOT NULL,
    `before_value` BIGINT NOT NULL,
    `after_value` BIGINT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_admin_audit_log_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_admin_audit_log_agency` FOREIGN KEY (`target_agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `fk_admin_audit_log_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_admin_audit_log_action` CHECK (`action` IN ('GRANT', 'REVOKE')),
    CONSTRAINT `ck_admin_audit_log_reason` CHECK (CHAR_LENGTH(TRIM(`reason`)) > 0),
    CONSTRAINT `ck_admin_audit_log_item_qty` CHECK ((`item_id` IS NULL AND `item_qty` = 0) OR (`item_id` IS NOT NULL AND `item_qty` > 0))
) ENGINE=InnoDB;

CREATE TABLE `account_sanction` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `admin_id` BIGINT NOT NULL,
    `kind` VARCHAR(16) NOT NULL COMMENT 'WARNING 경고, SUSPEND 기간 정지, BAN 영구 정지, LIFT 해제 (D-53)',
    `reason` VARCHAR(500) NOT NULL,
    `starts_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NULL DEFAULT NULL COMMENT '기간 정지만',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_account_sanction_user` (`user_id`, `created_at`),
    CONSTRAINT `fk_account_sanction_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_account_sanction_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_account_sanction_kind` CHECK (`kind` IN ('WARNING', 'SUSPEND', 'BAN', 'LIFT')),
    CONSTRAINT `ck_account_sanction_reason` CHECK (CHAR_LENGTH(TRIM(`reason`)) > 0),
    CONSTRAINT `ck_account_sanction_period` CHECK ((`kind` = 'SUSPEND' AND `ends_at` > `starts_at`) OR (`kind` <> 'SUSPEND' AND `ends_at` IS NULL))
) ENGINE=InnoDB;

CREATE TABLE `game_config` (
    `key` VARCHAR(100) NOT NULL,
    `value` VARCHAR(1024) NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`key`)
) ENGINE=InnoDB;

CREATE TABLE `login_history` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `login_date` DATE NOT NULL,
    `first_login_at` TIMESTAMP NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_login_history_user_date` (`user_id`, `login_date`),
    CONSTRAINT `fk_login_history_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`)
) ENGINE=InnoDB;

-- 운영 콘솔 (FR-015, V20261216_1000__ops_console.sql). 경보 규칙 9개의 기본값은 마이그레이션에만 있다.
CREATE INDEX `idx_currency_ledger_created` ON `currency_ledger` (`created_at`);
CREATE INDEX `idx_release_released` ON `release` (`released_at`);
CREATE INDEX `idx_production_due` ON `production` (`status`, `ends_at`);

-- Switches read on every player request (cached a few seconds): maintenance window and per-feature locks.
CREATE TABLE `ops_setting` (
    `key` VARCHAR(40) NOT NULL,
    `value` TEXT NOT NULL COMMENT 'JSON',
    `updated_by` BIGINT DEFAULT NULL,
    `updated_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`key`),
    CONSTRAINT `fk_ops_setting_admin` FOREIGN KEY (`updated_by`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- One row per minute and server: the history behind the live charts. Deleted after 60 days.
CREATE TABLE `ops_minute` (
    `minute_at` TIMESTAMP NOT NULL,
    `instance` VARCHAR(64) NOT NULL,
    `requests` INT NOT NULL,
    `client_errors` INT NOT NULL,
    `server_errors` INT NOT NULL,
    `p50_ms` DOUBLE NOT NULL,
    `p95_ms` DOUBLE NOT NULL,
    `p99_ms` DOUBLE NOT NULL,
    `sql_count` INT NOT NULL,
    `online` INT NOT NULL COMMENT '최근 5분 안에 요청한 유저 수',
    `heap_mb` INT NOT NULL,
    `cpu` DOUBLE NOT NULL COMMENT '0~1',
    `db_active` INT NOT NULL,
    PRIMARY KEY (`minute_at`, `instance`)
) ENGINE=InnoDB;

CREATE TABLE `ops_alert_rule` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `name` VARCHAR(80) NOT NULL,
    `metric` VARCHAR(40) NOT NULL,
    `comparator` VARCHAR(2) NOT NULL,
    `threshold` DOUBLE NOT NULL,
    `for_seconds` INT NOT NULL DEFAULT 0 COMMENT '이 시간 동안 계속 넘어야 인시던트를 연다',
    `severity` VARCHAR(8) NOT NULL,
    `enabled` BOOLEAN NOT NULL DEFAULT TRUE,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `ck_ops_rule_comparator` CHECK (`comparator` IN ('GT', 'LT')),
    CONSTRAINT `ck_ops_rule_severity` CHECK (`severity` IN ('INFO', 'WARN', 'CRIT')),
    CONSTRAINT `ck_ops_rule_for` CHECK (`for_seconds` BETWEEN 0 AND 86400)
) ENGINE=InnoDB;

CREATE TABLE `ops_incident` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `rule_id` BIGINT NOT NULL,
    `title` VARCHAR(160) NOT NULL,
    `metric` VARCHAR(40) NOT NULL,
    `severity` VARCHAR(8) NOT NULL,
    `status` VARCHAR(8) NOT NULL DEFAULT 'OPEN',
    `threshold` DOUBLE NOT NULL,
    `opened_value` DOUBLE NOT NULL,
    `peak_value` DOUBLE NOT NULL,
    `opened_at` TIMESTAMP NOT NULL,
    `acked_at` TIMESTAMP NULL DEFAULT NULL,
    `acked_by` BIGINT DEFAULT NULL,
    `resolved_at` TIMESTAMP NULL DEFAULT NULL,
    `open_rule_id` BIGINT GENERATED ALWAYS AS (CASE WHEN `status` <> 'RESOLVED' THEN `rule_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_ops_incident_open` (`open_rule_id`) COMMENT '규칙 하나에 열린 인시던트는 하나',
    KEY `idx_ops_incident_opened` (`opened_at`),
    CONSTRAINT `fk_ops_incident_rule` FOREIGN KEY (`rule_id`) REFERENCES `ops_alert_rule` (`id`),
    CONSTRAINT `fk_ops_incident_admin` FOREIGN KEY (`acked_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_ops_incident_status` CHECK (`status` IN ('OPEN', 'ACK', 'RESOLVED'))
) ENGINE=InnoDB;

CREATE TABLE `ops_incident_note` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `incident_id` BIGINT NOT NULL,
    `admin_id` BIGINT DEFAULT NULL COMMENT 'NULL이면 시스템',
    `body` VARCHAR(1000) NOT NULL,
    `created_at` TIMESTAMP(3) NOT NULL,
    PRIMARY KEY (`id`),
    KEY `idx_ops_incident_note` (`incident_id`, `id`),
    CONSTRAINT `fk_ops_note_incident` FOREIGN KEY (`incident_id`) REFERENCES `ops_incident` (`id`),
    CONSTRAINT `fk_ops_note_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- Balance patches: draft, review by a second operator, apply now or at a time, roll back.
CREATE TABLE `balance_patch` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `title` VARCHAR(120) NOT NULL,
    `note` VARCHAR(2000) NOT NULL DEFAULT '',
    `status` VARCHAR(12) NOT NULL DEFAULT 'DRAFT',
    `author_id` BIGINT NOT NULL,
    `reviewer_id` BIGINT DEFAULT NULL,
    `review_note` VARCHAR(500) DEFAULT NULL,
    `reviewed_at` TIMESTAMP NULL DEFAULT NULL,
    `apply_at` TIMESTAMP NULL DEFAULT NULL COMMENT '예약 시각. 비어 있으면 바로 적용',
    `applied_at` TIMESTAMP NULL DEFAULT NULL,
    `applied_by` BIGINT DEFAULT NULL,
    `rollback_of` BIGINT DEFAULT NULL,
    `forecast` MEDIUMTEXT DEFAULT NULL COMMENT '검토 요청 때의 시뮬레이션 요약 (JSON)',
    `failure` VARCHAR(500) DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_balance_patch_due` (`status`, `apply_at`),
    CONSTRAINT `fk_patch_author` FOREIGN KEY (`author_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_reviewer` FOREIGN KEY (`reviewer_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_applied_by` FOREIGN KEY (`applied_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_patch_rollback` FOREIGN KEY (`rollback_of`) REFERENCES `balance_patch` (`id`),
    CONSTRAINT `ck_patch_status` CHECK (`status` IN ('DRAFT', 'REVIEW', 'REJECTED', 'SCHEDULED', 'APPLIED', 'ROLLED_BACK', 'FAILED', 'CANCELLED'))
) ENGINE=InnoDB;

CREATE TABLE `balance_patch_change` (
    `patch_id` BIGINT NOT NULL,
    `target` VARCHAR(140) NOT NULL COMMENT 'config:<key>, song:<id>:<column>, gig:<id>:<column>',
    `old_value` VARCHAR(1024) NOT NULL COMMENT '초안을 만들 때의 값. 적용할 때 다르면 멈춘다',
    `new_value` VARCHAR(1024) NOT NULL,
    PRIMARY KEY (`patch_id`, `target`),
    CONSTRAINT `fk_patch_change` FOREIGN KEY (`patch_id`) REFERENCES `balance_patch` (`id`)
) ENGINE=InnoDB;

-- Mail or notice to many agencies at once.
CREATE TABLE `ops_campaign` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `kind` VARCHAR(8) NOT NULL,
    `title` VARCHAR(100) NOT NULL COMMENT '우편 제목 또는 공지 첫 문장',
    `body` VARCHAR(380) NOT NULL DEFAULT '' COMMENT '공지 본문. 우편에는 쓰지 않는다',
    `currency_amount` BIGINT NOT NULL DEFAULT 0,
    `item_id` BIGINT DEFAULT NULL,
    `item_qty` INT NOT NULL DEFAULT 0,
    `segment` VARCHAR(1000) NOT NULL COMMENT '대상 조건 (JSON)',
    `reason` VARCHAR(500) NOT NULL,
    `status` VARCHAR(10) NOT NULL DEFAULT 'SCHEDULED',
    `send_at` TIMESTAMP NOT NULL,
    `target_count` INT NOT NULL DEFAULT 0,
    `sent_count` INT NOT NULL DEFAULT 0,
    `author_id` BIGINT NOT NULL,
    `finished_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    KEY `idx_ops_campaign_due` (`status`, `send_at`),
    CONSTRAINT `fk_campaign_author` FOREIGN KEY (`author_id`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `fk_campaign_item` FOREIGN KEY (`item_id`) REFERENCES `item` (`id`),
    CONSTRAINT `ck_campaign_kind` CHECK (`kind` IN ('MAIL', 'NOTICE')),
    CONSTRAINT `ck_campaign_status` CHECK (`status` IN ('SCHEDULED', 'SENDING', 'DONE', 'CANCELLED')),
    CONSTRAINT `ck_campaign_gift` CHECK (`kind` = 'NOTICE' OR `currency_amount` > 0 OR `item_qty` > 0)
) ENGINE=InnoDB;

-- The recipient list is fixed when sending starts. Its id is the mail source, so a retry never sends twice.
CREATE TABLE `ops_campaign_target` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `campaign_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `sent` BOOLEAN NOT NULL DEFAULT FALSE,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_campaign_target` (`campaign_id`, `agency_id`),
    KEY `idx_campaign_unsent` (`campaign_id`, `sent`, `id`),
    CONSTRAINT `fk_campaign_target` FOREIGN KEY (`campaign_id`) REFERENCES `ops_campaign` (`id`),
    CONSTRAINT `fk_campaign_target_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`)
) ENGINE=InnoDB;

-- Suspicious behaviour found by the detector. A person decides; nothing is sanctioned automatically.
CREATE TABLE `ops_risk_case` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `user_id` BIGINT NOT NULL,
    `kind` VARCHAR(24) NOT NULL,
    `score` INT NOT NULL COMMENT '0~100',
    `evidence` VARCHAR(1000) NOT NULL COMMENT 'JSON',
    `status` VARCHAR(10) NOT NULL DEFAULT 'OPEN',
    `hits` INT NOT NULL DEFAULT 1,
    `first_seen_at` TIMESTAMP NOT NULL,
    `last_seen_at` TIMESTAMP NOT NULL,
    `closed_at` TIMESTAMP NULL DEFAULT NULL,
    `closed_by` BIGINT DEFAULT NULL,
    `close_note` VARCHAR(500) DEFAULT NULL,
    `open_user_id` BIGINT GENERATED ALWAYS AS (CASE WHEN `status` = 'OPEN' THEN `user_id` ELSE NULL END) STORED,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_risk_open` (`open_user_id`, `kind`),
    KEY `idx_risk_user` (`user_id`, `last_seen_at`),
    CONSTRAINT `fk_risk_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_risk_admin` FOREIGN KEY (`closed_by`) REFERENCES `admin_user` (`id`),
    CONSTRAINT `ck_risk_status` CHECK (`status` IN ('OPEN', 'DISMISSED', 'SANCTIONED'))
) ENGINE=InnoDB;

-- Everything an operator changes, in one chain: hash = SHA-256(previous hash + this row). Editing or deleting an old
-- row breaks every hash after it, and the console can check the whole chain.
CREATE TABLE `ops_audit` (
    `id` BIGINT NOT NULL,
    `at` TIMESTAMP(3) NOT NULL,
    `admin_id` BIGINT DEFAULT NULL COMMENT 'NULL이면 예약 작업',
    `action` VARCHAR(40) NOT NULL,
    `target_type` VARCHAR(24) NOT NULL,
    `target_id` VARCHAR(64) NOT NULL,
    `summary` VARCHAR(300) NOT NULL,
    `detail` TEXT NOT NULL COMMENT 'JSON',
    `prev_hash` CHAR(64) NOT NULL,
    `hash` CHAR(64) NOT NULL,
    PRIMARY KEY (`id`),
    KEY `idx_ops_audit_target` (`target_type`, `target_id`),
    KEY `idx_ops_audit_admin` (`admin_id`, `id`),
    CONSTRAINT `fk_ops_audit_admin` FOREIGN KEY (`admin_id`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- The end of the chain. Locking this row keeps ids gapless and the order single.
CREATE TABLE `ops_audit_head` (
    `one` TINYINT NOT NULL DEFAULT 1,
    `last_id` BIGINT NOT NULL,
    `last_hash` CHAR(64) NOT NULL,
    PRIMARY KEY (`one`),
    CONSTRAINT `ck_ops_audit_head` CHECK (`one` = 1)
) ENGINE=InnoDB;
INSERT INTO `ops_audit_head` (`last_id`, `last_hash`) VALUES (0, REPEAT('0', 64));

-- 앱 사용 기록과 트래픽. 유저가 입력한 글자는 저장하지 않는다.
CREATE TABLE `play_session` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `client_key` CHAR(32) NOT NULL COMMENT '앱이 만든 세션 번호(UUID)',
    `user_id` BIGINT NOT NULL,
    `platform` VARCHAR(12) NOT NULL,
    `app_version` VARCHAR(16) NOT NULL,
    `device` VARCHAR(60) NOT NULL DEFAULT '',
    `os` VARCHAR(60) NOT NULL DEFAULT '',
    `started_at` TIMESTAMP(3) NOT NULL,
    `last_at` TIMESTAMP(3) NOT NULL COMMENT '마지막으로 소식이 온 시각',
    `play_ms` BIGINT NOT NULL DEFAULT 0 COMMENT '앱이 앞에 떠 있던 시간',
    `foreground` BOOLEAN NOT NULL DEFAULT TRUE,
    `screen` VARCHAR(40) NOT NULL DEFAULT '' COMMENT '지금(끝났다면 마지막) 화면',
    `last_seq` INT NOT NULL DEFAULT 0 COMMENT '저장한 마지막 사건 번호. 다시 온 묶음을 거른다',
    `screens` INT NOT NULL DEFAULT 0,
    `taps` INT NOT NULL DEFAULT 0,
    `api_errors` INT NOT NULL DEFAULT 0,
    `exceptions` INT NOT NULL DEFAULT 0,
    `crashed` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '앱이 앞에 떠 있다가 종료 신호 없이 끊겼다',
    `start_ms` INT DEFAULT NULL COMMENT '앱을 켜서 첫 화면까지 걸린 시간',
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_play_session_key` (`client_key`),
    KEY `idx_play_session_user` (`user_id`, `started_at`),
    KEY `idx_play_session_started` (`started_at`),
    KEY `idx_play_session_last` (`last_at`),
    CONSTRAINT `fk_play_session_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`)
) ENGINE=InnoDB;

-- Raw events, deleted after 30 days. The meaning of ms, value and extra depends on the kind:
--   SCREEN     name = screen opened, prev = screen left, ms = time spent on the screen left
--   TAP        name = button, prev = screen, detail = its caption
--   API_ERROR  name = method and path, prev = screen, value = status (0: no connection), ms = waited, detail = code
--   EXCEPTION  name = type and message, prev = screen, detail = stack
--   PERF       name = screen, value = frames per second, ms = longest frame, extra = memory in MB
--   NET        name = 'api', value = calls, ms = average time the player waited for an answer
--   GUIDE      name = tutorial step reached, prev = step before, ms = time spent on the step before
--   START, PAUSE, RESUME, END, CRASH   the app itself; START ms = time from launch to the first screen
CREATE TABLE `play_event` (
    `session_id` BIGINT NOT NULL,
    `seq` INT NOT NULL,
    `at` TIMESTAMP(3) NOT NULL,
    `kind` VARCHAR(10) NOT NULL,
    `name` VARCHAR(120) NOT NULL,
    `prev` VARCHAR(40) NOT NULL DEFAULT '',
    `ms` INT DEFAULT NULL,
    `value` DOUBLE DEFAULT NULL,
    `extra` INT DEFAULT NULL,
    `detail` VARCHAR(2000) DEFAULT NULL,
    PRIMARY KEY (`session_id`, `seq`),
    KEY `idx_play_event_kind` (`kind`, `at`),
    KEY `idx_play_event_at` (`at`),
    CONSTRAINT `fk_play_event_session` FOREIGN KEY (`session_id`) REFERENCES `play_session` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- ops_minute split three ways. One row per minute, server, dimension and name that had requests. Deleted after 60 days.
CREATE TABLE `ops_traffic` (
    `minute_at` TIMESTAMP NOT NULL,
    `instance` VARCHAR(64) NOT NULL,
    `dim` VARCHAR(8) NOT NULL COMMENT 'CHANNEL, CLIENT, STATUS',
    `name` VARCHAR(40) NOT NULL,
    `requests` INT NOT NULL,
    `client_errors` INT NOT NULL,
    `server_errors` INT NOT NULL,
    `p95_ms` DOUBLE NOT NULL,
    `bytes_in` BIGINT NOT NULL,
    `bytes_out` BIGINT NOT NULL,
    PRIMARY KEY (`dim`, `minute_at`, `instance`, `name`),
    KEY `idx_ops_traffic_minute` (`minute_at`),
    CONSTRAINT `ck_ops_traffic_dim` CHECK (`dim` IN ('CHANNEL', 'CLIENT', 'STATUS'))
) ENGINE=InnoDB;

-- AI 매니저 (FR-021). 기획사 · 한국 날짜별 질문 수와 토큰 · 비용. 질문을 AI에 보내기 전에 1을 예약하고, AI가 실패하면 돌려준다.
CREATE TABLE `ai_usage` (
    `agency_id` BIGINT NOT NULL,
    `day` DATE NOT NULL,
    `questions` INT NOT NULL DEFAULT 0,
    `input_tokens` BIGINT NOT NULL DEFAULT 0,
    `output_tokens` BIGINT NOT NULL DEFAULT 0,
    `cache_read_tokens` BIGINT NOT NULL DEFAULT 0,
    `cost_micros` BIGINT NOT NULL DEFAULT 0 COMMENT 'USD × 1,000,000',
    PRIMARY KEY (`agency_id`, `day`),
    KEY `idx_ai_usage_day` (`day`),
    CONSTRAINT `fk_ai_usage_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- AI 답변 평가 (좋아요 1 · 아쉬워요 -1). 질문 글자는 AI 서비스의 추적 저장소에만 30일 둔다.
CREATE TABLE `ai_feedback` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `trace_id` VARCHAR(64) NOT NULL,
    `score` TINYINT NOT NULL,
    `reason` VARCHAR(200) DEFAULT NULL,
    `created_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_ai_feedback_trace` (`agency_id`, `trace_id`),
    KEY `idx_ai_feedback_created` (`created_at`),
    CONSTRAINT `fk_ai_feedback_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`) ON DELETE CASCADE,
    CONSTRAINT `ck_ai_feedback_score` CHECK (`score` IN (-1, 1))
) ENGINE=InnoDB;

-- 여러 행에 걸친 게임 규칙
-- 계정/기획사와 기본 시설 3종, 아티스트와 세션별 경험치 6행은 각각 생성 트랜잭션에서 함께 등록한다.
-- 장르의 세션 4개, 곡별 스템 8개(4세션 × 소리 2단계), 경매 회차별 출품 3개는 마스터 등록·회차 개설 시 검증한다.
-- 훈련 완료 시 artist_skill.limit_rank의 끝을 넘지 않게 exp와 훈련 결과(after_exp)를 함께 갱신한다.
-- 발매 시 4세션과 곡별 평점·매출 기준을 검사해 release와 unlocked_song을 함께 기록한다.
-- 우편 수령은 claimed_at IS NULL 조건으로 1행을 갱신한 경우에만 같은 트랜잭션에서 지급한다.
-- 재화 차감은 currency >= 차감액 조건으로 갱신하고 같은 트랜잭션에서 원장에 기록한다.
-- trend_daily는 보류 상태이며, chart_entry.genre_id = 0은 전체 차트를 뜻한다. 빌보드 차트(FR-013)도 보류라 chart_entry는 다음 범위에서 채운다.
-- 아티스트 한 명은 훈련 · 제작 · 일감 중 하나만 한다: artist.status를 IDLE에서만 바꾸는 조건부 갱신으로 막는다.
-- 연습석 · 녹음 부스 수는 시설 레벨(game_config)로 정하고, 진행 중인 training · production · 부스를 쓰는 gig_assignment 수로 검사한다.
-- 같은 장르 연속 발매 감소(D-13)는 release.released_at · genre_id로 최근 발매 수를 세어 계산한다.
-- 돌아온 사이 요약(SCR-027): notification.created_at > 갱신 전 last_login_at 인 알림과 claimed_at IS NULL 인 우편을 읽은 뒤 last_login_at을 갱신한다.
-- release, rank, key는 MySQL 예약어라 역따옴표로 감쌌다. 서버 코드(JPA 등)에서도 따옴표 처리가 필요하다.
