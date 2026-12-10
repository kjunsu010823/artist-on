-- 음악 타이쿤 DB 스키마 | MySQL 8.4 / InnoDB
-- 기준 문서: docs/05-data/erd.md (테이블·컬럼 설명, 처리 흐름, 사용처). 대표 산출물: 저장소 맨 앞의 ERD.mwb (MySQL Workbench 모델)
-- 그림: docs/05-data/erd/ (ERD-workbench.png = Workbench 화면, ERD.png · ERD.svg = 굵은 선 전체 ERD, 도메인별 그림)
-- 다시 만들기: tools/erd 에서 npm run build (그림), npm run mwb (ERD.mwb, Workbench 8.0 필요)
-- 테이블 29개. 보류 중인 trend_daily(ENT-26)는 만들지 않는다.
-- 모든 테이블에 created_at이 있다. 시각은 서버 기준(한국 시간)으로 저장한다.
-- Workbench에서는 ERD.mwb를 연다. Workbench 8.0의 Reverse Engineer MySQL Create Script는 생성 컬럼(GENERATED)이 있는
-- training · production · bid를 읽지 못하므로, ERD.mwb는 tools/erd/workbench_build.py가 생성 컬럼을 따로 넣어 만든다.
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
    `tier` INT NOT NULL,
    `title` VARCHAR(150) NOT NULL,
    `required_score` INT NOT NULL,
    `required_revenue` BIGINT NOT NULL,
    `full_mix_key` VARCHAR(255) NOT NULL,
    `reward_video_key` VARCHAR(255) DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    CONSTRAINT `fk_song_genre` FOREIGN KEY (`genre_id`) REFERENCES `genre` (`id`),
    CONSTRAINT `ck_song_tier` CHECK (`tier` >= 1),
    CONSTRAINT `ck_song_unlock_thresholds` CHECK (`required_score` >= 0 AND `required_revenue` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `song_stem` (
    `song_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `audio_key` VARCHAR(255) NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`song_id`, `session_id`),
    CONSTRAINT `fk_song_stem_song` FOREIGN KEY (`song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `fk_song_stem_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`)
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
    CONSTRAINT `ck_account_status` CHECK (`status` IN ('ACTIVE', 'SUSPENDED'))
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
    `true_ending_at` TIMESTAMP NULL DEFAULT NULL,
    `best_chart_rank` INT DEFAULT NULL,
    `version` INT NOT NULL DEFAULT 0,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_agency_user` (`user_id`),
    UNIQUE KEY `uq_agency_name` (`name`),
    CONSTRAINT `fk_agency_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`),
    CONSTRAINT `fk_agency_bgm` FOREIGN KEY (`current_bgm_song_id`) REFERENCES `song` (`id`),
    CONSTRAINT `ck_agency_name_length` CHECK (CHAR_LENGTH(`name`) BETWEEN 2 AND 12),
    CONSTRAINT `ck_agency_currency` CHECK (`currency` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `facility` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `type` VARCHAR(16) NOT NULL,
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
    CONSTRAINT `ck_artist_status` CHECK (`status` IN ('IDLE', 'TRAINING', 'PRODUCING'))
) ENGINE=InnoDB;

CREATE TABLE `artist_skill` (
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `proficiency` INT NOT NULL,
    `cap` INT NOT NULL COMMENT '세션별 성장 한계',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`artist_id`, `session_id`),
    CONSTRAINT `fk_artist_skill_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_artist_skill_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_artist_skill_proficiency` CHECK (`proficiency` BETWEEN 0 AND `cap` AND `cap` <= 100)
) ENGINE=InnoDB;

CREATE TABLE `recruit_candidate` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `agency_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `cost` BIGINT NOT NULL,
    `required_level` INT NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'OPEN',
    `expires_at` TIMESTAMP NULL DEFAULT NULL COMMENT '후보 갱신 주기가 정해지면 사용',
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_recruit_candidate_artist` (`artist_id`),
    CONSTRAINT `fk_recruit_candidate_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_recruit_candidate_agency` FOREIGN KEY (`agency_id`) REFERENCES `agency` (`id`),
    CONSTRAINT `ck_recruit_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_recruit_status` CHECK (`status` IN ('OPEN', 'RECRUITED', 'EXPIRED'))
) ENGINE=InnoDB;

CREATE TABLE `training` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `artist_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `before_value` INT NOT NULL,
    `after_value` INT DEFAULT NULL COMMENT '훈련 완료 처리 시 해당 숙련도의 cap 이내로 기록',
    `cost` BIGINT NOT NULL,
    `started_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    `ends_at` TIMESTAMP NOT NULL,
    `status` VARCHAR(16) NOT NULL DEFAULT 'IN_PROGRESS',
    `active_artist_id` BIGINT GENERATED ALWAYS AS
        (CASE WHEN `status` = 'IN_PROGRESS' THEN `artist_id` ELSE NULL END) STORED,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_training_active_artist` (`active_artist_id`),
    CONSTRAINT `fk_training_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `fk_training_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `ck_training_status` CHECK (`status` IN ('IN_PROGRESS', 'COMPLETED')),
    CONSTRAINT `ck_training_values` CHECK (`before_value` >= 0 AND (`after_value` IS NULL OR `after_value` >= `before_value`)),
    CONSTRAINT `ck_training_result` CHECK (`status` <> 'COMPLETED' OR `after_value` IS NOT NULL),
    CONSTRAINT `ck_training_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_training_time` CHECK (`ends_at` >= `started_at`)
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
    CONSTRAINT `ck_production_status` CHECK (`status` IN ('IN_PROGRESS', 'DONE', 'RELEASED')),
    CONSTRAINT `ck_production_cost` CHECK (`cost` >= 0),
    CONSTRAINT `ck_production_time` CHECK (`ends_at` >= `started_at`)
) ENGINE=InnoDB;

