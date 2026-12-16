-- What players do in the app and what traffic the server takes (FR-015): sessions, screens, taps, client errors and
-- frame rates sent by the game, and requests per minute by channel, client version and status.
-- Owner: Junsu. No personal data: a user id, the device model and names of screens and buttons, never typed text.

CREATE TABLE `play_session` (
    `id` BIGINT NOT NULL AUTO_INCREMENT,
    `client_key` CHAR(32) NOT NULL COMMENT '앱이 만든 세션 번호(UUID)',
    `user_id` BIGINT NOT NULL,
    `platform` VARCHAR(12) NOT NULL,
    `app_version` VARCHAR(16) NOT NULL,
    `device` VARCHAR(60) NOT NULL DEFAULT '',
    `os` VARCHAR(60) NOT NULL DEFAULT '',
    `started_at` TIMESTAMP(3) NOT NULL,
    `last_at` TIMESTAMP(3) NOT NULL COMMENT '마지막으로 소식이 온 시각',
    `play_ms` BIGINT NOT NULL DEFAULT 0 COMMENT '앱이 앞에 떠 있던 시간',
    `foreground` BOOLEAN NOT NULL DEFAULT TRUE,
    `screen` VARCHAR(40) NOT NULL DEFAULT '' COMMENT '지금(끝났다면 마지막) 화면',
    `last_seq` INT NOT NULL DEFAULT 0 COMMENT '저장한 마지막 사건 번호. 다시 온 묶음을 거른다',
    `screens` INT NOT NULL DEFAULT 0,
    `taps` INT NOT NULL DEFAULT 0,
    `api_errors` INT NOT NULL DEFAULT 0,
    `exceptions` INT NOT NULL DEFAULT 0,
    `crashed` BOOLEAN NOT NULL DEFAULT FALSE COMMENT '앱이 앞에 떠 있다가 종료 신호 없이 끊겼다',
    `start_ms` INT DEFAULT NULL COMMENT '앱을 켜서 첫 화면까지 걸린 시간',
    PRIMARY KEY (`id`),
    UNIQUE KEY `uq_play_session_key` (`client_key`),
    KEY `idx_play_session_user` (`user_id`, `started_at`),
    KEY `idx_play_session_started` (`started_at`),
    KEY `idx_play_session_last` (`last_at`),
    CONSTRAINT `fk_play_session_user` FOREIGN KEY (`user_id`) REFERENCES `user_account` (`id`)
) ENGINE=InnoDB;

-- Raw events, deleted after 30 days. The meaning of ms, value and extra depends on the kind:
--   SCREEN     name = screen opened, prev = screen left, ms = time spent on the screen left
--   TAP        name = button, prev = screen, detail = its caption
--   API_ERROR  name = method and path, prev = screen, value = status (0: no connection), ms = waited, detail = code
--   EXCEPTION  name = type and message, prev = screen, detail = stack
--   PERF       name = screen, value = frames per second, ms = longest frame, extra = memory in MB
--   NET        name = 'api', value = calls, ms = average time the player waited for an answer
--   GUIDE      name = tutorial step reached, prev = step before, ms = time spent on the step before
--   START, PAUSE, RESUME, END, CRASH   the app itself; START ms = time from launch to the first screen
CREATE TABLE `play_event` (
    `session_id` BIGINT NOT NULL,
    `seq` INT NOT NULL,
    `at` TIMESTAMP(3) NOT NULL,
    `kind` VARCHAR(10) NOT NULL,
    `name` VARCHAR(120) NOT NULL,
    `prev` VARCHAR(40) NOT NULL DEFAULT '',
    `ms` INT DEFAULT NULL,
    `value` DOUBLE DEFAULT NULL,
    `extra` INT DEFAULT NULL,
    `detail` VARCHAR(2000) DEFAULT NULL,
    PRIMARY KEY (`session_id`, `seq`),
    KEY `idx_play_event_kind` (`kind`, `at`),
    KEY `idx_play_event_at` (`at`),
    CONSTRAINT `fk_play_event_session` FOREIGN KEY (`session_id`) REFERENCES `play_session` (`id`) ON DELETE CASCADE
) ENGINE=InnoDB;

-- ops_minute split three ways. One row per minute, server, dimension and name that had requests. Deleted after 60 days.
CREATE TABLE `ops_traffic` (
    `minute_at` TIMESTAMP NOT NULL,
    `instance` VARCHAR(64) NOT NULL,
    `dim` VARCHAR(8) NOT NULL COMMENT 'CHANNEL, CLIENT, STATUS',
    `name` VARCHAR(40) NOT NULL,
    `requests` INT NOT NULL,
    `client_errors` INT NOT NULL,
    `server_errors` INT NOT NULL,
    `p95_ms` DOUBLE NOT NULL,
    `bytes_in` BIGINT NOT NULL,
    `bytes_out` BIGINT NOT NULL,
    PRIMARY KEY (`dim`, `minute_at`, `instance`, `name`),
    KEY `idx_ops_traffic_minute` (`minute_at`),
    CONSTRAINT `ck_ops_traffic_dim` CHECK (`dim` IN ('CHANNEL', 'CLIENT', 'STATUS'))
) ENGINE=InnoDB;

INSERT INTO `ops_alert_rule` (`name`, `metric`, `comparator`, `threshold`, `for_seconds`, `severity`) VALUES
    ('접속자 급감', 'player.online_change', 'LT', -50, 120, 'WARN'),
    ('앱 예외 급증', 'client.exceptions_10m', 'GT', 10, 0, 'WARN'),
    ('무사고 세션 비율 낮음', 'client.crash_free', 'LT', 98, 300, 'WARN');
