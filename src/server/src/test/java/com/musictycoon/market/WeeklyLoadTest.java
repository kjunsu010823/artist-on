package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.time.Duration;
import java.time.LocalDate;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;

/** Dedicated fixture in Testcontainers MySQL. Every agency contributes 6 ballads and 4 R&B releases. */
@EnabledIfEnvironmentVariable(named="WEEKLY_LOAD", matches="1")
// Separate Spring context and MySQL container: bulk fixture IDs must never enter other suites' event feeds.
@org.springframework.test.context.TestPropertySource(properties={"musictycoon.test.weekly-load=true","musictycoon.weekly-competition=true"})
class WeeklyLoadTest extends IntegrationTest {
    @Autowired FanRanking fans;
    @Autowired MarketBatch batch;
    @Autowired @Qualifier("weeklyRewardJob") Job reward;
    @Autowired @Qualifier("spotlightJob") Job spotlight;

    @Test
    void tenThousandAgenciesFullWeekAndMailRestart() {
        LocalDate week=fans.firstWeek().plusWeeks(52);
        var at=fans.start(week);
        var start=System.nanoTime();
        var numbers=MarketLoadTest.NUMBERS;
        jdbc.sql("INSERT INTO user_account(id,provider,provider_uid) "+numbers+
                "SELECT 30000000+n,'GUEST',CONCAT('fanload-',n) FROM numbers WHERE n<10000").update();
        jdbc.sql("INSERT INTO agency(id,user_id,name) "+numbers+
                "SELECT 30000000+n,30000000+n,CONCAT('Fan',n) FROM numbers WHERE n<10000").update();
        jdbc.sql("INSERT INTO production(id,agency_id,genre_id,target_song_id,status,cost,started_at,ends_at) "+numbers+"""
                SELECT 30000000+n,30000000+MOD(n,10000),g.id,s.id,'RELEASED',320,?,?
                FROM numbers JOIN genre g ON g.code=IF(n<60000,'BALLAD','RNB')
                JOIN song s ON s.genre_id=g.id AND s.unlock_order=1
                """).params(at,at).update();
        assertThat(jdbc.sql("""
                INSERT INTO `release`(id,production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
                SELECT id,id,agency_id,genre_id,'load',4,80,800,TRUE,? FROM production
                WHERE id BETWEEN 30000000 AND 30099999
                """).param(at).update()).isEqualTo(100000);
        // Nine positive changes, one correction. Ties at rank 50 and all three percentile boundaries.
        assertThat(jdbc.sql("INSERT INTO fan_event(agency_id,source_type,source_id,delta,occurred_at) "+numbers+"""
                SELECT 30000000+MOD(n,10000),'LOAD',n,
                    IF(n>=90000,-1,10001-IF(MOD(n,10000) IN (50,1000,3000,5000),MOD(n,10000)-1,MOD(n,10000))),?
                FROM numbers
                """).param(at).update()).isEqualTo(100000);
        jdbc.sql("""
                INSERT INTO spotlight_track(genre_id,title,asset_key,price,active)
                SELECT id,'Load',CONCAT('load-',code),100,true FROM genre WHERE code IN ('BALLAD','RNB')
                """).update();
        // Each agency listened 20:80 and performed one older ballad this week.
        jdbc.sql("INSERT INTO studio_listening(week_start,agency_id,ballad,rnb) "+numbers+
                "SELECT ?,30000000+n,120,480 FROM numbers WHERE n<10000").param(week).update();
        jdbc.sql("""
                INSERT INTO studio_release(agency_id,event_key,track_no,genre_id,snapshot,fan_award,released_at,performed_at)
                """+numbers+"""
                SELECT 30000000+n,LPAD(HEX(n),32,'0'),1,g.id,'001111',68,?,?
                FROM numbers JOIN genre g ON g.code='BALLAD' WHERE n<10000
                """).params(fans.start(week.minusWeeks(1)),at).update();
        double seed=ms(start);
        var shift=Duration.between(clock.instant(),fans.start(week.plusWeeks(1)).toInstant());
        clock.advance(shift);
        try {
            start=System.nanoTime();
            var publish=new JobParametersBuilder().addString("period",week.plusWeeks(1).toString()).toJobParameters();
            batch.execute(spotlight,publish);
            double trend=ms(start);
            assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=? ORDER BY share_bps DESC")
                    .param(week.plusWeeks(1)).query(Integer.class).list()).containsExactly(5200,4800);
            assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=? AND genre_id=?")
                    .params(week.plusWeeks(1),genreId("BALLAD")).query(Integer.class).single()).isEqualTo(4800);
            start=System.nanoTime();
            batch.aggregate(MarketAggregation.Kind.WEEKLY,week);
            double ranking=ms(start);
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM fan_ranking WHERE week_start=?
                    AND position_no=IF(agency_id IN (30000050,30001000,30003000,30005000),agency_id-30000000,agency_id-29999999)
                    AND net_fans=9*(10002-position_no)-1
                    """).param(week).query(Integer.class).single()).isEqualTo(10000);
            var params=new JobParametersBuilder().addString("period",week.toString()).toJobParameters();
            jdbc.sql("""
                    ALTER TABLE mail ADD CONSTRAINT ck_inject_fan_failure
                    CHECK (source_type<>'WEEKLY_FANS' OR agency_id<>30000113)
                    """).update();
            start=System.nanoTime();
            try {
                assertThatThrownBy(()->batch.execute(reward,params)).isInstanceOf(IllegalStateException.class);
            } finally {
                jdbc.sql("ALTER TABLE mail DROP CHECK ck_inject_fan_failure").update();
            }
            double fail=ms(start);
            assertThat(delivered(week)).isEqualTo(100);
            start=System.nanoTime();
            // A change in the master reward table must not alter an already frozen plan.
            jdbc.sql("UPDATE fan_reward_tier SET vinyl_qty=99 WHERE code='PARTICIPANT'").update();
            org.springframework.batch.core.job.JobExecution recovered;
            try {
                recovered=batch.execute(reward,params);
            } finally {
                jdbc.sql("UPDATE fan_reward_tier SET vinyl_qty=15 WHERE code='PARTICIPANT'").update();
            }
            double resume=ms(start);
            assertThat(batch.execute(reward,params).getId()).isEqualTo(recovered.getId());
            assertThat(delivered(week)).isEqualTo(10000);
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start=? AND sent_at IS NOT NULL
                        AND reward_source='WEEKLY_FANS' AND amount=0
                        AND vinyl_qty=CASE WHEN chart_rank=1 THEN 50 WHEN chart_rank=2 THEN 45 WHEN chart_rank=3 THEN 40
                            WHEN chart_rank<=10 THEN 35 WHEN chart_rank<=1000 THEN 30 WHEN chart_rank<=3000 THEN 25
                            WHEN chart_rank<=5000 THEN 20 ELSE 15 END
                        AND title_code=CASE WHEN chart_rank=1 THEN 'FIRST' WHEN chart_rank=2 THEN 'SECOND'
                            WHEN chart_rank=3 THEN 'THIRD' WHEN chart_rank<=10 THEN 'TOP10_RANK'
                            WHEN chart_rank<=1000 THEN 'TOP10_PERCENT' WHEN chart_rank<=3000 THEN 'TOP30_PERCENT'
                            WHEN chart_rank<=5000 THEN 'TOP50_PERCENT' ELSE 'PARTICIPANT' END
                    """).param(week).query(Integer.class).single()).isEqualTo(10000);
            assertThat(jdbc.sql("""
                    SELECT title_code,COUNT(*) FROM weekly_chart_reward
                    WHERE week_start=? GROUP BY title_code ORDER BY title_code
                    """).param(week).query((rs,n)->rs.getString(1)+":"+rs.getInt(2)).list()).containsExactly(
                            "FIRST:1","PARTICIPANT:4999","SECOND:1","THIRD:1","TOP10_PERCENT:991","TOP10_RANK:7",
                            "TOP30_PERCENT:2000","TOP50_PERCENT:2000");
            assertThat(jdbc.sql("""
                    SELECT SUM(m.item_qty) FROM mail m JOIN weekly_chart_reward r ON r.id=m.source_id
                    JOIN item i ON i.id=m.item_id AND i.code='VINYL'
                    WHERE r.week_start=? AND m.source_type='WEEKLY_FANS' AND m.currency_amount=0
                    """).param(week).query(Long.class).single()).isEqualTo(195095);
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM fan_achievement WHERE agency_id BETWEEN 30000000 AND 30009999
                    """).query(Integer.class).single()).isEqualTo(11);
            System.out.printf("WEEKLY_LOAD seedMs=%.1f trendMs=%.1f snapshotMs=%.1f faultMs=%.1f resumeMs=%.1f sent=100->10000%n",
                    seed,trend,ranking,fail,resume);
        } finally {
            clock.advance(shift.negated());
            jdbc.sql("UPDATE spotlight_track SET active=false WHERE asset_key LIKE 'load-%'").update();
        }
    }

    private double ms(long start) {
        return (System.nanoTime()-start)/1e6;
    }

    private int delivered(LocalDate week) {
        return jdbc.sql("""
                SELECT COUNT(*) FROM mail m JOIN weekly_chart_reward r ON r.id=m.source_id
                WHERE r.week_start=? AND m.source_type='WEEKLY_FANS' AND m.agency_id=r.agency_id
                """).param(week).query(Integer.class).single();
    }
}
