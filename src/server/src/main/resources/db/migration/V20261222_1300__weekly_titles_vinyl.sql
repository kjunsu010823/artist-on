INSERT INTO item(code,name,type) VALUES ('VINYL','바이닐','MUSIC_CURRENCY');

CREATE TABLE fan_reward_tier (
    code VARCHAR(32) PRIMARY KEY,
    title_name VARCHAR(100) NOT NULL,
    vinyl_qty INT NOT NULL CHECK (vinyl_qty > 0)
) ENGINE=InnoDB;

INSERT INTO fan_reward_tier VALUES
    ('FIRST','시대의 아이콘',50),
    ('SECOND','차트의 지배자',45),
    ('THIRD','흥행의 주역',40),
    ('TOP10_RANK','스타 메이커',35),
    ('TOP10_PERCENT','트렌드세터',30),
    ('TOP30_PERCENT','라이징 스타',25),
    ('TOP50_PERCENT','주목받는 기획사',20),
    ('PARTICIPANT','꿈을 키우는 기획사',15);

ALTER TABLE fan_week ADD COLUMN participant_count INT NOT NULL DEFAULT 0;
UPDATE fan_week w
JOIN (SELECT week_start,COUNT(*) n FROM fan_ranking GROUP BY week_start) r USING(week_start)
SET w.participant_count=r.n;
ALTER TABLE fan_ranking ADD KEY ix_fan_history (agency_id,week_start,position_no);

-- Keep the original plan IDs and unique week/agency key, including already committed cash grants.
ALTER TABLE weekly_chart_reward
    DROP CHECK ck_weekly_reward_rank,
    DROP CHECK ck_weekly_reward_amount,
    ADD COLUMN vinyl_qty INT NOT NULL DEFAULT 0,
    ADD COLUMN title_code VARCHAR(32) NULL,
    ADD COLUMN title_name VARCHAR(100) NULL,
    ADD CONSTRAINT ck_weekly_reward_rank CHECK (chart_rank >= 1),
    ADD CONSTRAINT ck_weekly_reward_attachment CHECK (
        (amount > 0 AND vinyl_qty=0 AND title_code IS NULL AND title_name IS NULL)
        OR (amount=0 AND vinyl_qty>0 AND reward_source='WEEKLY_FANS'
            AND title_code IS NOT NULL AND title_name IS NOT NULL));

ALTER TABLE spotlight_track ADD COLUMN vinyl_price INT NOT NULL DEFAULT 100 CHECK (vinyl_price>0);
ALTER TABLE spotlight_ownership ADD COLUMN payment_type VARCHAR(16) NOT NULL DEFAULT 'GAME_CURRENCY'
    CHECK (payment_type IN ('GAME_CURRENCY','VINYL'));

CREATE TABLE fan_achievement (
    agency_id BIGINT NOT NULL,
    code VARCHAR(32) NOT NULL,
    achieved_week DATE NOT NULL,
    recorded_at TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY(agency_id,code),
    FOREIGN KEY (agency_id) REFERENCES agency(id)
) ENGINE=InnoDB;

-- A historical week is immutable after closing. Keep the first qualifying week for future grants.
INSERT INTO fan_achievement(agency_id,code,achieved_week)
WITH history AS (
    SELECT agency_id,week_start,position_no,
           ROW_NUMBER() OVER w AS participations,
           SUM(position_no=1) OVER w AS wins,
           LAG(position_no,1) OVER w AS previous_rank,
           LAG(position_no,2) OVER w AS older_rank,
           LAG(week_start,2) OVER w AS older_week
    FROM fan_ranking
    WINDOW w AS (PARTITION BY agency_id ORDER BY week_start)
), milestones AS (
    SELECT 'FIRST_TOP10' code UNION ALL SELECT 'FIRST_WIN' UNION ALL SELECT 'THREE_WINS'
    UNION ALL SELECT 'TEN_WINS' UNION ALL SELECT 'THREE_CONSECUTIVE_WINS'
    UNION ALL SELECT 'FIFTY_TWO_WEEKS'
)
SELECT agency_id,code,MIN(week_start)
FROM history CROSS JOIN milestones
WHERE CASE code
    WHEN 'FIRST_TOP10' THEN position_no<=10
    WHEN 'FIRST_WIN' THEN position_no=1
    WHEN 'THREE_WINS' THEN wins>=3
    WHEN 'TEN_WINS' THEN wins>=10
    WHEN 'THREE_CONSECUTIVE_WINS' THEN position_no=1 AND previous_rank=1 AND older_rank=1
        AND DATEDIFF(week_start,older_week)=14
    WHEN 'FIFTY_TWO_WEEKS' THEN participations>=52
    ELSE FALSE END
GROUP BY agency_id,code;
