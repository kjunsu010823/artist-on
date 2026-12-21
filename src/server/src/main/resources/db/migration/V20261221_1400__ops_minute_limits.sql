-- QA-D-002: every process (api colors and the worker) writes its own minute row, and the worker's alert rules read the
-- rows instead of their own memory. These are the parts of a rule's value that were only in memory: the limits that
-- turn heap and pool use into a percentage, and the ERROR log lines of that minute. Expand-only: older code leaves
-- the defaults.
ALTER TABLE `ops_minute`
    ADD COLUMN `heap_max_mb` INT NOT NULL DEFAULT 0,
    ADD COLUMN `db_max` INT NOT NULL DEFAULT 0,
    ADD COLUMN `error_logs` INT NOT NULL DEFAULT 0 COMMENT '그 1분 동안 이 프로세스의 ERROR 로그 수';
