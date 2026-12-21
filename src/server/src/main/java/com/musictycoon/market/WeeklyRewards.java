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
@org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(name="musictycoon.weekly-competition",havingValue="true")
class WeeklyRewards {
    private static final int LEGACY_PAGE_SIZE = 10;
    private static final int FAN_PAGE_SIZE = 100;
    record DeliveryPage(int sent, boolean more) {}
    private record Reward(long id, long agencyId, long amount, String source, int vinylQty) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final MailService mail;

    private final FanRanking fans;

    private final VinylWallet vinyl;

    WeeklyRewards(JdbcClient jdbc, GameClock clock, GameConfig config, MailService mail, FanRanking fans, VinylWallet vinyl) {
        this.vinyl = vinyl;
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
        if (!week.isBefore(fans.firstWeek())) {
            if (!fans.finalized(week)) throw new IllegalStateException("Weekly fan ranking not ready");
            int planned = jdbc.sql("""
                    INSERT INTO weekly_chart_reward(week_start,agency_id,chart_rank,amount,reward_source,
                                                    vinyl_qty,title_code,title_name)
                    WITH assigned AS (
                        SELECT r.week_start,r.agency_id,r.position_no,
                               CASE WHEN r.position_no=1 THEN 'FIRST'
                                    WHEN r.position_no=2 THEN 'SECOND'
                                    WHEN r.position_no=3 THEN 'THIRD'
                                    WHEN r.position_no<=10 THEN 'TOP10_RANK'
                                    WHEN r.position_no*100.0<=w.participant_count*10.0 THEN 'TOP10_PERCENT'
                                    WHEN r.position_no*100.0<=w.participant_count*30.0 THEN 'TOP30_PERCENT'
                                    WHEN r.position_no*100.0<=w.participant_count*50.0 THEN 'TOP50_PERCENT'
                                    ELSE 'PARTICIPANT' END AS tier
                        FROM fan_ranking r JOIN fan_week w ON w.week_start=r.week_start
                        WHERE r.week_start=?
                    )
                    SELECT a.week_start,a.agency_id,a.position_no,0,'WEEKLY_FANS',t.vinyl_qty,t.code,t.title_name
                    FROM assigned a JOIN fan_reward_tier t ON t.code=a.tier
                    ORDER BY a.position_no,a.agency_id
                    """).param(week).update();
            int expected = jdbc.sql("SELECT participant_count FROM fan_week WHERE week_start=?")
                    .param(week).query(Integer.class).single();
            if (planned!=expected) throw new IllegalStateException("Incomplete weekly fan reward plan");
            return;
        }
        int first = amount("first"), top3 = amount("top3"), top10 = amount("top10"), top50 = amount("top50");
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

    /** Commit a bounded page of mail and the corresponding sent markers in one transaction. */
    @Transactional
    public DeliveryPage deliverPage(LocalDate week) {
        jdbc.sql("SELECT week_start FROM weekly_reward_period WHERE week_start=? FOR UPDATE")
                .param(week).query(LocalDate.class).single();
        int pageSize = week.isBefore(fans.firstWeek()) ? LEGACY_PAGE_SIZE : FAN_PAGE_SIZE;
        var rewards = jdbc.sql("""
                SELECT id,agency_id,amount,reward_source,vinyl_qty FROM weekly_chart_reward
                WHERE week_start=? AND sent_at IS NULL ORDER BY id LIMIT ? FOR UPDATE
                """).params(week, pageSize).query((rs,n) ->
                new Reward(rs.getLong(1), rs.getLong(2), rs.getLong(3),rs.getString(4),rs.getInt(5))).list();
        Timestamp now = Timestamp.from(clock.now());
        var itemRewards = rewards.stream().filter(reward -> reward.vinylQty()>0).toList();
        if (!itemRewards.isEmpty()) {
            long vinylId = vinyl.itemId();
            mail.sendItemRewards(itemRewards.stream().map(reward -> new MailService.ItemReward(
                    reward.agencyId(),vinylId,reward.vinylQty(),reward.source(),reward.id(),"주간 팬 랭킹 보상")).toList());
        }
        for (Reward reward : rewards) {
            if (reward.amount()>0)
                mail.send(reward.agencyId(), MailService.MailType.REWARD, reward.amount(), reward.source(), reward.id());
        }
        if (!rewards.isEmpty()) {
            jdbc.sql("UPDATE weekly_chart_reward SET sent_at=:now WHERE id IN (:ids)")
                    .param("now",now).param("ids",rewards.stream().map(Reward::id).toList()).update();
        }
        boolean more = rewards.size()==pageSize;
        if (!more) {
            jdbc.sql("UPDATE weekly_reward_period SET completed_at=? WHERE week_start=? AND completed_at IS NULL")
                    .params(now, week).update();
        }
        return new DeliveryPage(rewards.size(),more);
    }
}
