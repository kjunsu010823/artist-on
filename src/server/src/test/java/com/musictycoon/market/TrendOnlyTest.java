package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.ApplicationContext;

class TrendOnlyTest extends IntegrationTest {
    @Autowired ApplicationContext context;
    @Autowired MarketAggregation market;

    @Test
    void defaultStopsRankJobsBoardsAndClaimsButKeepsMusicWalletAndFans() {
        var p=newPlayer(100);
        assertThat(context.containsBean("weeklyRewardJob")).isFalse();
        assertThat(context.getBeansOfType(WeeklyRewardScheduler.class)).isEmpty();
        assertThat(market.aggregate(MarketAggregation.Kind.WEEKLY,
                market.latestClosed(MarketAggregation.Kind.WEEKLY))).isFalse();
        for (String path:new String[]{"fans/weekly","charts","fans/rewards"})
            assertThat(get("/api/v1/market/"+path,p.token()).status()).isEqualTo(404);
        assertThat(get("/api/v1/market/fans",p.token()).status()).isEqualTo(200);
        assertThat(get("/api/v1/market/spotlight",p.token()).status()).isEqualTo(200);
        jdbc.sql("INSERT INTO item_inventory(agency_id,item_id,quantity) SELECT ?,id,17 FROM item WHERE code='VINYL'").param(p.agencyId()).update();
        for (String source:new String[]{"WEEKLY_FANS","WEEKLY_CHART"}) {
            jdbc.sql("""
                    INSERT INTO mail(agency_id,type,title,currency_amount,source_type,source_id,created_at)
                    VALUES(?,'REWARD','old',123,?,?,?)
                    """).params(p.agencyId(),source,900000+p.agencyId(),java.sql.Timestamp.from(clock.instant())).update();
        }
        var id=jdbc.sql("SELECT MAX(id) FROM mail WHERE agency_id=?").param(p.agencyId()).query(Long.class).single();
        assertThat(get("/api/v1/mail",p.token()).body().get("mails")).isEmpty();
        assertThat(post("/api/v1/mail/"+id+"/claim",p.token(),null).status()).isEqualTo(404);
        assertThat(post("/api/v1/mail/claim-all",p.token(),null).body().get("claimedCount").asInt()).isZero();
        assertThat(get("/api/v1/market/spotlight/wallet",p.token()).body().get("vinylBalance").asInt()).isEqualTo(17);
    }
}
