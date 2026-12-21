-- Apply as the schema owner before enabling the HUD goal cache. Stop traffic while installing
-- or restoring data. TRUNCATE and DDL bypass triggers, so reinstall after such operations.
-- Row zero versions the shared catalogue. Positive keys are independent agency revisions.
CREATE TABLE IF NOT EXISTS hud_goal_revision (
    agency_id BIGINT NOT NULL PRIMARY KEY,
    revision CHAR(36) CHARACTER SET ascii COLLATE ascii_bin NOT NULL
) ENGINE=InnoDB;
INSERT INTO hud_goal_revision (agency_id, revision) VALUES (0, UUID())
ON DUPLICATE KEY UPDATE revision = UUID();

CREATE TRIGGER IF NOT EXISTS hud_goal_song_insert AFTER INSERT ON song
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_song_update AFTER UPDATE ON song
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_song_delete AFTER DELETE ON song
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;

CREATE TRIGGER IF NOT EXISTS hud_goal_genre_insert AFTER INSERT ON genre
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_genre_update AFTER UPDATE ON genre
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_genre_delete AFTER DELETE ON genre
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;

CREATE TRIGGER IF NOT EXISTS hud_goal_genre_session_insert AFTER INSERT ON genre_session
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_genre_session_update AFTER UPDATE ON genre_session
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
CREATE TRIGGER IF NOT EXISTS hud_goal_genre_session_delete AFTER DELETE ON genre_session
FOR EACH ROW UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;

CREATE TRIGGER IF NOT EXISTS hud_goal_unlocked_song_insert AFTER INSERT ON unlocked_song
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision) VALUES (NEW.agency_id, UUID())
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_unlocked_song_update AFTER UPDATE ON unlocked_song
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT owners.id, UUID()
FROM (SELECT OLD.agency_id AS id UNION SELECT NEW.agency_id) owners
WHERE OLD.agency_id <> NEW.agency_id OR OLD.song_id <> NEW.song_id
ORDER BY owners.id
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_unlocked_song_delete AFTER DELETE ON unlocked_song
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision) VALUES (OLD.agency_id, UUID())
ON DUPLICATE KEY UPDATE revision = UUID();

-- Changing a job does not affect the score. Transfers, acquiring a member and discarding do.
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_insert AFTER INSERT ON artist
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT NEW.owner_agency_id, UUID() FROM DUAL WHERE NEW.owner_agency_id IS NOT NULL
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_update AFTER UPDATE ON artist
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT owners.id, UUID()
FROM (SELECT OLD.owner_agency_id AS id UNION SELECT NEW.owner_agency_id) owners
WHERE owners.id IS NOT NULL
  AND (NOT (OLD.owner_agency_id <=> NEW.owner_agency_id) OR OLD.id <> NEW.id
       OR (OLD.status = 'DISCARDED') <> (NEW.status = 'DISCARDED'))
ORDER BY owners.id
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_delete AFTER DELETE ON artist
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT OLD.owner_agency_id, UUID() FROM DUAL WHERE OLD.owner_agency_id IS NOT NULL
ON DUPLICATE KEY UPDATE revision = UUID();

-- Unowned artists will invalidate the new owner's entry on acquisition.
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_skill_insert AFTER INSERT ON artist_skill
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT owner_agency_id, UUID() FROM artist WHERE id = NEW.artist_id AND owner_agency_id IS NOT NULL
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_skill_update AFTER UPDATE ON artist_skill
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT owner_agency_id, UUID() FROM artist
WHERE id IN (OLD.artist_id, NEW.artist_id) AND owner_agency_id IS NOT NULL
  AND (OLD.artist_id <> NEW.artist_id OR OLD.session_id <> NEW.session_id OR OLD.exp <> NEW.exp)
GROUP BY owner_agency_id
ORDER BY owner_agency_id
ON DUPLICATE KEY UPDATE revision = UUID();
CREATE TRIGGER IF NOT EXISTS hud_goal_artist_skill_delete AFTER DELETE ON artist_skill
FOR EACH ROW INSERT INTO hud_goal_revision (agency_id, revision)
SELECT owner_agency_id, UUID() FROM artist WHERE id = OLD.artist_id AND owner_agency_id IS NOT NULL
ON DUPLICATE KEY UPDATE revision = UUID();

-- Rotate the catalogue key after every installation, including restored snapshots.
UPDATE hud_goal_revision SET revision = UUID() WHERE agency_id = 0;
