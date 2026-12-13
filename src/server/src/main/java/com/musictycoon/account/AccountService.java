package com.musictycoon.account;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.sql.Date;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.format.DateTimeFormatter;
import java.util.Base64;
import java.util.HexFormat;
import java.util.Optional;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Guest accounts (FR-001). The client keeps the guest key on the device and sends it to log in again;
 * the server stores only its SHA-256 hash in user_account.provider_uid. Google linking comes next.
 */
@Service
public class AccountService {
    public record Session(long userId, String accessToken, Instant expiresAt, String guestKey,
                          Instant previousLoginAt, boolean hasAgency) {}

    private record Account(long id, String status, Instant lastLoginAt) {}

    private static final DateTimeFormatter UNTIL = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm");

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final AccessTokens tokens;
    private final SecureRandom random = new SecureRandom();

    public AccountService(JdbcClient jdbc, GameClock clock, AccessTokens tokens) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.tokens = tokens;
    }

    @Transactional
    public Session createGuest() {
        byte[] bytes = new byte[32];
        random.nextBytes(bytes);
        String guestKey = Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO user_account (provider, provider_uid) VALUES ('GUEST', ?)")
                .param(hash(guestKey))
                .update(keys);
        long userId = keys.getKey().longValue();
        startSession(userId);
        AccessTokens.Issued issued = tokens.issue(userId);
        return new Session(userId, issued.accessToken(), issued.expiresAt(), guestKey, null, false);
    }

    @Transactional
    public Session loginGuest(String guestKey) {
        Account account = find("GUEST", hash(guestKey)).orElseThrow(() -> new ApiException(HttpStatus.UNAUTHORIZED,
                "GUEST_KEY_INVALID", "게스트 정보를 찾을 수 없습니다. 새로 시작해 주세요."));
        return login(account);
    }

    /** Google login (FR-001): the first login with a Google account creates it. */
    @Transactional
    public Session loginGoogle(String googleSubject) {
        Optional<Account> existing = find("GOOGLE", googleSubject);
        if (existing.isPresent()) return login(existing.get());
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO user_account (provider, provider_uid, linked_at) VALUES ('GOOGLE', ?, ?)")
                .params(googleSubject, Timestamp.from(clock.now()))
                .update(keys);
        long userId = keys.getKey().longValue();
        startSession(userId);
        AccessTokens.Issued issued = tokens.issue(userId);
        return new Session(userId, issued.accessToken(), issued.expiresAt(), null, null, false);
    }

    /** Moves a guest account to Google so the progress follows the Google account to another device. */
    @Transactional
    public void linkGoogle(long userId, String googleSubject) {
        Account account = jdbc.sql("SELECT id, status, provider FROM user_account WHERE id = ? FOR UPDATE")
                .param(userId)
                .query((rs, n) -> new Account(rs.getLong(1), rs.getString(2), null))
                .single();
        requireActive(account);
        String provider = jdbc.sql("SELECT provider FROM user_account WHERE id = ?").param(userId)
                .query(String.class).single();
        if ("GOOGLE".equals(provider))
            throw new ApiException(HttpStatus.CONFLICT, "ALREADY_LINKED", "이미 Google 계정과 연결되어 있습니다.");
        if (find("GOOGLE", googleSubject).isPresent())
            throw new ApiException(HttpStatus.CONFLICT, "GOOGLE_ALREADY_USED", "이 Google 계정은 다른 진행 데이터와 연결되어 있습니다.");
        jdbc.sql("UPDATE user_account SET provider = 'GOOGLE', provider_uid = ?, linked_at = ? WHERE id = ?")
                .params(googleSubject, Timestamp.from(clock.now()), userId)
                .update();
    }

    private Optional<Account> find(String provider, String providerUid) {
        return jdbc.sql("""
                        SELECT id, status, last_login_at FROM user_account
                        WHERE provider = ? AND provider_uid = ? FOR UPDATE
                        """)
                .params(provider, providerUid)
                .query((rs, n) -> new Account(rs.getLong("id"), rs.getString("status"),
                        instant(rs.getTimestamp("last_login_at"))))
                .optional();
    }

    private Session login(Account account) {
        requireActive(account);
        startSession(account.id());
        AccessTokens.Issued issued = tokens.issue(account.id());
        return new Session(account.id(), issued.accessToken(), issued.expiresAt(), null, account.lastLoginAt(),
                hasAgency(account.id()));
    }

    /** Lets an expired suspension pass and refuses bans and running suspensions (D-53). */
    private void requireActive(Account account) {
        switch (account.status()) {
            case "ACTIVE" -> { }
            case "BANNED" -> throw new ApiException(HttpStatus.FORBIDDEN, "ACCOUNT_BANNED", "이용이 정지된 계정입니다.");
            case "SUSPENDED" -> {
                Optional<Instant> endsAt = jdbc.sql("""
                                SELECT ends_at FROM account_sanction
                                WHERE user_id = ? AND kind IN ('SUSPEND', 'BAN', 'LIFT')
                                ORDER BY created_at DESC, id DESC LIMIT 1
                                """)
                        .param(account.id())
                        .query((rs, n) -> Optional.ofNullable(instant(rs.getTimestamp("ends_at"))))
                        .optional()
                        .flatMap(value -> value);
                Instant now = clock.now();
                if (endsAt.isPresent() && !endsAt.get().isAfter(now)) {
                    jdbc.sql("UPDATE user_account SET status = 'ACTIVE' WHERE id = ? AND status = 'SUSPENDED'")
                            .param(account.id())
                            .update();
                    return;
                }
                String until = endsAt.map(t -> " (" + UNTIL.format(t.atZone(clock.zone())) + "까지)").orElse("");
                throw new ApiException(HttpStatus.FORBIDDEN, "ACCOUNT_SUSPENDED", "이용이 정지된 계정입니다" + until + ".");
            }
            default -> throw new IllegalStateException("Unknown account status " + account.status());
        }
    }

    /** Records the visit: last_login_at moves to now, and the first login of the Korean day adds a row. */
    private void startSession(long userId) {
        Instant now = clock.now();
        jdbc.sql("UPDATE user_account SET last_login_at = ? WHERE id = ?")
                .params(Timestamp.from(now), userId)
                .update();
        jdbc.sql("""
                        INSERT INTO login_history (user_id, login_date, first_login_at) VALUES (?, ?, ?)
                        ON DUPLICATE KEY UPDATE id = id
                        """)
                .params(userId, Date.valueOf(clock.today()), Timestamp.from(now))
                .update();
    }

    private boolean hasAgency(long userId) {
        return jdbc.sql("SELECT COUNT(*) FROM agency WHERE user_id = ?").param(userId).query(Long.class).single() > 0;
    }

    private static Instant instant(Timestamp value) {
        return value == null ? null : value.toInstant();
    }

    static String hash(String guestKey) {
        try {
            byte[] digest = MessageDigest.getInstance("SHA-256").digest(guestKey.getBytes(StandardCharsets.UTF_8));
            return HexFormat.of().formatHex(digest);
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }
}
