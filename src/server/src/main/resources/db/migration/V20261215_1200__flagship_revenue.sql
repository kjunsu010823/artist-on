-- D-18: revenue is at most 1,200 (score 100 x 10 x 1.20 at agency Lv.5), so 1,300 could never be reached.
-- 1,050 needs score 92 at Lv.4 or score 90 at Lv.5. Owner: Junsu.
UPDATE `song` SET `required_revenue` = 1050 WHERE `is_flagship` = TRUE AND `required_revenue` = 1300;
