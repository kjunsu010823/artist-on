-- The listing retains its original session even when its new owner trains other skills.
ALTER TABLE auction_lot ADD COLUMN main_session_id BIGINT NULL COMMENT '출품 시 주력 세션' AFTER artist_id;

UPDATE auction_lot l
SET main_session_id = (SELECT sk.session_id FROM artist_skill sk
                       WHERE sk.artist_id = l.artist_id ORDER BY sk.exp DESC, sk.session_id LIMIT 1);

ALTER TABLE auction_lot
    MODIFY COLUMN main_session_id BIGINT NOT NULL COMMENT '출품 시 주력 세션',
    ADD CONSTRAINT fk_auction_lot_main_session FOREIGN KEY (main_session_id) REFERENCES `session` (id);
