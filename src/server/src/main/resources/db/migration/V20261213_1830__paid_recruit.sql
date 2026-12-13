-- D-32. A batch gets the first new artist's monotonic ID. Keep historical contracts,
-- but only allow purchases from the agency's latest unexpired batch.
ALTER TABLE `recruit_candidate`
    ADD COLUMN `board_id` BIGINT DEFAULT NULL COMMENT '같이 교체되는 일반 후보 묶음 번호',
    MODIFY COLUMN `expires_at` TIMESTAMP NULL DEFAULT NULL COMMENT '일반 영입 후보의 교체 시각',
    ADD KEY `ix_recruit_board` (`agency_id`, `board_id`),
    ADD CONSTRAINT `ck_recruit_board` CHECK (
        `board_id` IS NULL OR
        (`selected_roll` IS NULL AND `expires_at` IS NOT NULL AND `cost` > 0)
    );

INSERT INTO `game_config` (`key`, `value`) VALUES
    ('facility.office.capacity', '3,4,6'),
    ('artist.recruit.minutes', '30'),
    ('artist.recruit.refresh.cost', '50'),
    ('artist.recruit.b.level', '2'),
    ('artist.recruit.c.exp', '60'),
    ('artist.recruit.b.exp', '120'),
    ('artist.recruit.c.cost', '250,300,350,400,400'),
    ('artist.recruit.b.cost', '450,500,550,600,600');
