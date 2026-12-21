package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.List;

import com.musictycoon.market.WeeklySpotlight.Candidate;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.jdbc.support.GeneratedKeyHolder;

class WeeklySpotlightTest extends IntegrationTest {
    @Autowired MarketBatch batch;
    @Autowired @Qualifier("spotlightJob") Job job;

    @Test
    void halvesLastWeightAndBlocksThirdWeekUnlessOnlyOneChoice() {
        var pool=List.of(new Candidate(1,3,.6),new Candidate(2,4,.4));
        assertThat(WeeklySpotlight.weights(pool,1,2).getFirst().weightBps()).isEqualTo(4286);
        assertThat(WeeklySpotlight.weights(pool,1,1).getFirst().weightBps()).isZero();
        assertThat(WeeklySpotlight.weights(pool.subList(0,1),1,1).getFirst().weightBps()).isEqualTo(10000);
        var empty=List.of(new Candidate(1,3,0),new Candidate(2,4,0));
        assertThat(WeeklySpotlight.weights(empty,0,0).getFirst().weightBps()).isEqualTo(5000);
    }

    @Test
    void oneVotePerAgencyAndWeeklyRotation() {
        LocalDate week=LocalDate.of(2021,1,11);
        long a=createAgency(createUser(),100), b=createAgency(createUser(),100);
        long ballad=genreId("BALLAD"), rnb=genreId("RNB");
        for (long genre:List.of(ballad,rnb)) {
            for (int i=0;i<3;i++)
                jdbc.sql("INSERT INTO spotlight_track(genre_id,title,asset_key,price,active) VALUES(?,'Test',?,20,true)")
                        .params(genre,"test-"+genre+"-"+i).update();
        }
        for (int i=0;i<10;i++) release(a,ballad,week.minusDays(1),100);
        release(b,rnb,week.minusWeeks(1),100);
        release(b,ballad,week.minusDays(1),0);
        release(b,ballad,week,100);
        for(int i=0;i<3;i++) {
            var params=new JobParametersBuilder().addString("period",week.plusWeeks(i).toString()).toJobParameters();
            assertThat(batch.execute(job,params).getId()).isEqualTo(batch.execute(job,params).getId());
        }
        assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=?").param(week)
                .query(Integer.class).list()).containsExactly(5000,5000);
        assertThat(jdbc.sql("SELECT COUNT(DISTINCT track_id) FROM weekly_spotlight WHERE week_start BETWEEN ? AND ?")
                .params(week,week.plusWeeks(2)).query(Integer.class).single()).isEqualTo(3);
        assertThat(jdbc.sql("SELECT COUNT(DISTINCT genre_id) FROM weekly_spotlight WHERE week_start BETWEEN ? AND ?")
                .params(week,week.plusWeeks(2)).query(Integer.class).single()).isEqualTo(2);
        jdbc.sql("UPDATE spotlight_track SET active=false WHERE asset_key LIKE 'test-%'").update();
    }

    private void release(long agency,long genre,LocalDate date,int price) {
        var time=Timestamp.from(date.atStartOfDay(ZoneId.of("Asia/Seoul")).toInstant());
        var keys=new GeneratedKeyHolder();
        jdbc.sql("""
                INSERT INTO production(agency_id,genre_id,target_song_id,status,cost,started_at,ends_at)
                VALUES(?,?,(SELECT MIN(id) FROM song WHERE genre_id=?),'RELEASED',?,?,?)
                """).params(agency,genre,genre,price,time,time).update(keys);
        jdbc.sql("""
                INSERT INTO `release`(production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
                VALUES(?,?,?,'test',4,80,800,true,?)
                """).params(keys.getKey().longValue(),agency,genre,time).update();
    }
}
