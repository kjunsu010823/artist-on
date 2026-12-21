package com.musictycoon.market;

import java.time.LocalDate;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Records milestones only. The weekly ranking is the source of truth for future retroactive grants. */
@Component
class FanAchievements {
    private final JdbcClient jdbc;

    FanAchievements(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    // Called inside the snapshot transaction. Re-evaluate histories of agencies affected by this week,
    // including subsequent weeks if a missing historical snapshot was filled in later.
    void capture(LocalDate week) {
        jdbc.sql("""
                INSERT INTO fan_achievement(agency_id,code,achieved_week)
                WITH history AS (
                    SELECT r.agency_id,r.week_start,r.position_no,
                           ROW_NUMBER() OVER w AS participations,
                           SUM(r.position_no=1) OVER w AS wins,
                           LAG(r.position_no,1) OVER w AS previous_rank,
                           LAG(r.position_no,2) OVER w AS older_rank,
                           LAG(r.week_start,2) OVER w AS older_week
                    FROM fan_ranking r JOIN fan_ranking affected
                      ON affected.week_start=? AND affected.agency_id=r.agency_id
                    WINDOW w AS (PARTITION BY r.agency_id ORDER BY r.week_start)
                ), milestones AS (
                    SELECT 'FIRST_TOP10' code UNION ALL SELECT 'FIRST_WIN' UNION ALL SELECT 'THREE_WINS'
                    UNION ALL SELECT 'TEN_WINS' UNION ALL SELECT 'THREE_CONSECUTIVE_WINS'
                    UNION ALL SELECT 'FIFTY_TWO_WEEKS'
                )
                SELECT agency_id,code,MIN(week_start) AS first_week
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
                GROUP BY agency_id,code
                ON DUPLICATE KEY UPDATE achieved_week=LEAST(fan_achievement.achieved_week,VALUES(achieved_week))
                """).param(week).update();
    }
}
