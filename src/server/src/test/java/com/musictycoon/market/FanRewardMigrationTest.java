package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.LocalDate;
import java.util.List;

import org.flywaydb.core.Flyway;
import org.junit.jupiter.api.Test;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.datasource.DriverManagerDataSource;
import org.testcontainers.mysql.MySQLContainer;

class FanRewardMigrationTest {
    @Test
    void backfillsExistingParticipationAndPreservesAnAlreadyIssuedCashReward() {
        try (MySQLContainer mysql=new MySQLContainer("mysql:8.4")) {
            mysql.start();
            var ds=new DriverManagerDataSource(mysql.getJdbcUrl(),mysql.getUsername(),mysql.getPassword());
            Flyway.configure().dataSource(ds).target("20261222.1200").load().migrate();
            var jdbc=JdbcClient.create(ds);
            jdbc.sql("INSERT INTO user_account(id,provider,provider_uid) VALUES(900,'GUEST','migration-fan')").update();
            jdbc.sql("INSERT INTO agency(id,user_id,name,currency) VALUES(900,900,'Migration',100)").update();
            LocalDate first=LocalDate.of(2025,6,2);
            for(int i=0;i<3;i++) {
                var week=first.plusWeeks(i);
                jdbc.sql("INSERT INTO fan_week(week_start,closed) VALUES(?,true)").param(week).update();
                jdbc.sql("INSERT INTO fan_ranking VALUES(?,900,100,1)").param(week).update();
            }
            jdbc.sql("INSERT INTO weekly_reward_period(week_start,completed_at) VALUES(?,CURRENT_TIMESTAMP)")
                    .param(first).update();
            jdbc.sql("""
                    INSERT INTO weekly_chart_reward(id,week_start,agency_id,chart_rank,amount,sent_at,reward_source)
                    VALUES(900,?,900,1,1000,CURRENT_TIMESTAMP,'WEEKLY_FANS')
                    """).param(first).update();
            jdbc.sql("""
                    INSERT INTO mail(agency_id,type,title,currency_amount,source_type,source_id)
                    VALUES(900,'REWARD','Existing',1000,'WEEKLY_FANS',900)
                    """).update();

            Flyway.configure().dataSource(ds).load().migrate();
            assertThat(jdbc.sql("SELECT participant_count FROM fan_week ORDER BY week_start")
                    .query(Integer.class).list()).containsExactly(1,1,1);
            assertThat(jdbc.sql("""
                    SELECT code,achieved_week FROM fan_achievement WHERE agency_id=900 ORDER BY code
                    """).query((rs,n)->rs.getString(1)+":"+rs.getObject(2,LocalDate.class)).list()).containsExactlyElementsOf(
                            List.of("FIRST_TOP10:"+first,"FIRST_WIN:"+first,
                                    "THREE_CONSECUTIVE_WINS:"+first.plusWeeks(2),"THREE_WINS:"+first.plusWeeks(2)));
            assertThat(jdbc.sql("""
                    SELECT COUNT(*) FROM weekly_chart_reward
                    WHERE id=900 AND amount=1000 AND vinyl_qty=0 AND title_code IS NULL AND sent_at IS NOT NULL
                    """).query(Integer.class).single()).isOne();
            assertThat(jdbc.sql("SELECT currency_amount FROM mail WHERE source_type='WEEKLY_FANS' AND source_id=900")
                    .query(Long.class).single()).isEqualTo(1000);
            assertThat(jdbc.sql("SELECT COUNT(*) FROM mail WHERE agency_id=900").query(Integer.class).single()).isOne();
            assertThat(jdbc.sql("SELECT COUNT(*) FROM item_inventory WHERE agency_id=900").query(Integer.class).single())
                    .isZero();
        }
    }
}
