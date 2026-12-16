-- Operations console (FR-015): live monitoring, alerts, balance patches, campaigns, risk cases and a hash-chained audit.
-- Owner: Junsu. Game tables are only read here, except for two indexes the time-range queries need.

CREATE INDEX `idx_currency_ledger_created` ON `currency_ledger` (`created_at`);
CREATE INDEX `idx_release_released` ON `release` (`released_at`);
CREATE INDEX `idx_production_due` ON `production` (`status`, `ends_at`);

ALTER TABLE `admin_user`
    ADD COLUMN `enabled` BOOLEAN NOT NULL DEFAULT TRUE COMMENT '끄면 발급된 토큰도 바로 막힌다';

-- Switches read on every player request (cached a few seconds): maintenance window and per-feature locks.
CREATE TABLE `ops_setting` (
    `key` VARCHAR(40) NOT NULL,
    `value` TEXT NOT NULL COMMENT 'JSON',
    `updated_by` BIGINT DEFAULT NULL,
    `updated_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`key`),
    CONSTRAINT `fk_ops_setting_admin` FOREIGN KEY (`updated_by`) REFERENCES `admin_user` (`id`)
) ENGINE=InnoDB;

-- One row per minute and server: the history behind the live charts. Deleted after 30 days.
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

INSERT INTO `ops_alert_rule` (`name`, `metric`, `comparator`, `threshold`, `for_seconds`, `severity`) VALUES
    ('서버 오류율 높음', 'http.error_rate', 'GT', 2, 60, 'CRIT'),
    ('응답이 느림 (p95)', 'http.p95', 'GT', 800, 120, 'WARN'),
    ('DB 커넥션 부족', 'db.pool_usage', 'GT', 90, 30, 'CRIT'),
    ('힙 메모리 높음', 'jvm.heap_usage', 'GT', 88, 120, 'WARN'),
    ('완료 작업 밀림', 'game.overdue_seconds', 'GT', 90, 30, 'CRIT'),
    ('재화 원장 불일치', 'economy.ledger_mismatch', 'GT', 0, 0, 'CRIT'),
    ('시간당 재화 순증 과다', 'economy.net_1h', 'GT', 200000, 300, 'WARN'),
    ('서버 오류 로그 급증', 'log.errors_5m', 'GT', 10, 0, 'WARN'),
    ('이상 행위 검토 대기', 'risk.open', 'GT', 5, 0, 'INFO');
