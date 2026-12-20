-- AI manager for ARTIST ON (docs/07-tech/ai-manager.md 15, ADR-027). ARTIST ON has no accounts, so the unit is an app
-- install: the app sends a random install id once, we keep only its SHA-256 and give back a 30-day token.

CREATE TABLE `ai_install` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `install_hash` CHAR(64) NOT NULL COMMENT 'SHA-256 of the install id; the id itself is never stored',
    `created_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    `last_seen_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_ai_install_hash` (`install_hash`),
    KEY `idx_ai_install_seen` (`last_seen_at`)
) ENGINE=InnoDB;

-- Same shape and rules as ai_usage (reserve before the AI call, give back on failure), keyed by install.
CREATE TABLE `ai_install_usage` (
    `install_id` BIGINT NOT NULL,
    `day` DATE NOT NULL,
    `questions` INT NOT NULL DEFAULT 0,
    `input_tokens` BIGINT NOT NULL DEFAULT 0,
    `output_tokens` BIGINT NOT NULL DEFAULT 0,
    `cache_read_tokens` BIGINT NOT NULL DEFAULT 0,
    `cost_micros` BIGINT NOT NULL DEFAULT 0 COMMENT 'USD × 1,000,000',
    PRIMARY KEY (`install_id`, `day`),
    KEY `idx_ai_install_usage_day` (`day`),
    CONSTRAINT `fk_ai_install_usage_install` FOREIGN KEY (`install_id`) REFERENCES `ai_install` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- Token issues per client address per hour. A new install id is free to make, so this is the second wall (AI-6).
CREATE TABLE `ai_install_issue` (
    `ip_hash` CHAR(64) NOT NULL,
    `hour_start` DATETIME NOT NULL,
    `issued` INT NOT NULL DEFAULT 0,
    PRIMARY KEY (`ip_hash`, `hour_start`),
    KEY `idx_ai_install_issue_hour` (`hour_start`)
) ENGINE=InnoDB;

-- The daily cost cap (ai.daily.cost.usd) now counts both games: AiUsage.dayCostMicros adds ai_install_usage.
INSERT INTO `game_config` (`key`, `value`) VALUES
    ('ai.artiston.daily.questions', '10'),
    ('ai.artiston.session.per.ip.hour', '20');
