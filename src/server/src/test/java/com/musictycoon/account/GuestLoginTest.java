package com.musictycoon.account;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.ZoneId;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import tools.jackson.databind.JsonNode;

class GuestLoginTest extends IntegrationTest {

    @Test
    void newGuestGetsAKeyAndATokenThatTheHubAccepts() {
        Reply created = post("/api/v1/auth/guest", null, null);
        assertThat(created.status()).isEqualTo(201);
        JsonNode body = created.body();
        long userId = body.get("userId").asLong();
        String token = body.get("accessToken").asString();
        assertThat(body.get("guestKey").asString()).hasSizeGreaterThan(40);
        assertThat(body.get("hasAgency").asBoolean()).isFalse();
        assertThat(body.has("previousLoginAt")).isFalse();

        // the raw key is never stored
        String stored = jdbc.sql("SELECT provider_uid FROM user_account WHERE id = ?").param(userId)
                .query(String.class).single();
        assertThat(stored).isNotEqualTo(body.get("guestKey").asString()).hasSize(64);

        // Seyoung's Hub API: no agency yet -> 403, with an agency -> its numbers
        assertThat(get("/api/v1/hub/hud", token).status()).isEqualTo(403);
        createAgency(userId, 4200);
        Reply hud = get("/api/v1/hub/hud", token);
        assertThat(hud.status()).isEqualTo(200);
        assertThat(hud.body().get("balance").asLong()).isEqualTo(4200);
        assertThat(hud.body().get("unclaimedMail").asLong()).isZero();
    }

    @Test
    void returningGuestSeesThePreviousVisitAndOneLoginRowPerDay() {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        long userId = created.get("userId").asLong();
        String key = created.get("guestKey").asString();
        Instant firstVisit = clock.instant();

        clock.advance(Duration.ofDays(1));
        Reply again = post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"" + key + "\"}");
        assertThat(again.status()).isEqualTo(200);
        assertThat(Instant.parse(again.body().get("previousLoginAt").asString())).isEqualTo(firstVisit);
        assertThat(again.body().has("guestKey")).isFalse();

        clock.advance(Duration.ofMinutes(5));
        post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"" + key + "\"}");

        long days = jdbc.sql("SELECT COUNT(*) FROM login_history WHERE user_id = ?").param(userId)
                .query(Long.class).single();
        assertThat(days).isEqualTo(2);
    }

    @Test
    void sameDayRenewalKeepsFirstVisitAndMidnightStartsANewKoreanDay() {
        ZoneId korea = ZoneId.of("Asia/Seoul");
        Instant midnight = clock.instant().atZone(korea).toLocalDate().plusDays(2).atStartOfDay(korea).toInstant();
        clock.advance(Duration.between(clock.instant(), midnight.minusSeconds(10)));
        Player p = newPlayer(100);
        String json = "{\"guestKey\":\"" + p.guestKey() + "\"}";

        clock.advance(Duration.ofSeconds(5));
        Reply renewal = post("/api/v1/auth/guest/session", null, json);
        assertThat(renewal.status()).isEqualTo(200);
        assertThat(renewal.body().get("hasAgency").asBoolean()).isTrue();
        assertThat(Instant.parse(renewal.body().get("previousLoginAt").asString())).isEqualTo(midnight.minusSeconds(10));

        clock.advance(Duration.ofSeconds(5));
        Reply next = post("/api/v1/auth/guest/session", null, json);
        assertThat(next.status()).isEqualTo(200);
        assertThat(Instant.parse(next.body().get("previousLoginAt").asString())).isEqualTo(midnight.minusSeconds(5));
        assertThat(jdbc.sql("SELECT first_login_at FROM login_history WHERE user_id = ? ORDER BY login_date")
                .param(p.userId()).query((rs, n) -> rs.getTimestamp(1).toInstant()).list())
                .containsExactly(midnight.minusSeconds(10), midnight);
    }

    @Test
    void wrongKeyAndBadTokensAreRefused() {
        Reply wrong = post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"not-a-real-key\"}");
        assertThat(wrong.status()).isEqualTo(401);
        assertThat(wrong.body().get("code").asString()).isEqualTo("GUEST_KEY_INVALID");

        assertThat(post("/api/v1/auth/guest/session", null, "{}").status()).isEqualTo(400);
        assertThat(get("/api/v1/hub/hud", null).status()).isEqualTo(401);
        assertThat(get("/api/v1/hub/hud", "garbage").status()).isEqualTo(401);
    }

    @Test
    void tokenExpiresAfterAnHourOfServerTime() {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        String token = created.get("accessToken").asString();
        clock.advance(Duration.ofMinutes(61));
        assertThat(get("/api/v1/hub/hud", token).status()).isEqualTo(401);
        // renewing with the guest key works even if the client still sends the expired token
        Reply renewed = post("/api/v1/auth/guest/session", token,
                "{\"guestKey\":\"" + created.get("guestKey").asString() + "\"}");
        assertThat(renewed.status()).isEqualTo(200);
    }

    @Test
    void bannedAccountCannotLogInAndItsOldTokenLosesTheHub() {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        long userId = created.get("userId").asLong();
        String token = created.get("accessToken").asString();
        createAgency(userId, 0);
        jdbc.sql("UPDATE user_account SET status = 'BANNED' WHERE id = ?").param(userId).update();

        Reply login = post("/api/v1/auth/guest/session", null,
                "{\"guestKey\":\"" + created.get("guestKey").asString() + "\"}");
        assertThat(login.status()).isEqualTo(403);
        assertThat(login.body().get("code").asString()).isEqualTo("ACCOUNT_BANNED");
        assertThat(get("/api/v1/hub/hud", token).status()).isEqualTo(403);
    }

    @Test
    void suspensionEndsByItself() {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        long userId = created.get("userId").asLong();
        String login = "{\"guestKey\":\"" + created.get("guestKey").asString() + "\"}";
        suspend(userId, clock.instant().plus(Duration.ofDays(1)));

        Reply refused = post("/api/v1/auth/guest/session", null, login);
        assertThat(refused.status()).isEqualTo(403);
        assertThat(refused.body().get("code").asString()).isEqualTo("ACCOUNT_SUSPENDED");
        assertThat(refused.body().get("message").asString()).contains("까지");

        clock.advance(Duration.ofDays(2));
        assertThat(post("/api/v1/auth/guest/session", null, login).status()).isEqualTo(200);
        assertThat(jdbc.sql("SELECT status FROM user_account WHERE id = ?").param(userId)
                .query(String.class).single()).isEqualTo("ACTIVE");
    }

    private void suspend(long userId, Instant until) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO admin_user (login_id, password_hash, role) VALUES (?, 'x', 'OPERATOR')")
                .param("op-" + System.nanoTime())
                .update(keys);
        jdbc.sql("""
                        INSERT INTO account_sanction (user_id, admin_id, kind, reason, starts_at, ends_at)
                        VALUES (?, ?, 'SUSPEND', '테스트 정지', ?, ?)
                        """)
                .params(userId, keys.getKey().longValue(), Timestamp.from(clock.instant()), Timestamp.from(until))
                .update();
        jdbc.sql("UPDATE user_account SET status = 'SUSPENDED' WHERE id = ?").param(userId).update();
    }
}
