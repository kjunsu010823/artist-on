package com.musictycoon.mail;

import static com.musictycoon.mail.MailService.MailType.REWARD;
import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

/** FR-007 and FLOW-08. Exercise the player endpoints against real operator mail and MySQL. */
class MailboxTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/mail";
    private static final String ALL = ROOT + "/claim-all";
    private static final String USERS = "/admin/api/users/";
    private static final Duration LIFETIME = Duration.ofDays(30);

    @Autowired MailService mail;

    @Test
    void archiveOnlyClaimedMailWithoutAllowingRewardReplay() {
        Player p = newPlayer(100);
        Player other = newPlayer(0);
        mail.send(p.agencyId(), REWARD, 30, "archive_reward", p.agencyId());
        long claimedId = inbox(p).get("mails").get(0).get("mailId").asLong();
        ok(claim(p, claimedId));
        mail.send(p.agencyId(), REWARD, 50, "pending_reward", p.agencyId());
        ok(post(ROOT + "/archive-claimed", other.token(), "{}"));
        assertThat(inbox(p).get("mails").size()).isEqualTo(2);
        JsonNode board = ok(post(ROOT + "/archive-claimed", p.token(), "{}"));
        assertThat(board.get("mails").size()).isOne();
        assertThat(board.get("unclaimedCount").asInt()).isOne();
        assertThat(board.get("mails").get(0).get("claimed").asBoolean()).isFalse();
        mail.send(p.agencyId(), REWARD, 30, "archive_reward", p.agencyId());
        assertThat(claim(p, claimedId).code()).isEqualTo("MAIL_CLAIMED");
        assertThat(ok(post(ALL, p.token(), "{}")).get("claimedCount").asInt()).isOne();
        assertThat(balance(p.agencyId())).isEqualTo(180);
        assertThat(ok(post(ROOT + "/archive-claimed", p.token(), "{}")).get("mails").size()).isZero();
    }

    @Test
    void onlyAnActiveAgencyCanSeeOrCollectItsOwnMail() {
        Player owner = newPlayer(300);
        Player other = newPlayer(0);
        mail.send(owner.agencyId(), REWARD, 40, "own_reward", owner.agencyId());
        long id = inbox(owner).get("mails").get(0).get("mailId").asLong();
        assertThat(get(ROOT, null).status()).isEqualTo(401);
        assertThat(post(ALL, null, "{}").status()).isEqualTo(401);
        String guest = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(get(ROOT, guest).code()).isEqualTo("NO_AGENCY");
        assertThat(inbox(other).get("mails").size()).isZero();
        Reply foreign = claim(other, id);
        assertThat(foreign.status()).isEqualTo(404);
        assertThat(foreign.code()).isEqualTo("MAIL_NOT_FOUND");
        assertThat(claim(other, Long.MAX_VALUE).code()).isEqualTo(foreign.code());
        assertThat(ok(post(ALL, other.token(), "{}")).get("claimedCount").asInt()).isZero();
        assertThat(balance(other.agencyId())).isZero();
        assertThat(inbox(owner).get("unclaimedCount").asInt()).isOne();
        assertThat(balance(owner.agencyId())).isEqualTo(300);
    }

    @Test
    void operatorCurrencyReachesWalletLedgerHudAndSummaryExactlyOnce() {
        Player p = newPlayer(600);
        String op = createOperator("OPERATOR");
        ok(post(USERS + p.userId() + "/grant", op, "{\"amount\":250,\"reason\":\"점검 보상\"}"));
        JsonNode letter = inbox(p).get("mails").get(0);
        long id = letter.get("mailId").asLong();
        assertThat(letter.get("type").asString()).isEqualTo("ADMIN_GRANT");
        assertThat(letter.get("currencyAmount").asLong()).isEqualTo(250);
        assertThat(letter.get("itemId").asLong()).isZero();
        assertThat(letter.get("remainingSeconds").asLong()).isEqualTo(LIFETIME.toSeconds());
        assertThat(letter.get("claimed").asBoolean()).isFalse();
        assertThat(balance(p.agencyId())).isEqualTo(600);
        assertCounts(p, 1);

        JsonNode received = ok(claim(p, id));
        assertThat(received.get("currency").asLong()).isEqualTo(850);
        assertThat(received.get("claimedCount").asInt()).isOne();
        assertThat(received.get("mails").get(0).get("claimed").asBoolean()).isTrue();
        assertCounts(p, 0);
        Player back = relogin(p);
        Reply retry = claim(back, id);
        assertThat(retry.status()).isEqualTo(409);
        assertThat(retry.code()).isEqualTo("MAIL_CLAIMED");
        assertThat(ok(post(ALL, back.token(), "{}")).get("claimedCount").asInt()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(850);
        assertThat(jdbc.sql("""
                        SELECT ref_id FROM currency_ledger WHERE agency_id = ? AND reason = 'MAIL_CLAIM'
                        AND ref_type = 'mail' AND delta = 250 AND balance_after = 850
                        """).param(p.agencyId()).query(Long.class).list()).containsExactly(id);
    }

    @Test
    void itemGrantsStackOnlyAfterReceiptAndOperatorRevocationsAreImmediatelyVisible() {
        Player p = newPlayer(600);
        String op = createOperator("OPERATOR");
        long itemId = register(op, p);
        grantItem(op, p, itemId, 3);
        JsonNode before = inbox(p);
        assertThat(before.get("inventory").size()).isZero();
        JsonNode letter = before.get("mails").get(0);
        assertThat(letter.get("itemName").asString()).isEqualTo("기념 배지");
        assertThat(letter.get("itemQty").asInt()).isEqualTo(3);
        assertThat(letter.get("currencyAmount").asLong()).isZero();
        long id = letter.get("mailId").asLong();
        assertThat(revoke(op, p, itemId, 1).code()).isEqualTo("INSUFFICIENT_ITEM");
        assertItem(ok(claim(p, id)), itemId, 3);
        assertThat(claim(p, id).code()).isEqualTo("MAIL_CLAIMED");
        grantItem(op, p, itemId, 2);
        grantItem(op, p, itemId, 4);
        JsonNode all = ok(post(ALL, p.token(), "{}"));
        assertThat(all.get("claimedCount").asInt()).isEqualTo(2);
        assertItem(all, itemId, 9);
        assertThat(ok(revoke(op, p, itemId, 2)).get("afterValue").asInt()).isEqualTo(7);
        assertItem(inbox(relogin(p)), itemId, 7);
        JsonNode detail = ok(get(USERS + p.userId(), op));
        assertThat(detail.get("items").get(0).get("quantity").asInt()).isEqualTo(7);
        assertThat(detail.get("ledger").size()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(600);
        ok(revoke(op, p, itemId, 7));
        assertThat(inbox(relogin(p)).get("inventory").size()).isZero();
    }

    @Test
    void rejectBlankItemDefinitionsAndUseTheCodeForExistingNamelessItems() {
        Player p = newPlayer(0);
        String op = createOperator("OPERATOR");
        String code = "MAIL_" + p.userId();
        for (String invalid : List.of(
                "{\"code\":\"" + code + "\",\"name\":\"   \"}",
                "{\"code\":\"" + code + "\"}",
                "{\"name\":\"기념 배지\"}")) {
            Reply reply = post("/admin/api/items", op, invalid);
            assertThat(reply.status()).isEqualTo(400);
            assertThat(reply.code()).isEqualTo("INVALID_REQUEST");
        }

        // The old registration endpoint stripped spaces after validation and saved an empty string.
        long id = register(op, p);
        jdbc.sql("UPDATE item SET name = '' WHERE id = ?").param(id).update();
        grantItem(op, p, id, 2);
        JsonNode letter = inbox(p).get("mails").get(0);
        assertThat(letter.get("itemName").asString()).isEqualTo(code);
        mail.send(p.agencyId(), REWARD, 10, "alongside_item", p.agencyId());
        JsonNode received = ok(post(ALL, p.token(), "{}"));
        assertThat(received.get("claimedCount").asInt()).isEqualTo(2);
        assertThat(received.get("currency").asLong()).isEqualTo(10);
        assertThat(received.get("inventory").get(0).get("name").asString()).isEqualTo(code);
        JsonNode detail = ok(get(USERS + p.userId(), op));
        assertThat(detail.get("items").get(0).get("name").asString()).isEqualTo(code);
        assertThat(detail.get("audits").get(0).get("itemName").asString()).isEqualTo(code);
    }

    @Test
    void thirtyDayBoundaryHidesExpiredAndClaimedMailIncludingLegacyRowsWithoutAnExpiry() {
        Player p = newPlayer(0);
        String op = createOperator("OPERATOR");
        long itemId = register(op, p);
        grantItem(op, p, itemId, 7);
        mail.send(p.agencyId(), REWARD, 80, "boundary", p.agencyId());
        // Older normal mail may lack expires_at. It must not become a permanent auction refund.
        jdbc.sql("""
                        INSERT INTO mail (agency_id, type, title, currency_amount, source_type, source_id, created_at)
                        VALUES (?, 'REWARD', '이전 보상', 10, 'legacy_reward', ?, ?)
                        """).params(p.agencyId(), p.agencyId(), Timestamp.from(clock.instant().truncatedTo(ChronoUnit.SECONDS))).update();
        clock.advance(LIFETIME.minusSeconds(1));
        Player back = relogin(p);
        JsonNode before = inbox(back);
        assertThat(before.get("unclaimedCount").asInt()).isEqualTo(3);
        for (JsonNode letter : before.get("mails"))
            assertThat(letter.get("remainingSeconds").asLong()).isOne();
        long reward = before.get("mails").valueStream().filter(l -> l.get("currencyAmount").asLong() == 80)
                .findFirst().orElseThrow().get("mailId").asLong();
        ok(claim(back, reward));
        assertCounts(back, 2);
        clock.advance(Duration.ofSeconds(1));
        assertCounts(back, 0);
        assertThat(inbox(back).get("mails").size()).isZero();
        for (JsonNode letter : before.get("mails")) {
            long id = letter.get("mailId").asLong();
            if (id == reward) continue;
            Reply expired = claim(back, id);
            assertThat(expired.status()).isEqualTo(409);
            assertThat(expired.code()).isEqualTo("MAIL_EXPIRED");
        }
        JsonNode after = ok(post(ALL, back.token(), "{}"));
        assertThat(after.get("claimedCount").asInt()).isZero();
        assertThat(after.get("inventory").size()).isZero();
        assertThat(after.get("currency").asLong()).isEqualTo(80);
        assertThat(ok(get(USERS + p.userId(), createOperator("VIEWER"))).get("unclaimedMail").asInt()).isZero();
    }

    @Test
    void onlyReceivedHistoryIsLimitedAndUnclaimedLettersAlwaysComeFirst() {
        Player p = newPlayer(0);
        for (int i = 1; i <= 32; i++) mail.send(p.agencyId(), REWARD, i, "history_" + i, p.agencyId());
        assertThat(inbox(p).get("mails").size()).isEqualTo(32);
        JsonNode received = ok(post(ALL, p.token(), "{}"));
        assertThat(received.get("claimedCount").asInt()).isEqualTo(32);
        assertThat(received.get("currency").asLong()).isEqualTo(528);
        mail.send(p.agencyId(), REWARD, 90, "unclaimed", p.agencyId());
        mail.send(p.agencyId(), REWARD, 100, "latest", p.agencyId());
        JsonNode results = inbox(p).get("mails");
        assertThat(results.size()).isEqualTo(32);
        assertThat(results.get(0).get("currencyAmount").asLong()).isEqualTo(100);
        assertThat(results.get(1).get("currencyAmount").asLong()).isEqualTo(90);
        assertThat(results.get(2).get("claimed").asBoolean()).isTrue();
        assertThat(results.get(2).get("currencyAmount").asLong()).isEqualTo(32);
        assertThat(results.get(31).get("currencyAmount").asLong()).isEqualTo(3);
    }

    @Test
    void simultaneousSingleAndBulkClaimsPayBothPartsOfARewardOnce() throws Exception {
        Player p = newPlayer(20);
        long item = register(createOperator("OPERATOR"), p);
        long id = mixedReward(p, item);
        mail.send(p.agencyId(), REWARD, 5, "extra_reward", p.agencyId());
        var gate = new CyclicBarrier(2);
        try (var pool = Executors.newFixedThreadPool(2)) {
            var single = pool.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return claim(p, id);
            });
            var all = pool.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return post(ALL, p.token(), "{}");
            });
            Reply individual = single.get(20, TimeUnit.SECONDS);
            JsonNode bulk = ok(all.get(20, TimeUnit.SECONDS));
            if (bulk.get("claimedCount").asInt() == 2) {
                assertThat(individual.code()).isEqualTo("MAIL_CLAIMED");
            } else {
                assertThat(bulk.get("claimedCount").asInt()).isOne();
                assertThat(ok(individual).get("claimedCount").asInt()).isOne();
            }
        }
        JsonNode after = inbox(relogin(p));
        assertThat(after.get("currency").asLong()).isEqualTo(65);
        assertThat(after.get("unclaimedCount").asInt()).isZero();
        assertItem(after, item, 2);
        assertThat(jdbc.sql("SELECT delta FROM currency_ledger WHERE agency_id = ?")
                .param(p.agencyId()).query(Long.class).list()).containsExactlyInAnyOrder(5L, 40L);
    }

    @Test
    void itemOverflowLeavesMoneyAndMailUntouchedAndAllowsRetryAfterRevocation() {
        Player p = newPlayer(20);
        String op = createOperator("OPERATOR");
        long item = register(op, p);
        jdbc.sql("INSERT INTO item_inventory (agency_id, item_id, quantity) VALUES (?, ?, ?)")
                .params(p.agencyId(), item, Integer.MAX_VALUE - 1).update();
        long id = mixedReward(p, item);
        mail.send(p.agencyId(), REWARD, 5, "extra_reward", p.agencyId());
        assertThat(claim(p, id).code()).isEqualTo("MAIL_OVERFLOW");
        assertThat(post(ALL, p.token(), "{}").code()).isEqualTo("MAIL_OVERFLOW");
        assertThat(balance(p.agencyId())).isEqualTo(20);
        assertThat(inbox(p).get("unclaimedCount").asInt()).isEqualTo(2);
        assertItem(inbox(p), item, Integer.MAX_VALUE - 1);
        assertThat(ok(get(USERS + p.userId(), op)).get("ledger").size()).isZero();
        ok(revoke(op, p, item, 1));
        JsonNode retry = ok(post(ALL, p.token(), "{}"));
        assertThat(retry.get("currency").asLong()).isEqualTo(65);
        assertItem(retry, item, Integer.MAX_VALUE);
    }

    @Test
    void operatorGrantRejectsAnOverflowBeforeWritingTheAuditOrLetterButAllowsTheExactLimit() {
        Player p = newPlayer(Long.MAX_VALUE - 10);
        String op = createOperator("OPERATOR");
        String grant = USERS + p.userId() + "/grant";
        Reply refused = post(grant, op, "{\"amount\":11,\"reason\":\"한도 초과\"}");
        assertThat(refused.status()).isEqualTo(409);
        assertThat(refused.code()).isEqualTo("MAIL_OVERFLOW");
        assertThat(ok(get(USERS + p.userId(), op)).get("audits").size()).isZero();
        assertThat(inbox(p).get("mails").size()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(Long.MAX_VALUE - 10);

        JsonNode audit = ok(post(grant, op, "{\"amount\":10,\"reason\":\"한도 이내\"}"));
        assertThat(audit.get("afterValue").asLong()).isEqualTo(Long.MAX_VALUE);
        assertThat(ok(post(ALL, p.token(), "{}")).get("currency").asLong()).isEqualTo(Long.MAX_VALUE);
        assertThat(balance(p.agencyId())).isEqualTo(Long.MAX_VALUE);
    }

    @Test
    void bulkCurrencyOverflowDoesNotPartiallyCollectMail() {
        Player p = newPlayer(Long.MAX_VALUE - 10);
        mail.send(p.agencyId(), REWARD, 7, "first_credit", p.agencyId());
        mail.send(p.agencyId(), REWARD, 4, "second_credit", p.agencyId());
        Reply result = post(ALL, p.token(), "{}");
        assertThat(result.status()).isEqualTo(409);
        assertThat(result.code()).isEqualTo("MAIL_OVERFLOW");
        assertThat(inbox(p).get("unclaimedCount").asInt()).isEqualTo(2);
        assertThat(balance(p.agencyId())).isEqualTo(Long.MAX_VALUE - 10);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id = ?")
                .param(p.agencyId()).query(Long.class).single()).isZero();
    }

    private JsonNode inbox(Player p) {
        return ok(get(ROOT, p.token()));
    }

    private Reply claim(Player p, long id) {
        return post(ROOT + "/" + id + "/claim", p.token(), "{}");
    }

    private void assertCounts(Player p, int expected) {
        assertThat(inbox(p).get("unclaimedCount").asInt()).isEqualTo(expected);
        assertThat(ok(get("/api/v1/hub/hud", p.token())).get("unclaimedMail").asInt()).isEqualTo(expected);
        List<JsonNode> summary = ok(get("/api/v1/summary", p.token())).get("items").valueStream()
                .filter(item -> "MAIL".equals(item.get("kind").asString())).toList();
        assertThat(summary).hasSize(expected > 0 ? 1 : 0);
        if (expected > 0) {
            assertThat(summary.getFirst().get("count").asInt()).isEqualTo(expected);
            assertThat(summary.getFirst().get("linkTarget").asString()).isEqualTo("Mail");
        }
    }

    private long register(String op, Player p) {
        Reply result = post("/admin/api/items", op,
                "{\"code\":\"MAIL_" + p.userId() + "\",\"name\":\"기념 배지\"}");
        assertThat(result.status()).isEqualTo(201);
        return result.body().get("id").asLong();
    }

    private void grantItem(String op, Player p, long itemId, int qty) {
        ok(post(USERS + p.userId() + "/grant-item", op, itemRequest(itemId, qty)));
    }

    private Reply revoke(String op, Player p, long itemId, int qty) {
        return post(USERS + p.userId() + "/revoke-item", op, itemRequest(itemId, qty));
    }

    private static String itemRequest(long id, int qty) {
        return "{\"itemId\":%d,\"quantity\":%d,\"reason\":\"우편 검증\"}".formatted(id, qty);
    }

    private long mixedReward(Player p, long item) {
        mail.send(p.agencyId(), REWARD, 40, "mixed", p.agencyId());
        jdbc.sql("UPDATE mail SET item_id = ?, item_qty = 2 WHERE agency_id = ? AND source_type = 'mixed'")
                .params(item, p.agencyId()).update();
        return inbox(p).get("mails").get(0).get("mailId").asLong();
    }

    private static void assertItem(JsonNode board, long itemId, int quantity) {
        assertThat(board.get("inventory").size()).isOne();
        JsonNode holding = board.get("inventory").get(0);
        assertThat(holding.get("itemId").asLong()).isEqualTo(itemId);
        assertThat(holding.get("name").asString()).isEqualTo("기념 배지");
        assertThat(holding.get("quantity").asInt()).isEqualTo(quantity);
    }

    private static JsonNode ok(Reply result) {
        assertThat(result.status()).as("Response %s", result.body()).isEqualTo(200);
        return result.body();
    }
}
