-- S-grade live auctions. The server's minimumBid remains authoritative.
UPDATE game_config SET `value` = '1000000' WHERE `key` = 'auction.start.S';
UPDATE game_config SET `value` = '50000' WHERE `key` = 'auction.bid.min';
UPDATE game_config SET `value` = '0' WHERE `key` = 'auction.bid.percent';

-- Reprice previews only. Never rewrite a live price, hold or completed award.
UPDATE auction_lot l JOIN auction_round r ON r.id = l.round_id
JOIN artist a ON a.id = l.artist_id
SET l.start_price = 1000000, l.current_price = 1000000, l.version = l.version + 1
WHERE r.status = 'SCHEDULED' AND l.top_bid_id IS NULL AND a.potential_grade = 'S';
