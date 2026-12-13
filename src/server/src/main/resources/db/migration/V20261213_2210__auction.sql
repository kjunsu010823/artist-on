-- FR-012. One advance notice per round, even when API requests and the job overlap.
ALTER TABLE auction_round
    ADD COLUMN notice_sent_at TIMESTAMP NULL DEFAULT NULL COMMENT '개장 예고를 발행한 시각',
    ADD KEY idx_auction_round_status_open (status, opens_at);

-- Duration and extension values must also satisfy the constraints on auction_round.
INSERT INTO game_config (`key`, `value`) VALUES
    ('auction.hours', '0,9,14,19'),
    ('auction.duration.seconds', '600'),
    ('auction.notice.seconds', '300'),
    ('auction.grade.weights', '20,50,30'),
    ('auction.start.S', '1500'),
    ('auction.start.A', '900'),
    ('auction.start.B', '500'),
    ('auction.bid.min', '50'),
    ('auction.bid.percent', '5'),
    ('auction.extend.window.seconds', '30'),
    ('auction.extend.seconds', '30'),
    ('auction.extend.max', '5');
