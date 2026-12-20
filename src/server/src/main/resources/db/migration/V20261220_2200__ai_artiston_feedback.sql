-- Thumbs up / down on an ARTIST ON answer (decisions-pending P-15). Same shape as ai_feedback with an install instead
-- of an agency. The question text stays in the AI service's trace store (30 days); rows go with their install.
CREATE TABLE `ai_install_feedback` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `install_id` BIGINT NOT NULL,
    `trace_id` VARCHAR(64) NOT NULL,
    `score` TINYINT NOT NULL,
    `reason` VARCHAR(200) DEFAULT NULL,
    `created_at` TIMESTAMP(3) NOT NULL DEFAULT CURRENT_TIMESTAMP(3),
    PRIMARY KEY (`id`),
    UNIQUE KEY `uk_ai_install_feedback_trace` (`install_id`, `trace_id`),
    KEY `idx_ai_install_feedback_created` (`created_at`),
    CONSTRAINT `fk_ai_install_feedback_install` FOREIGN KEY (`install_id`) REFERENCES `ai_install` (`id`) ON DELETE CASCADE,
    CONSTRAINT `ck_ai_install_feedback_score` CHECK (`score` IN (-1, 1))
) ENGINE=InnoDB;
