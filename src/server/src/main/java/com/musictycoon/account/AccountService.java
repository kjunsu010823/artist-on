package com.musictycoon.account;

import com.musictycoon.wallet.IdleSettlement;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.security.SecureRandom;
import java.sql.Date;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.Base64;
import java.util.Collections;
import java.util.HashMap;
import java.util.HexFormat;
import java.util.List;
import java.util.Map;
import java.util.Optional;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;

/**
 * Guest and Google accounts (FR-001). The client keeps the guest key on the device and sends it to log in again;
 * the server stores only its SHA-256 hash in user_account.provider_uid. A guest can move to Google (linkGoogle).
 */
@Service
public class AccountService {
    public record Session(long userId, String accessToken, Instant expiresAt, String guestKey,
                          Instant previousLoginAt, boolean hasAgency) {}

    private record Account(long id, String status) {}

    private record Login(Account account, Instant previousVisit, boolean hasAgency, LocalDate lastRecordedDay) {}

    private record Linkable(Account account, String provider) {}

    private static final DateTimeFormatter UNTIL = DateTimeFormatter.ofPattern("yyyy-MM-dd HH:mm");

    private final IdleSettlement idle;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final AccessTokens tokens;
    private final SecureRandom random = new SecureRandom();

    public AccountService(IdleSettlement idle, JdbcClient jdbc, GameClock clock, AccessTokens tokens) {
        this.idle = idle;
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
        startSession(userId, null);
        AccessTokens.Issued issued = tokens.issue(userId);
        return new Session(userId, issued.accessToken(), issued.expiresAt(), guestKey, null, false);
    }

    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Session loginGuest(String guestKey) {
        return loginGuestHash(hash(guestKey));
    }

    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Session loginGuestHash(String hash) {
        Login account = find("GUEST", hash).orElseThrow(() -> new ApiException(HttpStatus.UNAUTHORIZED,
                "GUEST_KEY_INVALID", "게스트 정보를 찾을 수 없습니다. 새로 시작해 주세요."));
        return login(account);
    }

    /**
     * One durable commit for independent, already-active returning guests. A locked user must
     * not stall the other logins. Missing results go through loginGuestHash after this commits.
     */
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Map<String, Session> loginActiveGuests(List<String> hashes) {
        if (hashes.isEmpty() || hashes.size() > GuestLogins.MAX_GROUP
                || hashes.stream().distinct().count() != hashes.size())
            throw new IllegalArgumentException("Expected a small group of distinct guest hashes");
        record Visit(String key, long id, Instant previous, boolean hasAgency, LocalDate lastDay) {}
        var visits = jdbc.sql("""
                        SELECT u.provider_uid, u.id, u.last_login_at,
                               EXISTS(SELECT 1 FROM agency a WHERE a.user_id = u.id) AS has_agency,
                               (SELECT h.login_date FROM login_history h WHERE h.user_id = u.id
                                ORDER BY h.login_date DESC LIMIT 1) AS last_day
                        FROM user_account u
                        WHERE u.provider = 'GUEST' AND u.provider_uid IN (:hashes) AND u.status = 'ACTIVE'
                        FOR UPDATE SKIP LOCKED
                        """)
                .param("hashes", hashes)
                .query((rs, n) -> new Visit(rs.getString("provider_uid"), rs.getLong("id"),
                        instant(rs.getTimestamp("last_login_at")), rs.getBoolean("has_agency"),
                        rs.getObject("last_day", LocalDate.class))).list();
        if (visits.isEmpty()) return Map.of();

        Instant now = clock.now();
        Timestamp at = Timestamp.from(now);
        LocalDate day = LocalDate.ofInstant(now, clock.zone());
        jdbc.sql("UPDATE user_account SET last_login_at = :at WHERE id IN (:ids)")
                .param("at", at).param("ids", visits.stream().map(Visit::id).toList()).update();
        var history = new ArrayList<Object>();
        for (Visit visit : visits) {
            if (!day.equals(visit.lastDay())) {
                history.add(visit.id());
                history.add(Date.valueOf(day));
                history.add(at);
            }
        }
        if (!history.isEmpty()) {
            String rows = String.join(", ", Collections.nCopies(history.size() / 3, "(?, ?, ?)"));
            jdbc.sql("INSERT INTO login_history (user_id, login_date, first_login_at) VALUES " + rows
                    + " ON DUPLICATE KEY UPDATE id = id").params(history).update();
        }

        idle.login(visits.stream().filter(Visit::hasAgency).map(Visit::id).toList());
        Map<String, Session> sessions = new HashMap<>();
        for (Visit visit : visits) {
            AccessTokens.Issued token = tokens.issue(visit.id());
            sessions.put(visit.key(), new Session(visit.id(), token.accessToken(), token.expiresAt(),
                    null, visit.previous(), visit.hasAgency()));
        }
        return sessions;
    }

