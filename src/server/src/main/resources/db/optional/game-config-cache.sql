-- Install once as the database owner, before turning on game.rules.mode=local or redis.
-- Only for game_config. All DML, including direct SQL, switches revision in the same transaction.
-- No DDL/TRUNCATE while caching. Reinstall after a restore, before accepting traffic.
CREATE TABLE IF NOT EXISTS game_config_revision (
    singleton TINYINT NOT NULL PRIMARY KEY CHECK (singleton = 1),
    revision CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL
) ENGINE=InnoDB;
INSERT INTO game_config_revision (singleton, revision) VALUES (1, UUID())
ON DUPLICATE KEY UPDATE revision = UUID();

CREATE TRIGGER IF NOT EXISTS game_config_revision_insert AFTER INSERT ON game_config
FOR EACH ROW UPDATE game_config_revision SET revision = UUID() WHERE singleton = 1;
CREATE TRIGGER IF NOT EXISTS game_config_revision_update AFTER UPDATE ON game_config
FOR EACH ROW UPDATE game_config_revision SET revision = UUID() WHERE singleton = 1;
CREATE TRIGGER IF NOT EXISTS game_config_revision_delete AFTER DELETE ON game_config
FOR EACH ROW UPDATE game_config_revision SET revision = UUID() WHERE singleton = 1;

-- Never reuse an earlier snapshot after installation, even when restoring an existing database.
UPDATE game_config_revision SET revision = UUID() WHERE singleton = 1;
