package com.musictycoon.market;

import java.sql.Timestamp;
import java.time.LocalDate;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.mail.MailService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
class WeeklyRewards {
    static final int PAGE_SIZE = 10;
    private record Reward(long id, long agencyId, long amount, String source) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final MailService mail;

    private final FanRanking fans;

    WeeklyRewards(JdbcClient jdbc, GameClock clock, GameConfig config, MailService mail, FanRanking fans) {
        this.fans = fans;
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.mail = mail;
    }

    List<LocalDate> pendingWeeks() {
        return jdbc.sql("""
                SELECT s.period_start FROM market_snapshot s
                LEFT JOIN weekly_reward_period p ON p.week_start=s.period_start
                WHERE s.kind='WEEKLY' AND p.completed_at IS NULL
                ORDER BY s.period_start LIMIT 7
                """).query(LocalDate.class).list();
    }

    /** A single plan per week, including legacy weeks. Freeze amounts before delivery. */
    @Transactional
    public void plan(LocalDate week) {
        boolean closed = jdbc.sql("""
                SELECT 1 FROM market_snapshot WHERE kind='WEEKLY' AND period_start=?
                """).param(week).query(Integer.class).optional().isPresent();
        if (!closed) throw new IllegalArgumentException("Weekly chart is not finalized");
        int claimed = jdbc.sql("INSERT IGNORE INTO weekly_reward_period (week_start) VALUES (?)").param(week).update();
        if (claimed == 0) return;
        int first = amount("first"), top3 = amount("top3"), top10 = amount("top10"), top50 = amount("top50");
        if (!week.isBefore(fans.firstWeek())) {
            if (!fans.finalized(week)) throw new IllegalStateException("Weekly fan ranking not ready");
            jdbc.sql("""
                    INSERT INTO weekly_chart_reward(week_start,agency_id,chart_rank,amount,reward_source)
                    SELECT week_start,agency_id,position_no,
                           CASE WHEN position_no=1 THEN ? WHEN position_no<=3 THEN ?
                                WHEN position_no<=10 THEN ? ELSE ? END,'WEEKLY_FANS'
                    FROM fan_ranking WHERE week_start=? AND position_no<=50 ORDER BY position_no,agency_id
                    """).params(first,top3,top10,top50,week).update();
            return;
        }
        jdbc.sql("""
                INSERT INTO weekly_chart_reward (week_start, agency_id, chart_rank, amount)
                SELECT ?, r.agency_id, MIN(c.`rank`),
                       CASE WHEN MIN(c.`rank`)=1 THEN ? WHEN MIN(c.`rank`)<=3 THEN ?
                            WHEN MIN(c.`rank`)<=10 THEN ? ELSE ? END
                FROM chart_entry c JOIN `release` r ON c.release_id=r.id
                WHERE c.week_start=? AND c.genre_id=0 AND c.`rank`<=50
                GROUP BY r.agency_id ORDER BY MIN(c.`rank`), r.agency_id
                """).params(week, first, top3, top10, top50,
                Timestamp.from(week.atStartOfDay(clock.zone()).toInstant())).update();
    }

    private int amount(String tier) {
        int value = config.getInt("market.reward." + tier);
        if (value <= 0) throw new IllegalStateException("Weekly prize must be positive: " + tier);
        return value;
    }

    /** Each tasklet call commits at most ten mail deliveries together with their sent markers. */
    @Transactional
    public int deliverPage(LocalDate week) {
        jdbc.sql("SELECT week_start FROM weekly_reward_period WHERE week_start=? FOR UPDATE")
                .param(week).query(LocalDate.class).single();
        var rewards = jdbc.sql("""
                SELECT id,agency_id,amount,reward_source FROM weekly_chart_reward
                WHERE week_start=? AND sent_at IS NULL ORDER BY id LIMIT ? FOR UPDATE
                """).params(week, PAGE_SIZE).query((rs,n) ->
                new Reward(rs.getLong(1), rs.getLong(2), rs.getLong(3),rs.getString(4))).list();
        Timestamp now = Timestamp.from(clock.now());
        for (Reward reward : rewards) {
            mail.send(reward.agencyId(), MailService.MailType.REWARD, reward.amount(), reward.source(), reward.id());
            jdbc.sql("UPDATE weekly_chart_reward SET sent_at=? WHERE id=?").params(now, reward.id()).update();
        }
        if (rewards.size() < PAGE_SIZE) {
            jdbc.sql("UPDATE weekly_reward_period SET completed_at=? WHERE week_start=? AND completed_at IS NULL")
                    .params(now, week).update();
        }
        return rewards.size();
    }
}