CREATE TABLE `production_slot` (
    `production_id` BIGINT NOT NULL,
    `session_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
    `proficiency_snapshot` INT NOT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`production_id`, `session_id`),
    UNIQUE KEY `uq_production_slot_artist` (`production_id`, `artist_id`),
    CONSTRAINT `fk_production_slot_production` FOREIGN KEY (`production_id`) REFERENCES `production` (`id`),
    CONSTRAINT `fk_production_slot_session` FOREIGN KEY (`session_id`) REFERENCES `session` (`id`),
    CONSTRAINT `fk_production_slot_artist` FOREIGN KEY (`artist_id`) REFERENCES `artist` (`id`),
    CONSTRAINT `ck_production_slot_proficiency` CHECK (`proficiency_snapshot` >= 0)
) ENGINE=InnoDB;

CREATE TABLE `release` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `production_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `genre_id` BIGINT NOT NULL,
    `title` VARCHAR(255) NOT NULL COMMENT '제목 생략 시 발매 처리에서 자동 생성',
    `cover_key` VARCHAR(255) NOT NULL COMMENT '장르별 커버 프리셋 중 하나',
    `filled_sessions` INT NOT NULL,
    `score` INT NOT NULL,
    `revenue` BIGINT NOT NULL,
    `trend_bonus_rate` INT NULL,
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
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_auction_round_opens` (`opens_at`),
    CONSTRAINT `ck_auction_round_status` CHECK (`status` IN ('SCHEDULED', 'OPEN', 'SETTLING', 'CLOSED')),
    CONSTRAINT `ck_auction_round_duration` CHECK (TIMESTAMPDIFF(SECOND, `opens_at`, `closes_at`) = 600)
) ENGINE=InnoDB;

CREATE TABLE `auction_lot` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `round_id` BIGINT NOT NULL,
    `artist_id` BIGINT NOT NULL,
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
    CONSTRAINT `ck_auction_lot_prices` CHECK (`start_price` >= 0 AND `current_price` >= 0),
    CONSTRAINT `ck_auction_lot_status` CHECK (`status` IN ('OPEN', 'SOLD', 'UNSOLD'))
) ENGINE=InnoDB;

CREATE TABLE `bid` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `lot_id` BIGINT NOT NULL,
    `round_id` BIGINT NOT NULL,
    `agency_id` BIGINT NOT NULL,
    `amount` BIGINT NOT NULL,
    `status` VARCHAR(16) NOT NULL,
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
    `role` VARCHAR(40) NOT NULL,
    `last_login_at` TIMESTAMP NULL DEFAULT NULL,
    `created_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_admin_user_login_id` (`login_id`)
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

-- 여러 행에 걸친 게임 규칙
-- 계정/기획사와 기본 시설 3종, 아티스트와 숙련도 6행은 각각 생성 트랜잭션에서 함께 등록한다.
-- 장르의 세션 4개, 곡별 스템 4개, 경매 회차별 출품 3개는 마스터 등록·회차 개설 시 검증한다.
-- 훈련 완료 시 해당 artist_skill의 cap을 확인하고 숙련도와 훈련 결과를 함께 갱신한다.
-- 발매 시 4세션과 곡별 평점·매출 기준을 검사해 release와 unlocked_song을 함께 기록한다.
-- 우편 수령은 claimed_at IS NULL 조건으로 1행을 갱신한 경우에만 같은 트랜잭션에서 지급한다.
-- 재화 차감은 currency >= 차감액 조건으로 갱신하고 같은 트랜잭션에서 원장에 기록한다.
-- trend_daily는 보류 상태이며, chart_entry.genre_id = 0은 전체 차트를 뜻한다.
-- 돌아온 사이 요약(SCR-027): notification.created_at > 갱신 전 last_login_at 인 알림과 claimed_at IS NULL 인 우편을 읽은 뒤 last_login_at을 갱신한다.
-- release, rank, key는 MySQL 예약어라 역따옴표로 감쌌다. 서버 코드(JPA 등)에서도 따옴표 처리가 필요하다.
