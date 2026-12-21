package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.nio.file.Files;
import java.nio.file.Path;
import java.time.Duration;
import java.time.LocalDate;
import java.util.UUID;
import java.util.concurrent.CompletableFuture;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.jdbc.support.GeneratedKeyHolder;

class SpotlightLibraryTest extends IntegrationTest {
    private static final String ROOT="/api/v1/market/spotlight";
    @Autowired WeeklySpotlight spotlight;

    @Test
    void expiresForGuestsKeepsPurchaseAndChargesOnce() throws Exception {
        var buyer=newPlayer(350);
        var other=newPlayer(50);
        long genre=genreId("BALLAD");
        String key="fixture-"+UUID.randomUUID();
        var keys=new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO spotlight_track(genre_id,title,asset_key,price,active) VALUES(?,'Test',?,100,true)")
                .params(genre,key).update(keys);
        long id=keys.getKey().longValue();
        String url=ROOT+"/tracks/"+id;
        String body="{\"expectedPrice\":100}";
        assertThat(post(url+"/purchase",buyer.token(),body).status()).isEqualTo(404);
        LocalDate week=spotlight.current();
        jdbc.sql("INSERT INTO weekly_spotlight VALUES(?,?,?,0,CURRENT_TIMESTAMP)").params(week,genre,id).update();
        Path file=Path.of("private/spotlight",key+".mp3");
        Files.createDirectories(file.getParent());
        try {
            assertThat(post(url+"/purchase",buyer.token(),body).status()).isEqualTo(503);
            // Exercise authenticated HTTP delivery without including any copyrighted audio.
            Files.writeString(file,"12345");
            assertThat(get(ROOT,buyer.token()).body().get("pick").get("trackId").asLong()).isEqualTo(id);
            assertThat(get(url+"/audio",other.token()).body().asInt()).isEqualTo(12345);
            assertThat(post(url+"/purchase",other.token(),body).code()).isEqualTo("INSUFFICIENT_CURRENCY");
            assertThat(post(url+"/purchase",buyer.token(),"{\"expectedPrice\":1}").code()).isEqualTo("PRICE_CHANGED");
            var parallel=CompletableFuture.supplyAsync(()->post(url+"/purchase",buyer.token(),body));
            var first=post(url+"/purchase",buyer.token(),body);
            var second=parallel.join();
            assertThat(first.status()).isEqualTo(200);
            assertThat(first.body().get("balance").asLong()).isEqualTo(250);
            assertThat(second.body().get("balance").asLong()).isEqualTo(250);
            assertThat(second.status()).isEqualTo(200);
            assertThat(first.body().get("paid").asLong()+second.body().get("paid").asLong()).isEqualTo(100);
            assertThat(jdbc.sql("SELECT currency FROM agency WHERE id=?").param(buyer.agencyId())
                    .query(Long.class).single()).isEqualTo(250);
            assertThat(jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id=? AND reason='TRACK_PURCHASE'")
                    .param(buyer.agencyId()).query(Integer.class).single()).isOne();
            var until=Duration.between(clock.instant(),week.plusWeeks(1).atStartOfDay(
                    java.time.ZoneId.of("Asia/Seoul")).toInstant());
            clock.advance(until);
            try {
                var owner=relogin(buyer);
                var guest=relogin(other);
                assertThat(get(url+"/audio",guest.token()).status()).isEqualTo(403);
                assertThat(get(url+"/audio",owner.token()).status()).isEqualTo(200);
                assertThat(post(url+"/exchange",guest.token(),body).code()).isEqualTo("INSUFFICIENT_VINYL");
                jdbc.sql("""
                        INSERT INTO item_inventory(agency_id,item_id,quantity)
                        SELECT ?,id,150 FROM item WHERE code='VINYL'
                        """).param(other.agencyId()).update();
                assertThat(post(url+"/exchange",guest.token(),"{\"expectedPrice\":1}").code()).isEqualTo("PRICE_CHANGED");
                var vinylParallel=CompletableFuture.supplyAsync(()->post(url+"/exchange",guest.token(),body));
                var exchange=post(url+"/exchange",guest.token(),body);
                var repeated=vinylParallel.join();
                assertThat(exchange.status()).isEqualTo(200);
                assertThat(repeated.status()).isEqualTo(200);
                assertThat(exchange.body().get("paidVinyl").asInt()+repeated.body().get("paidVinyl").asInt()).isEqualTo(100);
                assertThat(exchange.body().get("vinylBalance").asInt()).isEqualTo(50);
                assertThat(repeated.body().get("vinylBalance").asInt()).isEqualTo(50);
                assertThat(balance(other.agencyId())).isEqualTo(50);
                assertThat(post(url+"/purchase",guest.token(),body).body().get("alreadyOwned").asBoolean()).isTrue();
                assertThat(jdbc.sql("SELECT payment_type FROM spotlight_ownership WHERE agency_id=? AND track_id=?")
                        .params(other.agencyId(),id).query(String.class).single()).isEqualTo("VINYL");
                assertThat(get(url+"/audio",guest.token()).status()).isEqualTo(200);
                var item=get(ROOT+"/tracks",owner.token()).body().get(0);
                assertThat(item.get("owned").asBoolean()).isTrue();
                assertThat(item.get("freeThisWeek").asBoolean()).isFalse();
                assertThat(get("/api/v1/songs",owner.token()).body().get("unlockedCount").asInt()).isZero();
            } finally {
                clock.advance(until.negated());
            }
        } finally {
            Files.deleteIfExists(file);
            jdbc.sql("UPDATE spotlight_track SET active=false WHERE id=?").param(id).update();
        }
    }
}
