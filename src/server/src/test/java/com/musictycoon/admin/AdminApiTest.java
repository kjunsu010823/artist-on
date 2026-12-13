package com.musictycoon.admin;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.LocalDate;
import java.time.ZoneId;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class AdminApiTest extends IntegrationTest {

    @Test
    void loginRefusesWrongPasswordsAndTokensStayInTheirOwnApi() {
        String operator = createOperator("OPERATOR");
        assertThat(post("/admin/api/auth/login", null, "{\"loginId\":\"nobody\",\"password\":\"x\"}").code())
                .isEqualTo("ADMIN_LOGIN_FAILED");
        Player p = newPlayer(0);
        assertThat(get("/admin/api/users", p.token()).status()).isEqualTo(401);
        assertThat(get("/api/v1/settings", operator).status()).isEqualTo(401);
        assertThat(get("/admin/api/users", null).status()).isEqualTo(401);
    }

    @Test
    void fiveWrongPasswordsLockTheLoginForFiveMinutes() {
        createOperator("VIEWER");
        String login = "lock.target";
        jdbc.sql("INSERT INTO admin_user (login_id, password_hash, role) VALUES (?, ?, 'VIEWER')")
                .params(login, passwords.encode("right-password-1")).update();
        for (int i = 0; i < 5; i++)
            assertThat(post("/admin/api/auth/login", null, "{\"loginId\":\"" + login + "\",\"password\":\"wrong\"}").code())
                    .isEqualTo("ADMIN_LOGIN_FAILED");
        String right = "{\"loginId\":\"" + login + "\",\"password\":\"right-password-1\"}";
        assertThat(post("/admin/api/auth/login", null, right).code()).isEqualTo("ADMIN_LOGIN_LOCKED");
        clock.advance(java.time.Duration.ofMinutes(6));
        assertThat(post("/admin/api/auth/login", null, right).status()).isEqualTo(200);
    }

    @Test
    void operatorGrantsByMailRevokesAtOnceAndEverythingIsAudited() {
        Player p = newPlayer(1000);
        String viewer = createOperator("VIEWER");
        String operator = createOperator("OPERATOR");

        JsonNode found = get("/admin/api/users?query=" + p.userId(), viewer).body();
        assertThat(found.get(0).get("currency").asLong()).isEqualTo(1000);
        assertThat(post("/admin/api/users/" + p.userId() + "/grant", viewer, "{\"amount\":10,\"reason\":\"x\"}").status())
                .isEqualTo(403);

        Reply grant = post("/admin/api/users/" + p.userId() + "/grant", operator,
                "{\"amount\":500,\"reason\":\"점검 보상\"}");
        assertThat(grant.status()).isEqualTo(200);
        assertThat(grant.body().get("afterValue").asLong()).isEqualTo(1500);
        assertThat(balance(p.agencyId())).isEqualTo(1000); // arrives when the mail is claimed
        assertThat(jdbc.sql("SELECT currency_amount FROM mail WHERE agency_id = ? AND type = 'ADMIN_GRANT'")
                .param(p.agencyId()).query(Long.class).single()).isEqualTo(500);

        Reply revoke = post("/admin/api/users/" + p.userId() + "/revoke", operator, "{\"amount\":300,\"reason\":\"오지급\"}");
        assertThat(revoke.body().get("afterValue").asLong()).isEqualTo(700);
        assertThat(balance(p.agencyId())).isEqualTo(700);
        assertThat(post("/admin/api/users/" + p.userId() + "/revoke", operator, "{\"amount\":9999,\"reason\":\"x\"}").code())
                .isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(post("/admin/api/users/" + p.userId() + "/grant", operator, "{\"amount\":10,\"reason\":\" \"}").status())
                .isEqualTo(400);

        JsonNode detail = get("/admin/api/users/" + p.userId(), viewer).body();
        assertThat(detail.get("audits").size()).isEqualTo(2);
        assertThat(detail.get("ledger").get(0).get("reason").asString()).isEqualTo("ADMIN_REVOKE");
        assertThat(detail.get("unclaimedMail").asLong()).isEqualTo(1);
    }

    @Test
    void operatorsDefineItemsAndGrantByMailOrRevokeAtOnce() {
        Player p = newPlayer(0);
        String viewer = createOperator("VIEWER");
        String operator = createOperator("OPERATOR");
        assertThat(post("/admin/api/items", viewer, "{\"code\":\"TICKET_10\",\"name\":\"10분 단축권\"}").status()).isEqualTo(403);
        Reply item = post("/admin/api/items", operator, "{\"code\":\"TICKET_10\",\"name\":\"10분 단축권\"}");
        assertThat(item.status()).isEqualTo(201);
        long itemId = item.body().get("id").asLong();
        assertThat(post("/admin/api/items", operator, "{\"code\":\"TICKET_10\",\"name\":\"x\"}").code()).isEqualTo("ITEM_CODE_TAKEN");
        assertThat(get("/admin/api/items", viewer).body().size()).isGreaterThanOrEqualTo(1);

        Reply grant = post("/admin/api/users/" + p.userId() + "/grant-item", operator,
                "{\"itemId\":" + itemId + ",\"quantity\":3,\"reason\":\"점검 보상\"}");
        assertThat(grant.status()).isEqualTo(200);
        assertThat(grant.body().get("itemName").asString()).isEqualTo("10분 단축권");
        assertThat(jdbc.sql("SELECT item_qty FROM mail WHERE agency_id = ? AND item_id = ?").params(p.agencyId(), itemId)
                .query(Integer.class).single()).isEqualTo(3);

        assertThat(post("/admin/api/users/" + p.userId() + "/revoke-item", operator,
                "{\"itemId\":" + itemId + ",\"quantity\":1,\"reason\":\"x\"}").code()).isEqualTo("INSUFFICIENT_ITEM");
        jdbc.sql("INSERT INTO item_inventory (agency_id, item_id, quantity) VALUES (?, ?, 5)").params(p.agencyId(), itemId).update();
        Reply revoke = post("/admin/api/users/" + p.userId() + "/revoke-item", operator,
                "{\"itemId\":" + itemId + ",\"quantity\":2,\"reason\":\"오지급\"}");
        assertThat(revoke.body().get("afterValue").asLong()).isEqualTo(3);
        JsonNode detail = get("/admin/api/users/" + p.userId(), viewer).body();
        assertThat(detail.get("items").get(0).get("quantity").asInt()).isEqualTo(3);
        assertThat(detail.get("audits").size()).isEqualTo(2);
    }

    @Test
    void sanctionsChangeWhoCanLogIn() {
        Player p = newPlayer(0);
        String operator = createOperator("OPERATOR");
        String login = "{\"guestKey\":\"" + p.guestKey() + "\"}";

        assertThat(post("/admin/api/users/" + p.userId() + "/sanctions", operator,
                "{\"kind\":\"SUSPEND\",\"reason\":\"도배\"}").code()).isEqualTo("DAYS_INVALID");
        assertThat(post("/admin/api/users/" + p.userId() + "/sanctions", operator,
                "{\"kind\":\"SUSPEND\",\"reason\":\"도배\",\"days\":3}").status()).isEqualTo(200);
        assertThat(post("/api/v1/auth/guest/session", null, login).code()).isEqualTo("ACCOUNT_SUSPENDED");
        // the token issued before the suspension stops working at once, with a code the client logs in again on
        assertThat(get("/api/v1/settings", p.token()).code()).isEqualTo("ACCOUNT_RESTRICTED");

        post("/admin/api/users/" + p.userId() + "/sanctions", operator, "{\"kind\":\"LIFT\",\"reason\":\"오판\"}");
        assertThat(post("/api/v1/auth/guest/session", null, login).status()).isEqualTo(200);

        post("/admin/api/users/" + p.userId() + "/sanctions", operator, "{\"kind\":\"BAN\",\"reason\":\"불법 프로그램\"}");
        assertThat(post("/api/v1/auth/guest/session", null, login).code()).isEqualTo("ACCOUNT_BANNED");
        assertThat(get("/admin/api/users/" + p.userId(), operator).body().get("sanctions").size()).isEqualTo(3);
    }

    @Test
    void statsCountTodayAndOnlyAdminsManageOperators() {
        newPlayer(0);
        String viewer = createOperator("VIEWER");
        String admin = createOperator("ADMIN");

        JsonNode stats = get("/admin/api/stats?days=3", viewer).body();
        assertThat(stats.get("days").size()).isEqualTo(3);
        JsonNode today = stats.get("days").get(2);
        assertThat(today.get("date").asString()).isEqualTo(LocalDate.ofInstant(clock.instant(), ZoneId.of("Asia/Seoul")).toString());
        assertThat(today.get("dau").asLong()).isGreaterThanOrEqualTo(1);

        assertThat(get("/admin/api/admins", viewer).status()).isEqualTo(403);
        Reply created = post("/admin/api/admins", admin, "{\"loginId\":\"new.viewer\",\"password\":\"long-password-1\",\"role\":\"VIEWER\"}");
        assertThat(created.status()).isEqualTo(201);
        assertThat(post("/admin/api/admins", admin, "{\"loginId\":\"new.viewer\",\"password\":\"long-password-1\",\"role\":\"VIEWER\"}").code())
                .isEqualTo("LOGIN_ID_TAKEN");
        assertThat(put("/admin/api/admins/" + created.body().get("id").asLong() + "/role", admin, "{\"role\":\"OPERATOR\"}")
                .body().get("role").asString()).isEqualTo("OPERATOR");
    }
}
