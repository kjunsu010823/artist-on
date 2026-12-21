package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.sql.Timestamp;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.ArrayList;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.batch.core.BatchStatus;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.batch.core.repository.JobRepository;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.support.GeneratedKeyHolder;

@org.springframework.test.context.TestPropertySource(properties="musictycoon.weekly-competition=true")
class WeeklyRewardsTest extends IntegrationTest {
    @Autowired MarketBatch batch;
    @Autowired MarketAggregation aggregation;
    @Autowired WeeklyRewards rewards;
    @Autowired JobRepository repository;
    @Autowired @Qualifier("weeklyRewardJob") Job rewardJob;

    @Test
    void restartsFailedDeliveryPageAndSkipsPlanningAndPreviouslySentMail() {
        LocalDate week = LocalDate.of(2023, 4, 3);
        Player winner = newPlayer(1000);
        var agencies = new ArrayList<Long>();
        agencies.add(winner.agencyId());
        for (int i = 1; i < 50; i++) agencies.add(createAgency(createUser(), 1000));
        long genre = genreId("BALLAD");
        release(winner.agencyId(),genre,week,100,100000);
        release(winner.agencyId(),genre,week,100,100000);
        for (int i=1; i<agencies.size(); i++) release(agencies.get(i),genre,week,100-i,100000-1000L*i);
        batch.aggregate(MarketAggregation.Kind.WEEKLY,week);
        assertThat(rewards.pendingWeeks()).contains(week);
        var parameters = new JobParametersBuilder().addString("period",week.toString()).toJobParameters();
        // The first ten deliveries commit; the next page's fourth recipient fails.
        jdbc.sql("""
                ALTER TABLE mail ADD CONSTRAINT ck_test_market_mail_error
                CHECK (source_type<>'WEEKLY_CHART' OR agency_id<>%d)
                """.formatted(agencies.get(13))).update();
        long start = System.nanoTime();
        try {
            assertThatThrownBy(() -> batch.execute(rewardJob,parameters)).isInstanceOf(IllegalStateException.class);
        } finally {
            jdbc.sql("ALTER TABLE mail DROP CHECK ck_test_market_mail_error").update();
        }
        double failureMs = (System.nanoTime()-start)/1e6;
        var failed = repository.getLastJobExecution(rewardJob.getName(),parameters);
        assertThat(failed.getStatus()).isEqualTo(BatchStatus.FAILED);
        assertThat(failed.getStepExecutions()).anyMatch(s -> s.getStepName().equals("planWeeklyRewards") &&
                s.getStatus()==BatchStatus.COMPLETED);
        assertThat(count(week, true)).isEqualTo(10);
        assertThat(count(week, false)).isEqualTo(49); // two chart positions belong to the winner
        assertThat(mailCount(week)).isEqualTo(10);
        long firstAmount = jdbc.sql("SELECT amount FROM weekly_chart_reward WHERE week_start=? AND agency_id=?")
                .params(week,winner.agencyId()).query(Long.class).single();
        assertThat(firstAmount).isEqualTo(1000);
        jdbc.sql("UPDATE game_config SET `value`='9999' WHERE `key`='market.reward.top50'").update();
        start = System.nanoTime();
        try {
            var result = batch.execute(rewardJob,parameters);
            assertThat(result.getStatus()).isEqualTo(BatchStatus.COMPLETED);
            assertThat(result.getJobInstance().getId()).isEqualTo(failed.getJobInstance().getId());
            assertThat(result.getStepExecutions()).allMatch(s -> s.getStepName().equals("deliverWeeklyRewards"));
            assertThat(batch.execute(rewardJob,parameters).getId()).isEqualTo(result.getId());
        } finally {
            jdbc.sql("UPDATE game_config SET `value`='100' WHERE `key`='market.reward.top50'").update();
        }
        double recoveryMs=(System.nanoTime()-start)/1e6;
        assertThat(mailCount(week)).isEqualTo(49);
        assertThat(count(week,true)).isEqualTo(49);
        assertThat(rewards.pendingWeeks()).doesNotContain(week);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start=? AND amount=9999")
                .param(week).query(Long.class).single()).isZero();
        long id = jdbc.sql("""
                SELECT m.id FROM mail m JOIN weekly_chart_reward r ON m.source_id=r.id
                WHERE m.source_type='WEEKLY_CHART' AND r.week_start=? AND r.agency_id=?
                """).params(week,winner.agencyId()).query(Long.class).single();
        assertThat(post("/api/v1/mail/"+id+"/claim",winner.token(),null).status()).isEqualTo(200);
        assertThat(post("/api/v1/mail/"+id+"/claim",winner.token(),null).status()).isEqualTo(409);
        assertThat(jdbc.sql("SELECT currency FROM agency WHERE id=?").param(winner.agencyId()).query(Long.class).single())
                .isEqualTo(2000);
        System.out.printf("REWARD_RECOVERY,49,10,%.3f,%.3f%n",failureMs,recoveryMs);
    }

    @Test
    void emptyCompletedWeekSettlesAndUnpublishedWeekIsRejected() {
        LocalDate week=LocalDate.of(2023,5,1);
        assertThatThrownBy(() -> rewards.plan(week)).isInstanceOf(IllegalArgumentException.class);
        aggregation.aggregate(MarketAggregation.Kind.WEEKLY,week);
        var result=batch.execute(rewardJob,new JobParametersBuilder().addString("period",week.toString()).toJobParameters());
        assertThat(result.getStatus()).isEqualTo(BatchStatus.COMPLETED);
        assertThat(count(week,false)).isZero();
        assertThat(rewards.pendingWeeks()).doesNotContain(week);
    }

    private long count(LocalDate week, boolean sent) {
        return jdbc.sql("SELECT COUNT(*) FROM weekly_chart_reward WHERE week_start=?" +
                (sent ? " AND sent_at IS NOT NULL" : "")).param(week).query(Long.class).single();
    }

    private long mailCount(LocalDate week) {
        return jdbc.sql("""
                SELECT COUNT(*) FROM mail m JOIN weekly_chart_reward r ON r.id=m.source_id
                WHERE m.source_type='WEEKLY_CHART' AND r.week_start=?
                """).param(week).query(Long.class).single();
    }

    private void release(long agency, long genre, LocalDate week, int score, long revenue) {
        long song = jdbc.sql("SELECT id FROM song WHERE genre_id=? ORDER BY unlock_order LIMIT 1")
                .param(genre).query(Long.class).single();
        var when=Timestamp.from(week.atStartOfDay(ZoneId.of("Asia/Seoul")).toInstant());
        var keys=new GeneratedKeyHolder();
        jdbc.sql("""
                INSERT INTO production(agency_id,genre_id,target_song_id,status,cost,started_at,ends_at)
                VALUES(?,?,?,'RELEASED',0,?,?)
                """).params(agency,genre,song,when,when).update(keys);
        jdbc.sql("""
                INSERT INTO `release`(production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
                VALUES(?,?,?,'test',4,?,?,FALSE,?)
                """).params(keys.getKey().longValue(),agency,genre,score,revenue,when).update();
    }
}
