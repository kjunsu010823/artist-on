-- D-11 confirmed: a running production can be cancelled for half the cost back. Owner: Junsu.
ALTER TABLE `production` DROP CHECK `ck_production_status`;
ALTER TABLE `production` ADD CONSTRAINT `ck_production_status`
    CHECK (`status` IN ('IN_PROGRESS', 'DONE', 'RELEASED', 'CANCELLED'));

INSERT INTO `game_config` (`key`, `value`) VALUES ('production.cancel.refund', '0.5');
