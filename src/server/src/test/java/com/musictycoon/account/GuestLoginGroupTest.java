package com.musictycoon.account;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.time.Instant;
import java.time.ZoneId;
import java.util.List;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.transaction.PlatformTransactionManager;
import org.springframework.transaction.support.TransactionTemplate;

class GuestLoginGroupTest extends IntegrationTest {
    @Autowired
    private AccountService accounts;

    @Autowired
    private PlatformTransactionManager transactions;

    @Test
    void aLockedAccountDoesNotBlockAnotherVisitOrLoseItsOwnPreviousVisit() {
        Player locked = newPlayer(301);
        Player free = newPlayer(302);
        String a = AccountService.hash(locked.guestKey());
        String b = AccountService.hash(free.guestKey());
        Instant first = clock.instant();
        clock.advance(Duration.ofMinutes(3));
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            new TransactionTemplate(transactions).executeWithoutResult(tx -> {
                jdbc.sql("SELECT id FROM user_account WHERE id = ? FOR UPDATE")
                        .param(locked.userId()).query(Long.class).single();
                var group = pool.submit(() -> accounts.loginActiveGuests(List.of(a, b)));
                try {
                    assertThat(group.get(5, TimeUnit.SECONDS)).containsOnlyKeys(b);
                } catch (Exception e) {
                    throw new AssertionError(e);
                }
            });
        }
        assertSession(accounts.loginGuest(locked.guestKey()), locked, first, 301);
    }

    @Test
    void eachHashGetsItsOwnPreviousVisitAndTokenAcrossKoreanMidnight() {
        ZoneId korea = ZoneId.of("Asia/Seoul");
        Instant midnight = clock.instant().atZone(korea).toLocalDate().plusDays(2).atStartOfDay(korea).toInstant();
        clock.advance(Duration.between(clock.instant(), midnight.minusSeconds(10)));
        Player first = newPlayer(123);
        clock.advance(Duration.ofSeconds(5));
        Player second = newPlayer(987);
        String a = AccountService.hash(first.guestKey());
        String b = AccountService.hash(second.guestKey());

        clock.advance(Duration.ofSeconds(5));
        var sessions = accounts.loginActiveGuests(List.of(b, a));
        assertThat(sessions).containsOnlyKeys(a, b);
        assertSession(sessions.get(a), first, midnight.minusSeconds(10), 123);
        assertSession(sessions.get(b), second, midnight.minusSeconds(5), 987);

        clock.advance(Duration.ofMinutes(1));
        var renewed = accounts.loginActiveGuests(List.of(a, b));
        assertThat(renewed.get(a).previousLoginAt()).isEqualTo(midnight);
        assertThat(renewed.get(b).previousLoginAt()).isEqualTo(midnight);
        assertThat(firstVisits(first)).containsExactly(midnight.minusSeconds(10), midnight);
        assertThat(firstVisits(second)).containsExactly(midnight.minusSeconds(5), midnight);
    }

    @Test
    void bannedAndMissingKeysDoNotReceiveSessionsOrChangeVisitRecords() {
        Player active = newPlayer(555);
        Player banned = newPlayer(111);
        Instant before = clock.instant();
        jdbc.sql("UPDATE user_account SET status = 'BANNED' WHERE id = ?").param(banned.userId()).update();
        String valid = AccountService.hash(active.guestKey());
        String blocked = AccountService.hash(banned.guestKey());
        String missing = AccountService.hash("unknown-guest");

        clock.advance(Duration.ofDays(1));
        var sessions = accounts.loginActiveGuests(List.of(blocked, missing, valid));
        assertThat(sessions).containsOnlyKeys(valid);
        assertSession(sessions.get(valid), active, before, 555);
        assertThat(firstVisits(active)).containsExactly(before, clock.instant());
        assertThat(firstVisits(banned)).containsExactly(before);
        assertThat(jdbc.sql("SELECT last_login_at FROM user_account WHERE id = ? AND status = 'BANNED'")
                .param(banned.userId()).query((rs, n) -> rs.getTimestamp(1).toInstant()).single()).isEqualTo(before);
        assertThat(jdbc.sql("SELECT id FROM user_account WHERE provider = 'GUEST' AND provider_uid = ?")
                .param(missing).query(Long.class).optional()).isEmpty();
    }

    private void assertSession(AccountService.Session session, Player expected, Instant previous, long balance) {
        assertThat(session.userId()).isEqualTo(expected.userId());
        assertThat(session.previousLoginAt()).isEqualTo(previous);
        assertThat(session.guestKey()).isNull();
        assertThat(session.hasAgency()).isTrue();
        Reply hud = get("/api/v1/hub/hud", session.accessToken());
        assertThat(hud.status()).isEqualTo(200);
        assertThat(hud.body().get("balance").asLong()).isEqualTo(balance);
    }

    private List<Instant> firstVisits(Player player) {
        return jdbc.sql("SELECT first_login_at FROM login_history WHERE user_id = ? ORDER BY login_date")
                .param(player.userId()).query((rs, n) -> rs.getTimestamp(1).toInstant()).list();
    }
}
