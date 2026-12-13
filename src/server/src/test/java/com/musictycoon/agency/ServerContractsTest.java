package com.musictycoon.agency;

import static com.musictycoon.mail.MailService.MailType.ADMIN_GRANT;
import static com.musictycoon.mail.MailService.MailType.AUCTION_REFUND;
import static com.musictycoon.mail.MailService.MailType.REWARD;
import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.List;

import com.musictycoon.artist.ArtistGrowth;
import com.musictycoon.artist.ArtistLock;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.mail.MailService;
import com.musictycoon.notification.NotificationQuery;
import com.musictycoon.notification.NotificationService;
import com.musictycoon.support.IntegrationTest;
import com.musictycoon.wallet.WalletService;
import org.junit.jupiter.api.Test;
import org.springframework.aop.support.AopUtils;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.context.ApplicationContext;
import org.springframework.transaction.annotation.Transactional;
import tools.jackson.databind.JsonNode;

class ServerContractsTest extends IntegrationTest {
    @Autowired ApplicationContext context;
    @Autowired WalletService wallet;
    @Autowired MailService mail;
    @Autowired MailQuery mailbox;
    @Autowired NotificationService notifications;
    @Autowired NotificationQuery news;

    @Test
    void allNineContractsUseOnlyTheirFeatureImplementation() {
        for (Class<?> type : List.of(ArtistLock.class, ArtistGrowth.class, AgencyGrowth.class, FacilityQuery.class,
                BoothService.class, MailService.class, MailQuery.class, NotificationService.class, NotificationQuery.class)) {
            var beans = context.getBeansOfType(type);
            assertThat(beans).as(type.getSimpleName()).hasSize(1);
            assertThat(AopUtils.getTargetClass(context.getBean(type)).getPackageName())
                    .as(type.getSimpleName()).isEqualTo(type.getPackageName());
        }
    }

    @Test
    void hudAndSummaryExcludeClaimedAndExpiredMailButKeepUnclaimedRefunds() {
        Player player = newPlayer(600);
        long id = player.agencyId();
        mail.send(id, REWARD, 100, "reward", id);
        mail.send(id, ADMIN_GRANT, 200, "grant", id);
        mail.send(id, AUCTION_REFUND, 300, "BID", -id); // Keep synthetic ids separate from live auction bids.
        jdbc.sql("UPDATE mail SET claimed_at = ? WHERE agency_id = ? AND type = 'ADMIN_GRANT'")
                .params(Timestamp.from(clock.instant()), id).update();
        assertMail(player, 2);
        assertMail(newPlayer(600), 0);
        assertThat(wallet.balance(id)).isEqualTo(600);

        clock.advance(Duration.ofDays(30).minusSeconds(1));
        Player back = relogin(player);
        assertMail(back, 2);
        clock.advance(Duration.ofSeconds(1));
        assertMail(back, 1);
        mail.send(id, REWARD, 100, "reward", id);
        mail.send(id, AUCTION_REFUND, 300, "BID", -id);
        assertMail(back, 1);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM mail WHERE agency_id = ?").param(id).query(Long.class).single())
                .isEqualTo(3);
        assertThat(wallet.balance(id)).isEqualTo(600);
    }

    @Test
    @Transactional
    void configuredExpiryOnlyAffectsNewMailAndNotRefunds() {
        long id = createAgency(createUser(), 0);
        mail.send(id, REWARD, 10, "first", id);
        jdbc.sql("UPDATE game_config SET `value` = '2' WHERE `key` = 'mail.expire.days'").update();
        mail.send(id, ADMIN_GRANT, 20, "second", id);
        mail.send(id, AUCTION_REFUND, 30, "BID", -id);
        assertThat(jdbc.sql("""
                        SELECT TIMESTAMPDIFF(DAY, created_at, expires_at) FROM mail WHERE agency_id = ? ORDER BY id
                        """).param(id).query(Integer.class).list()).containsExactly(30, 2, null);
    }

    @Test
    void hudCountsUnreadWhileSummaryShowsNewsAfterLoginWithItsDestination() {
        Player player = newPlayer(100);
        long id = player.agencyId();
        Instant since = clock.instant();
        notifications.push(id, "RANK_UP", null);
        clock.advance(Duration.ofSeconds(2));
        notifications.push(id, "AUCTION_OPENING_SOON", "Auction");
        notifications.push(id, "AUCTION_OPEN", "Auction");
        notifications.push(id, "TRAINING_DONE", "Training");
        notifications.push(createAgency(createUser(), 0), "GIG_DONE", "Gig");
        jdbc.sql("UPDATE notification SET read_at = ? WHERE agency_id = ? AND type = 'TRAINING_DONE'")
                .params(Timestamp.from(clock.instant()), id).update();
        assertThat(news.countSince(id, since)).isEqualTo(1);
        assertThat(news.countSince(id, clock.instant())).isZero();
        wallet.earn(id, 40, "GIG_PAY", new WalletService.Ref("gig_assignment", id));
        JsonNode hud = get("/api/v1/hub/hud", player.token()).body();
        assertThat(hud.get("notifications").asLong()).isEqualTo(3);
        assertThat(hud.get("balance").asLong()).isEqualTo(140);
        clock.advance(Duration.ofSeconds(1));
        JsonNode items = get("/api/v1/summary?since=" + since, player.token()).body().get("items");
        assertThat(items.size()).isEqualTo(1);
        assertThat(items.get(0).get("linkTarget").asString()).isEqualTo("Training");
        assertThat(items.get(0).get("detail").asString()).contains("훈련");
    }

    private void assertMail(Player player, long count) {
        assertThat(mailbox.countUnclaimed(player.agencyId())).isEqualTo(count);
        Reply hud = get("/api/v1/hub/hud", player.token());
        assertThat(hud.status()).isEqualTo(200);
        assertThat(hud.body().get("unclaimedMail").asLong()).isEqualTo(count);
        Reply summary = get("/api/v1/summary", player.token());
        assertThat(summary.status()).isEqualTo(200);
        JsonNode items = summary.body().get("items");
        assertThat(items.size()).isEqualTo(count == 0 ? 0 : 1);
        if (count > 0) {
            assertThat(items.get(0).get("kind").asString()).isEqualTo("MAIL");
            assertThat(items.get(0).get("count").asLong()).isEqualTo(count);
        }
    }
}
