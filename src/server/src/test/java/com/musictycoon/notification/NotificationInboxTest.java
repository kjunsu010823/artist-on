package com.musictycoon.notification;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.time.Instant;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

class NotificationInboxTest extends IntegrationTest {
    private static final String API = "/api/v1/notifications";
    @Autowired NotificationService events;

    @Test
    void requiresLoginAndAnActiveAgency() {
        assertThat(get(API, null).status()).isEqualTo(401);
        assertThat(post(API + "/1/read", null, null).status()).isEqualTo(401);
        assertThat(post(API + "/read-all", null, null).status()).isEqualTo(401);
        String guest = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(get(API, guest).code()).isEqualTo("NO_AGENCY");
        assertThat(post(API + "/1/read", guest, null).code()).isEqualTo("NO_AGENCY");
        assertThat(post(API + "/read-all", guest, null).code()).isEqualTo("NO_AGENCY");
    }

    @Test
    void emptyInboxAndInvalidPages() {
        Player p = newPlayer(600);
        JsonNode page = page(p, "");
        assertThat(page.get("notifications").size()).isZero();
        assertThat(page.get("unreadCount").asLong()).isZero();
        assertThat(page.has("nextBeforeId")).isFalse();
        assertRead(post(API + "/read-all", p.token(), null), 0, 0);
        for (String query : new String[]{"limit=0", "limit=-1", "limit=101", "limit=abc", "beforeId=3.5"}) {
            Reply invalid = get(API + "?" + query, p.token());
            assertThat(invalid.status()).isEqualTo(400);
            assertThat(invalid.code()).isEqualTo("INVALID_REQUEST");
        }
        assertThat(post(API + "/abc/read", p.token(), null).code()).isEqualTo("INVALID_REQUEST");
    }

    @Test
    void pagesEventsFromAllFeaturesWithoutMarkingThemReadOrSkippingTies() {
        Player p = newPlayer(600);
        long agency = p.agencyId();
        events.push(agency, "PRODUCTION_DONE", "Production");
        events.push(agency, "TRAINING_DONE", "Training");
        events.pushGigDone(agency, "하람", "행사 대타", 150);
        clock.advance(Duration.ofSeconds(1));
        events.push(agency, "AUCTION_OPENING_SOON", "Auction");
        events.push(agency, "AUCTION_OPEN", "Auction");
        events.push(agency, "AUCTION_OUTBID", "Auction");
        events.push(agency, "AUCTION_WON", "Auction");
        events.push(agency, "AUCTION_UNSOLD", "Auction");
        JsonNode first = page(p, "?limit=3");
        JsonNode items = first.get("notifications");
        assertThat(items.size()).isEqualTo(3);
        assertThat(first.get("unreadCount").asLong()).isEqualTo(8);
        assertThat(items.get(0).get("type").asString()).isEqualTo("AUCTION_UNSOLD");
        assertThat(items.get(1).get("type").asString()).isEqualTo("AUCTION_WON");
        assertThat(items.get(2).get("type").asString()).isEqualTo("AUCTION_OUTBID");
        assertThat(items.get(2).get("linkTarget").asString()).isEqualTo("Auction");
        assertThat(items.get(2).get("read").asBoolean()).isFalse();
        assertThat(items.get(2).has("readAt")).isFalse();
        long cursor = first.get("nextBeforeId").asLong();
        assertThat(cursor).isEqualTo(items.get(2).get("notificationId").asLong());

        events.push(agency, "RANK_UP", null);
        JsonNode second = page(p, "?beforeId=" + cursor + "&limit=5");
        assertThat(second.has("nextBeforeId")).isFalse();
        assertThat(second.get("unreadCount").asLong()).isEqualTo(9);
        JsonNode older = second.get("notifications");
        assertThat(older.size()).isEqualTo(5);
        assertThat(older.get(0).get("type").asString()).isEqualTo("AUCTION_OPEN");
        assertThat(older.get(1).get("type").asString()).isEqualTo("AUCTION_NOTICE");
        assertThat(older.get(2).get("message").asString()).contains("하람", "150");
        assertThat(older.get(2).get("linkTarget").asString()).isEqualTo("Gig");
        assertThat(older.get(3).get("linkTarget").asString()).isEqualTo("Training");
        assertThat(older.get(4).get("linkTarget").asString()).isEqualTo("Production");
        assertThat(page(p, "").get("notifications").get(0).has("linkTarget")).isFalse();
        assertThat(unreadHud(p)).isEqualTo(9);
    }