    /** Google login (FR-001): the first login with a Google account creates it. */
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Session loginGoogle(String googleSubject) {
        Optional<Login> existing = find("GOOGLE", googleSubject);
        if (existing.isPresent()) return login(existing.get());
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO user_account (provider, provider_uid, linked_at) VALUES ('GOOGLE', ?, ?)")
                .params(googleSubject, Timestamp.from(clock.now()))
                .update(keys);
        long userId = keys.getKey().longValue();
        startSession(userId, null);
        AccessTokens.Issued issued = tokens.issue(userId);
        return new Session(userId, issued.accessToken(), issued.expiresAt(), null, null, false);
    }

    /** Moves a guest account to Google so the progress follows the Google account to another device. */
    @Transactional
    public void linkGoogle(long userId, String googleSubject) {
        Linkable row = jdbc.sql("SELECT id, status, provider FROM user_account WHERE id = ? FOR UPDATE")
                .param(userId)
                .query((rs, n) -> new Linkable(new Account(rs.getLong(1), rs.getString(2)), rs.getString(3)))
                .single();
        requireActive(row.account());
        if ("GOOGLE".equals(row.provider()))
            throw new ApiException(HttpStatus.CONFLICT, "ALREADY_LINKED", "이미 Google 계정과 연결되어 있습니다.");
        if (find("GOOGLE", googleSubject).isPresent())
            throw new ApiException(HttpStatus.CONFLICT, "GOOGLE_ALREADY_USED", "이 Google 계정은 다른 진행 데이터와 연결되어 있습니다.");
        jdbc.sql("UPDATE user_account SET provider = 'GOOGLE', provider_uid = ?, linked_at = ? WHERE id = ?")
                .params(googleSubject, Timestamp.from(clock.now()), userId)
                .update();
    }

    private Optional<Login> find(String provider, String providerUid) {
        // Only the account needs a write lock. Both lookups use the existing user-id indexes.
        return jdbc.sql("""
                        SELECT u.id, u.status, u.last_login_at,
                               EXISTS(SELECT 1 FROM agency a WHERE a.user_id = u.id) AS has_agency,
                               (SELECT h.login_date FROM login_history h WHERE h.user_id = u.id
                                ORDER BY h.login_date DESC LIMIT 1) AS last_day
                        FROM user_account u WHERE u.provider = ? AND u.provider_uid = ? FOR UPDATE
                        """)
                .params(provider, providerUid)
                .query((rs, n) -> new Login(new Account(rs.getLong("id"), rs.getString("status")),
                        instant(rs.getTimestamp("last_login_at")), rs.getBoolean("has_agency"),
                        rs.getObject("last_day", LocalDate.class)))
                .optional();
    }

    private Session login(Login login) {
        requireActive(login.account());
        long id = login.account().id();
        startSession(id, login.lastRecordedDay());
        if (login.hasAgency()) idle.login(List.of(id));
        AccessTokens.Issued issued = tokens.issue(id);
        return new Session(id, issued.accessToken(), issued.expiresAt(), null, login.previousVisit(), login.hasAgency());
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
    private void startSession(long userId, LocalDate lastRecordedDay) {
        Instant now = clock.now();
        jdbc.sql("UPDATE user_account SET last_login_at = ? WHERE id = ?")
                .params(Timestamp.from(now), userId)
                .update();
        LocalDate day = LocalDate.ofInstant(now, clock.zone());
        if (day.equals(lastRecordedDay)) return;
        jdbc.sql("""
                        INSERT INTO login_history (user_id, login_date, first_login_at) VALUES (?, ?, ?)
                        ON DUPLICATE KEY UPDATE id = id
                        """)
                .params(userId, Date.valueOf(day), Timestamp.from(now))
                .update();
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
