package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.LocalDate;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CompletableFuture;
import java.util.stream.Collectors;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.batch.core.job.Job;
import org.springframework.batch.core.job.parameters.JobParametersBuilder;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;

class WeeklyFanTest extends IntegrationTest {
    static final String API="/api/v1/market/fans";
    @Autowired FanRanking fans;
    @Autowired MarketBatch batch;
    @Autowired @Qualifier("weeklyRewardJob") Job rewards;

    @Test
    void onlyOwnedPaidBandTicketCreditsOnce() {
        var player=newPlayer(2000);
        jdbc.sql("UPDATE agency SET tutorial_done_at=CURRENT_TIMESTAMP WHERE id=?").param(player.agencyId()).update();
        String slots=List.of("VOCAL","PIANO","STRINGS","DRUM").stream().map(code->
                "{\"sessionId\":"+sessionId(code)+",\"artistId\":"+createArtist(player.agencyId(), Map.of(code,120))+"}")
                .collect(Collectors.joining(","));
        var start=post("/api/v1/productions",player.token(),
                "{\"genreId\":"+genreId("BALLAD")+",\"slots\":["+slots+"]}");
        assertThat(start.status()).isEqualTo(201);
        clock.advance(Duration.ofMinutes(7));
        var release=post("/api/v1/productions/"+start.body().get("productionId").asLong()+"/release",player.token(),null);
        assertThat(release.status()).isEqualTo(200);
        String action=API+"/encores/"+release.body().get("releaseId").asLong()+"/complete";
        assertThat(get(API,player.token()).body().get("pending").get(0).get("newFans").asInt()).isEqualTo(68);
        assertThat(post(action,newPlayer(1).token(),null).status()).isEqualTo(404);
        var other=CompletableFuture.supplyAsync(()->post(action,player.token(),null));
        var one=post(action,player.token(),null);
        assertThat(one.body().get("newFans").asInt()+other.join().body().get("newFans").asInt()).isEqualTo(68);
        var profile=get(API,player.token()).body();
        assertThat(profile.get("totalFans").asLong()).isEqualTo(68);
        assertThat(profile.get("pending")).isEmpty();
    }

    @Test
    void boundariesNetTiesAndClaimExactlyOnce() {
        LocalDate week=fans.firstWeek().plusWeeks(30);
        long[] ids=new long[4];
        Player winner=newPlayer(200);
        ids[0]=winner.agencyId();
        for(int i=1;i<4;i++) ids[i]=createAgency(createUser(),1);
        Timestamp start=fans.start(week), end=fans.start(week.plusWeeks(1));
        event(ids[0],1,200,start);
        event(ids[0],2,-50,Timestamp.from(end.toInstant().minusSeconds(1)));
        event(ids[1],1,150,start);
        event(ids[2],1,110,start);
        event(ids[3],1,-1,start);
        event(ids[3],2,900,end);
        event(ids[3],3,900,Timestamp.from(start.toInstant().minusSeconds(1)));
        var shift=Duration.between(clock.instant(),end.toInstant());
        clock.advance(shift);
        try {
            var p=relogin(winner);
            batch.aggregate(MarketAggregation.Kind.WEEKLY,week);
            var board=get(API+"/weekly",p.token()).body();
            assertThat(board.get("items")).hasSize(3);
            assertThat(board.get("mine").get("netFans").asLong()).isEqualTo(150);
            assertThat(board.get("items").get(1).get("rank").asInt()).isEqualTo(1);
            assertThat(board.get("items").get(2).get("rank").asInt()).isEqualTo(3);
            assertThat(get(API+"/weekly?weekStart="+week.plusWeeks(1),p.token()).status()).isEqualTo(400);
            var params=new JobParametersBuilder().addString("period",week.toString()).toJobParameters();
            batch.execute(rewards,params);
            batch.execute(rewards,params);
            var mail=jdbc.sql("""
                    SELECT m.id FROM mail m JOIN weekly_chart_reward r ON m.source_id=r.id
                    WHERE r.week_start=? AND m.agency_id=? AND m.source_type='WEEKLY_FANS'
                      AND m.title='주간 팬 랭킹 보상'
                    """).params(week,p.agencyId()).query(Long.class).single();
            assertThat(post("/api/v1/mail/"+mail+"/claim",p.token(),null).status()).isEqualTo(200);
            assertThat(post("/api/v1/mail/"+mail+"/claim",p.token(),null).status()).isEqualTo(409);
            assertThat(balance(p.agencyId())).isEqualTo(1200);
        } finally {
            clock.advance(shift.negated());
        }
    }

    private void event(long id,int source,int amount,Timestamp when) {
        jdbc.sql("INSERT INTO fan_event(agency_id,source_type,source_id,delta,occurred_at) VALUES(?,'TEST',?,?,?)")
                .params(id,source,amount,when).update();
    }
}
