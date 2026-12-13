-- FR-017. Skipping the guide must preserve the free first production.
ALTER TABLE `agency`
    ADD COLUMN `tutorial_skipped_at` TIMESTAMP NULL DEFAULT NULL COMMENT '첫 발매 안내를 건너뛴 시각'
    AFTER `tutorial_done_at`;
