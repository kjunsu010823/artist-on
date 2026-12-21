package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.concurrent.CompletableFuture;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;

@org.springframework.test.context.TestPropertySource(properties="musictycoon.weekly-competition=true")
class StudioSyncTest extends IntegrationTest {
    private static final String API="/api/v1/market/studio/plays", FANS="/api/v1/market/fans";
    @Autowired FanRanking fans;
    @Autowired WeeklySpotlight spotlight;
    @Autowired MarketBatch batch;

    private String play(int key,int track,boolean performed) {
        return """
                {"eventKey":"%032x","track":%d,"levels":[1,1,1,1],"rank":0,"producer":0,"performed":%b}
                """.formatted(key,track,performed);
    }

    @Test
    void checksOwnerUnlockRequirementsAndImmutableRecording() {
        var p=newPlayer(100);
        var data=play(101,1,true);
        assertThat(post(API,null,data).status()).isEqualTo(401);
        for (var invalid:new String[]{play(101,0,true),play(101,7,true),play(101,2,true),
                data.replace("1,1,1,1","3,3,3"),data.replace("1,1,1,1","0,0,0,0"),
                data.replace("1,1,1,1","1,1,1,4")})
            assertThat(post(API,p.token(),invalid).status()).isEqualTo(400);
        assertThat(post(API,p.token(),data).body().get("creditedFans").asInt()).isEqualTo(68);
        assertThat(post(API,p.token(),data.replace("1,1,1,1","3,3,3,3")).status()).isEqualTo(409);
        assertThat(post(API,p.token(),play(102,1,true)).status()).isEqualTo(409);
        assertThat(post(API,newPlayer(100).token(),data).status()).isEqualTo(409);
        assertThat(get(FANS,p.token()).body().get("totalFans").asInt()).isEqualTo(68);
    }

    @Test
    void closedWeekRollsBackCombinedDelivery() {
        var week=fans.firstWeek().plusWeeks(64);
        var shift=Duration.between(clock.instant(),fans.start(week).toInstant());
        clock.advance(shift);
        try {
            var p=newPlayer(100);
            jdbc.sql("INSERT INTO fan_week(week_start,closed) VALUES(?,true)").param(week).update();
            assertThat(post(API,p.token(),play(301,1,true)).code()).isEqualTo("FAN_WEEK_CLOSED");
            assertThat(jdbc.sql("SELECT COUNT(*) FROM studio_release WHERE agency_id=?")
                    .param(p.agencyId()).query(Integer.class).single()).isZero();
        } finally {
            clock.advance(shift.negated());
        }
    }

    @Test
    void concurrentRetriesCountOnceAndReachBothWeeklyJobs() {
        var week=fans.firstWeek().plusWeeks(61);
        var shift=Duration.between(clock.instant(),fans.start(week).toInstant().plusSeconds(10));
        clock.advance(shift);
        try {
            var a=newPlayer(100);
            var b=newPlayer(100);
            for (var code:new String[]{"BALLAD","RNB"})
                jdbc.sql("INSERT INTO spotlight_track(genre_id,title,asset_key,price,active) VALUES(?,'Sync',?,20,true)")
                        .params(genreId(code),"sync-"+code).update();
            assertThat(post(API,a.token(),play(201,1,false)).status()).isEqualTo(200);
            assertThat(get(FANS,a.token()).body().get("weekDelta").asInt()).isZero();
            var race=CompletableFuture.supplyAsync(()->post(API,a.token(),play(201,1,true)));
            var other=post(API,a.token(),play(201,1,true));
            assertThat(other.body().get("creditedFans").asInt()+race.join().body().get("creditedFans").asInt()).isEqualTo(68);
            assertThat(post(API,a.token(),play(201,1,false)).body().get("performed").asBoolean()).isTrue();
            assertThat(post(API,b.token(),play(202,4,false)).status()).isEqualTo(200);
            assertThat(get(FANS,a.token()).body().get("weekDelta").asInt()).isEqualTo(68);
            // A splits the 30 release points, with 20 performance points for ballad. B votes entirely R&B.
            long genre=genreId("RNB");
            var keys=new org.springframework.jdbc.support.GeneratedKeyHolder();
            jdbc.sql("""
                    INSERT INTO production(agency_id,genre_id,target_song_id,status,cost,started_at,ends_at)
                    VALUES(?,?,(SELECT MIN(id) FROM song WHERE genre_id=?),'RELEASED',100,?,?)
                    """).params(a.agencyId(),genre,genre,fans.start(week),fans.start(week)).update(keys);
            jdbc.sql("""
                    INSERT INTO `release`(production_id,agency_id,genre_id,cover_key,filled_sessions,score,revenue,unlock_passed,released_at)
                    VALUES(?,?,?,'test',4,80,800,true,?)
                    """).params(keys.getKey().longValue(),a.agencyId(),genre,fans.start(week)).update();
            clock.advance(Duration.ofDays(7));
            shift=shift.plusDays(7);
            batch.aggregate(MarketAggregation.Kind.WEEKLY,week);
            spotlight.publish(week.plusWeeks(1));
            assertThat(jdbc.sql("SELECT share_bps FROM spotlight_weight WHERE week_start=? AND genre_id=?")
                    .params(week.plusWeeks(1),genre).query(Integer.class).single()).isEqualTo(6500);
            var token=relogin(a).token();
            assertThat(get(FANS+"/weekly",token).body().get("mine").get("netFans").asInt()).isEqualTo(68);
            assertThat(post(API,token,play(201,1,true)).body().get("creditedFans").asInt()).isZero();
            assertThat(get(FANS,token).body().get("weekDelta").asInt()).isZero();
            var next=relogin(b).token();
            assertThat(post(API,next,play(202,4,true)).status()).isEqualTo(200);
            assertThat(get(FANS,next).body().get("weekDelta").asInt()).isEqualTo(68);
        } finally {
            clock.advance(shift.negated());
            jdbc.sql("UPDATE spotlight_track SET active=false WHERE asset_key LIKE 'sync-%'").update();
        }
    }
}