    @Test
    void singleAndBulkReadsSurviveReloginAndPreserveFirstReadTime() {
        Player p = newPlayer(600);
        Instant since = clock.instant();
        clock.advance(Duration.ofSeconds(1));
        events.push(p.agencyId(), "TRAINING_DONE", "Training");
        events.push(p.agencyId(), "AUCTION_OPEN", "Auction");
        events.push(p.agencyId(), "GIG_DONE", "Gig");
        JsonNode latest = page(p, "?limit=1").get("notifications").get(0);
        String read = API + "/" + latest.get("notificationId").asLong() + "/read";
        assertThat(Instant.parse(latest.get("createdAt").asString())).isEqualTo(clock.instant());
        clock.advance(Duration.ofSeconds(1));
        Instant firstRead = clock.instant();
        assertRead(post(read, p.token(), null), 1, 2);
        assertThat(unreadHud(p)).isEqualTo(2);
        clock.advance(Duration.ofSeconds(10));
        assertRead(post(read, p.token(), null), 0, 2);
        assertRead(post(API + "/read-all", p.token(), null), 2, 0);
        assertRead(post(API + "/read-all", p.token(), null), 0, 0);
        // FR-019 counts events by time, separately from FR-018 read state.
        JsonNode news = get("/api/v1/summary?since=" + since, p.token()).body().get("items");
        assertThat(news.size()).isEqualTo(2);

        Player again = relogin(p);
        JsonNode rows = page(again, "").get("notifications");
        assertThat(rows.size()).isEqualTo(3);
        for (JsonNode row : rows) assertThat(row.get("read").asBoolean()).isTrue();
        assertThat(Instant.parse(rows.get(0).get("readAt").asString())).isEqualTo(firstRead);
        assertThat(unreadHud(again)).isZero();
        events.push(p.agencyId(), "TRAINING_DONE", "Training");
        assertThat(unreadHud(again)).isOne();
    }

    @Test
    void anotherAgencyCannotReadOrUseAnEventAsACursor() {
        Player p = newPlayer(600);
        Player other = newPlayer(600);
        events.push(other.agencyId(), "AUCTION_WON", "Auction");
        long id = page(other, "").get("notifications").get(0).get("notificationId").asLong();
        assertThat(page(p, "").get("notifications").size()).isZero();
        for (long inaccessible : new long[]{id, Long.MAX_VALUE}) {
            Reply read = post(API + "/" + inaccessible + "/read", p.token(), null);
            assertThat(read.status()).isEqualTo(404);
            assertThat(read.code()).isEqualTo("NOTIFICATION_NOT_FOUND");
            assertThat(get(API + "?beforeId=" + inaccessible, p.token()).code()).isEqualTo(read.code());
        }
        events.push(p.agencyId(), "TRAINING_DONE", "Training");
        assertRead(post(API + "/read-all", p.token(), null), 1, 0);
        assertThat(unreadHud(other)).isOne();
    }

    @Test
    void simultaneousReadRequestsOnlyChangeTheRowOnce() throws Exception {
        Player p = newPlayer(600);
        events.push(p.agencyId(), "AUCTION_NOTICE", "Auction");
        long id = page(p, "").get("notifications").get(0).get("notificationId").asLong();
        try (var pool = Executors.newFixedThreadPool(2)) {
            var single = pool.submit(() -> post(API + "/" + id + "/read", p.token(), null));
            var all = pool.submit(() -> post(API + "/read-all", p.token(), null));
            Reply a = single.get(10, TimeUnit.SECONDS);
            Reply b = all.get(10, TimeUnit.SECONDS);
            assertThat(a.status()).isEqualTo(200);
            assertThat(b.status()).isEqualTo(200);
            assertThat(a.body().get("updatedCount").asInt() + b.body().get("updatedCount").asInt()).isOne();
        }
        assertThat(unreadHud(p)).isZero();
    }

    private JsonNode page(Player p, String query) {
        Reply reply = get(API + query, p.token());
        assertThat(reply.status()).isEqualTo(200);
        return reply.body();
    }

    private long unreadHud(Player p) {
        return get("/api/v1/hub/hud", p.token()).body().get("notifications").asLong();
    }

    private static void assertRead(Reply reply, int updated, long unread) {
        assertThat(reply.status()).isEqualTo(200);
        assertThat(reply.body().get("updatedCount").asInt()).isEqualTo(updated);
        assertThat(reply.body().get("unreadCount").asLong()).isEqualTo(unread);
    }
}
