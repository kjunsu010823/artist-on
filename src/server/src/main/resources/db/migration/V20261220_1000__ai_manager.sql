-- AI manager (FR-021, docs/07-tech/ai-manager.md): streak penalty kept per release, daily usage and player feedback.

-- 1. The streak penalty applied at release time (0 · 10 · 20 · 30). The AI explains "why was revenue low?" from this
--    stored value instead of recomputing it, so the explanation always matches what the player got.
ALTER TABLE `release`
    ADD COLUMN `streak_penalty_percent` TINYINT UNSIGNED NOT NULL DEFAULT 0 COMMENT '발매 당시 같은 장르 연속 발매 감소율(%)' AFTER `revenue`;

-- Existing rows: count earlier releases of the same agency and genre inside the streak window, exactly as
-- ProductionService.release counts them (released_at > now - window), using the config that is live now.
UPDATE `release` r
JOIN (
    SELECT r1.id,
           LEAST(COUNT(r2.id) * CAST((SELECT `value` FROM game_config WHERE `key` = 'streak.step') AS DECIMAL(6, 4)),
                 CAST((SELECT `value` FROM game_config WHERE `key` = 'streak.max') AS DECIMAL(6, 4))) * 100 AS pct
    FROM `release` r1
    LEFT JOIN `release` r2
           ON r2.agency_id = r1.agency_id AND r2.genre_id = r1.genre_id
          AND (r2.released_at < r1.released_at OR (r2.released_at = r1.released_at AND r2.id < r1.id))
          AND r2.released_at > r1.released_at - INTERVAL CAST((SELECT `value` FROM game_config
                                                                WHERE `key` = 'streak.window.minutes') AS UNSIGNED) MINUTE
    GROUP BY r1.id
) x ON x.id = r.id
SET r.streak_penalty_percent = ROUND(x.pct);

-- 2. Questions per agency per day (Asia/Seoul date). questions is reserved before the AI call and given back when the
--    AI fails, so only answered questions count against the daily limit.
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

-- 3. Thumbs up / down on an answer. The question text itself stays in the AI service's trace store (30 days).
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

-- 4. Limits (D-83). The cost cap locks the AI channel for everyone when today's total reaches it.
INSERT INTO `game_config` (`key`, `value`) VALUES
    ('ai.daily.questions', '20'),
    ('ai.daily.cost.usd', '20.00');
