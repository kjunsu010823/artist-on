package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.List;

import com.musictycoon.market.MarketAggregation.Kind;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.api.condition.EnabledIfEnvironmentVariable;
import org.springframework.beans.factory.annotation.Autowired;

/** Opt-in load test using only the disposable Testcontainers database. */
@EnabledIfEnvironmentVariable(named = "MARKET_BENCHMARK", matches = "1")
@org.springframework.test.context.TestPropertySource(properties="musictycoon.weekly-competition=true")
class MarketLoadTest extends IntegrationTest {
    @Autowired MarketAggregation aggregation;
    @Autowired MarketBatch batch;
    @Autowired @org.springframework.beans.factory.annotation.Qualifier("marketSnapshotJob")
    org.springframework.batch.core.job.Job job;
    static final ZoneId SEOUL = ZoneId.of("Asia/Seoul");
    static final String NUMBERS = """
            WITH digits AS (SELECT 0 n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3
                 UNION ALL SELECT 4 UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7
                 UNION ALL SELECT 8 UNION ALL SELECT 9),
            numbers AS (SELECT a.n+10*b.n+100*c.n+1000*d.n+10000*e.n n
                 FROM digits a CROSS JOIN digits b CROSS JOIN digits c CROSS JOIN digits d CROSS JOIN digits e)
            """;

    @Test
    void fixedWorkloads() {
        jdbc.sql("INSERT INTO user_account(id,provider,provider_uid) " + NUMBERS +
                "SELECT 10000000+n,'GUEST',CONCAT('load-',n) FROM numbers WHERE n<1000").update();
        jdbc.sql("INSERT INTO agency(id,user_id,name) " + NUMBERS +
                "SELECT 10000000+n,10000000+n,CONCAT('Load',n) FROM numbers WHERE n<1000").update();
        int index = 0;
        for (int size : List.of(10000,100000)) {
            LocalDate week = LocalDate.of(2022, 1, 3).plusWeeks(index);
            int offset = index++ * 100000;
            seed(size, week, offset);
            for (Kind kind : Kind.values()) {
                String fingerprint = null;
                for (int trial = 0; trial < 4; trial++) {
                    clear(kind,week);
                    long start = System.nanoTime();
                    run(kind,week,trial);
                    double ms = (System.nanoTime()-start)/1e6;
                    String actual = fingerprint(kind,week);
                    if (fingerprint == null) fingerprint = actual;
                    assertThat(actual).isEqualTo(fingerprint);
                    System.out.printf("MARKET_BENCH,%d,%s,%d,%.3f,%s%n",size,kind,trial,ms,actual);
                }
                List<String> batchRows = rows(kind, week);
                clear(kind, week);
                assertThat(aggregation.aggregate(kind, week)).isTrue();
                assertThat(rows(kind, week)).containsExactlyElementsOf(batchRows);
                System.out.printf("MARKET_EXACT,%d,%s,%d%n",size,kind,batchRows.size());
            }
            // Force the same publication failure before the transaction commits.
            clear(Kind.DAILY,week);
            long genre = genreId("BALLAD");
            jdbc.sql("INSERT INTO trend_daily VALUES (?,?,0,0,0,0)").params(week,genre).update();
            long start=System.nanoTime();
            org.assertj.core.api.Assertions.assertThatThrownBy(() -> run(Kind.DAILY,week,4))
                    .isInstanceOf(RuntimeException.class);
            double failed=(System.nanoTime()-start)/1e6;
            assertThat(jdbc.sql("SELECT COUNT(*) FROM market_snapshot WHERE kind='DAILY' AND period_start=?")
                    .param(week).query(Long.class).single()).isZero();
            jdbc.sql("DELETE FROM trend_daily WHERE trend_date=?").param(week).update();
            start=System.nanoTime();
            run(Kind.DAILY,week,4);
            System.out.printf("MARKET_RECOVERY,%d,%.3f,%.3f,%s%n",size,failed,
                    (System.nanoTime()-start)/1e6,fingerprint(Kind.DAILY,week));
        }
    }

    void run(Kind kind, LocalDate period, int trial) {
        batch.execute(job, MarketBatch.snapshotParameters(kind, period).addLong("trial", (long) trial).toJobParameters());
    }

    private void seed(int size, LocalDate week, int offset) {
        Timestamp start=boundary(week);
        jdbc.sql("INSERT INTO production(id,agency_id,genre_id,target_song_id,status,cost,started_at,ends_at) " + NUMBERS + """
                SELECT 10000000+n+?,10000000+MOD(n,1000),g.id,s.id,'RELEASED',0,?,?
                FROM numbers JOIN genre g ON g.code=IF(MOD(FLOOR(n/1000),2)=0,'BALLAD','RNB')
                JOIN song s ON s.genre_id=g.id AND s.unlock_order=1 WHERE n<?
                """).params(offset,start,start,size).update();
        jdbc.sql("""
                INSERT INTO `release` (id,production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
                SELECT p.id,p.id,p.agency_id,p.genre_id,'load',4,MOD(p.id,71)+30,MOD(p.id*17,100000)+100,FALSE,?
                FROM production p WHERE id>=? AND id<?
                """).params(start,10000000+offset,10000000+offset+size).update();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM `release` WHERE released_at=?").param(start).query(Long.class).single()).isEqualTo(size);
    }

    private void clear(Kind kind, LocalDate week) {
        if (kind==Kind.DAILY) jdbc.sql("DELETE FROM trend_daily WHERE trend_date=?").param(week).update();
        else jdbc.sql("DELETE FROM chart_entry WHERE week_start=?").param(boundary(week)).update();
        jdbc.sql("DELETE FROM market_snapshot WHERE kind=? AND period_start=?").params(kind.name(),week).update();
    }

    private String fingerprint(Kind kind, LocalDate week) {
        if (kind==Kind.DAILY) return jdbc.sql("""
                SELECT CONCAT(COUNT(*),':',SUM(release_count),':',SUM(revenue),':',SUM(share_bps))
                FROM trend_daily WHERE trend_date=?
                """).param(week).query(String.class).single();
        return jdbc.sql("""
                SELECT CONCAT(COUNT(*),':',SUM(release_id),':',SUM(popularity),':',SUM(`rank`*release_id))
                FROM chart_entry WHERE week_start=?
                """).param(boundary(week)).query(String.class).single();
    }

    private Timestamp boundary(LocalDate date) {
        return Timestamp.from(date.atStartOfDay(SEOUL).toInstant());
    }

    private List<String> rows(Kind kind, LocalDate week) {
        if (kind == Kind.DAILY) return jdbc.sql("""
                SELECT CONCAT_WS(':',genre_id,release_count,revenue,share_bps,previous_share_bps)
                FROM trend_daily WHERE trend_date=? ORDER BY genre_id
                """).param(week).query(String.class).list();
        return jdbc.sql("""
                SELECT CONCAT_WS(':',genre_id,`rank`,release_id,popularity)
                FROM chart_entry WHERE week_start=? ORDER BY genre_id,`rank`
                """).param(boundary(week)).query(String.class).list();
    }
}
