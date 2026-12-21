package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.time.LocalDate;
import java.util.concurrent.CompletableFuture;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;

class WeeklySignalsTest extends IntegrationTest {
    private static final String API="/api/v1/market/studio/listening";
    @Autowired FanRanking fans;
    @Autowired WeeklySpotlight spotlight;

    private String counters(int source,int ballad,int rnb) {
        return """
                {"sourceKey":"%032x","ballad":%d,"rnb":%d}
                """.formatted(source,ballad,rnb);
    }

    private long total(long agency,LocalDate week) {
        return jdbc.sql("SELECT ballad+rnb FROM studio_listening WHERE week_start=? AND agency_id=?")
                .params(week,agency).query(Long.class).optional().orElse(0L);
    }

    @Test
    void concurrentReorderedAndLateCountersCountOnlyNewSeconds() {
        var a=newPlayer(1);
        var week=spotlight.current();
        assertThat(post(API,null,counters(1,10,20)).status()).isEqualTo(401);
        assertThat(post(API,a.token(),counters(1,-1,1)).status()).isEqualTo(400);
        var race=CompletableFuture.supplyAsync(()->post(API,a.token(),counters(1,60,20)));
        assertThat(post(API,a.token(),counters(1,70,10)).status()).isEqualTo(200);
        assertThat(race.join().status()).isEqualTo(200);
        assertThat(total(a.agencyId(),week)).isEqualTo(90);
        post(API,a.token(),counters(2,604800,604800));
        assertThat(total(a.agencyId(),week)).isEqualTo(604800);
        var delta=Duration.between(clock.instant(),fans.start(week.plusWeeks(1)).toInstant());
        clock.advance(delta);
        try {
            var token=relogin(a).token();
            post(API,token,counters(1,70,20));
            post(API,token,counters(2,604800,604800));
            assertThat(total(a.agencyId(),week.plusWeeks(1))).isZero();
            post(API,token,counters(1,72,20));
            assertThat(total(a.agencyId(),week.plusWeeks(1))).isEqualTo(2);
        } finally {
            clock.advance(delta.negated());
        }
    }

    @Test
    void allSignalsGiveOneVoteAndListeningAloneCompetesEqually() {
        var week=fans.firstWeek().plusWeeks(72);
        var delta=Duration.between(clock.instant(),fans.start(week).toInstant());
        clock.advance(delta);
        try {
            var a=newPlayer(100);
            var b=newPlayer(100);
            for (String code:new String[]{"BALLAD","RNB"})
                jdbc.sql("INSERT INTO spotlight_track(genre_id,title,asset_key,price,active) VALUES(?,'Mix',?,20,true)")
                        .params(genreId(code),"mix-"+code).update();
            assertThat(post(API,a.token(),counters(10,300,100)).status()).isEqualTo(200);
            assertThat(post(API,b.token(),counters(11,0,60000)).status()).isEqualTo(200);
            // A: 75% ballad listening, 100% ballad releases and 100% R&B shows from an older release.
            jdbc.sql("""
                    INSERT INTO studio_release(agency_id,event_key,track_no,genre_id,snapshot,fan_award,released_at,performed_at)
                    VALUES(?,REPEAT('a',32),1,?,'001111',68,?,NULL),(?,REPEAT('b',32),4,?,'001111',68,?,?)
                    """).params(a.agencyId(),genreId("BALLAD"),fans.start(week),a.agencyId(),genreId("RNB"),
                            fans.start(week.minusWeeks(1)),fans.start(week)).update();
            clock.advance(Duration.ofDays(7));
            delta=delta.plusDays(7);
            spotlight.publish(week.plusWeeks(1));
            spotlight.publish(week.plusWeeks(1));
            // (50 * .75 + 30 + 0) / 2 = 33.75%, regardless of B listening 150 times as long.
            assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=? AND genre_id=?")
                    .params(week.plusWeeks(1),genreId("BALLAD")).query(Integer.class).single()).isEqualTo(3375);
            assertThat(jdbc.sql("SELECT SUM(weight_bps) FROM spotlight_weight WHERE week_start=?")
                    .param(week.plusWeeks(1)).query(Integer.class).single()).isEqualTo(10000);
        } finally {
            clock.advance(delta.negated());
            jdbc.sql("UPDATE spotlight_track SET active=false WHERE asset_key LIKE 'mix-%'").update();
        }
    }
}
