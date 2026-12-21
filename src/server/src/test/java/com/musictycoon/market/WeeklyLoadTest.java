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
@org.springframework.test.context.TestPropertySource(properties="musictycoon.test.weekly-load=true")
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
        // Nine positive changes, one correction. Agencies 49 and 50 (zero based) tie for 50th.
        assertThat(jdbc.sql("INSERT INTO fan_event(agency_id,source_type,source_id,delta,occurred_at) "+numbers+"""
                SELECT 30000000+MOD(n,10000),'LOAD',n,
                    IF(n>=90000,-1,10001-IF(MOD(n,10000)=50,49,MOD(n,10000))),?
                FROM numbers
                """).param(at).update()).isEqualTo(100000);
        jdbc.sql("""
                INSERT INTO spotlight_track(genre_id,title,asset_key,price,active)
                SELECT id,'Load',CONCAT('load-',code),100,true FROM genre WHERE code IN ('BALLAD','RNB')
                """).update();
        double seed=ms(start);
        var shift=Duration.between(clock.instant(),fans.start(week.plusWeeks(1)).toInstant());
        clock.advance(shift);
        try {
            start=System.nanoTime();
            var publish=new JobParametersBuilder().addString("period",week.plusWeeks(1).toString()).toJobParameters();
            batch.execute(spotlight,publish);
            double trend=ms(start);
            assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=? ORDER BY share_bps DESC")
                    .param(week.plusWeeks(1)).query(Integer.class).list()).containsExactly(6000,4000);
            start=System.nanoTime();
            batch.aggregate(MarketAggregation.Kind.WEEKLY,week);
            double ranking=ms(start);
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM fan_ranking WHERE week_start=?
                    AND position_no=IF(agency_id=30000050,50,agency_id-29999999)
                    AND net_fans=9*(10002-position_no)-1
                    """).param(week).query(Integer.class).single()).isEqualTo(10000);
            var params=new JobParametersBuilder().addString("period",week.toString()).toJobParameters();
            jdbc.sql("""
                    ALTER TABLE mail ADD CONSTRAINT ck_inject_fan_failure
                    CHECK (source_type<>'WEEKLY_FANS' OR agency_id<>30000013)
                    """).update();
            start=System.nanoTime();
            try {
                assertThatThrownBy(()->batch.execute(reward,params)).isInstanceOf(IllegalStateException.class);
            } finally {
                jdbc.sql("ALTER TABLE mail DROP CHECK ck_inject_fan_failure").update();
            }
            double fail=ms(start);
            assertThat(delivered(week)).isEqualTo(10);
            start=System.nanoTime();
            var recovered=batch.execute(reward,params);
            double resume=ms(start);
            assertThat(batch.execute(reward,params).getId()).isEqualTo(recovered.getId());
            assertThat(delivered(week)).isEqualTo(51);
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start=? AND sent_at IS NOT NULL
                    AND reward_source='WEEKLY_FANS' AND amount=CASE WHEN chart_rank=1 THEN 1000
                    WHEN chart_rank<=3 THEN 600 WHEN chart_rank<=10 THEN 300 ELSE 100 END
                    """).param(week).query(Integer.class).single()).isEqualTo(51);
            System.out.printf("WEEKLY_LOAD seedMs=%.1f trendMs=%.1f snapshotMs=%.1f faultMs=%.1f resumeMs=%.1f sent=10->51%n",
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
