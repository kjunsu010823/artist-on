-- D-16, D-17. Facility arrays are indexed by destination level, including the initial Lv.1.
INSERT INTO `game_config` (`key`, `value`) VALUES
    ('training.seconds', '300'),
    ('training.cost', '50'),
    ('training.exp', '80'),
    ('facility.practice.seats', '2,3,4'),
    ('facility.practice.efficiency', '1.0,1.25,1.5'),
    ('facility.office.cost', '0,600,1800'),
    ('facility.office.requiredLevel', '1,2,3'),
    ('facility.practice.cost', '0,900,2200'),
    ('facility.practice.requiredLevel', '1,3,4'),
    ('facility.studio.cost', '0,1000,2500'),
    ('facility.studio.requiredLevel', '1,3,4');

CREATE INDEX idx_training_due ON training (status, ends_at);
