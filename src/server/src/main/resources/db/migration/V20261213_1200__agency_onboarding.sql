-- Agency creation (FR-001, SCR-020). Owner: Junsu.
-- Banned words are a placeholder list until D-54 is decided: matched case-insensitively anywhere in the name.
INSERT INTO `game_config` (`key`, `value`) VALUES
    ('agency.start.currency', '600'),
    ('agency.name.banned', '운영자,관리자,운영팀,admin,gm,음악타이쿤,시발,씨발,병신,개새');
