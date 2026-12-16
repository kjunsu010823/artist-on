package com.musictycoon.admin;

import java.sql.Timestamp;
import java.time.Instant;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.ops.OpsAudit;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/** Operator login for the admin web. Operator accounts are separate from game accounts (admin_user). */
@RestController
@RequestMapping("/admin/api/auth")
class AdminAuthController {
    record Login(@NotBlank @Size(max = 100) String loginId, @NotBlank @Size(max = 200) String password) {}

    record Session(long adminId, String loginId, String role, String accessToken, Instant expiresAt) {}

    private record Admin(long id, String loginId, String passwordHash, String role) {}

    /** Failed attempts per login id; 5 in a row lock that id for 5 minutes (in memory, per server). */
    private record Failures(int count, Instant lockedUntil) {}

    private static final int MAX_FAILURES = 5;
    private static final java.time.Duration LOCK = java.time.Duration.ofMinutes(5);
    private final java.util.concurrent.ConcurrentHashMap<String, Failures> failures = new java.util.concurrent.ConcurrentHashMap<>();

    private final JdbcClient jdbc;
    private final PasswordEncoder passwords;
    private final AccessTokens tokens;
    private final GameClock clock;
    private final CurrentAdmin current;
    private final OpsAudit audit;

    AdminAuthController(JdbcClient jdbc, PasswordEncoder passwords, AccessTokens tokens, GameClock clock,
                        CurrentAdmin current, OpsAudit audit) {
        this.jdbc = jdbc;
        this.passwords = passwords;
        this.tokens = tokens;
        this.clock = clock;
        this.current = current;
        this.audit = audit;
    }

    @PostMapping("/login")
    ResponseEntity<Session> login(@Valid @RequestBody Login body) {
        String key = body.loginId().strip().toLowerCase(java.util.Locale.ROOT);
        Instant now = clock.now();
        Failures previous = failures.get(key);
        if (previous != null && previous.lockedUntil() != null && previous.lockedUntil().isAfter(now))
            throw new ApiException(HttpStatus.TOO_MANY_REQUESTS, "ADMIN_LOGIN_LOCKED",
                    "로그인을 여러 번 실패해 잠시 막혔습니다. 5분 뒤에 다시 시도해 주세요.");
        java.util.Optional<Admin> found = jdbc.sql("SELECT id, login_id, password_hash, role FROM admin_user WHERE login_id = ? AND enabled = TRUE")
                .param(body.loginId())
                .query((rs, n) -> new Admin(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getString(4)))
                .optional()
                .filter(a -> passwords.matches(body.password(), a.passwordHash()));
        if (found.isEmpty()) {
            // Random login ids must not grow the map without end: drop finished entries once it gets large.
            if (failures.size() > 10_000)
                failures.values().removeIf(f -> f.lockedUntil() == null || !f.lockedUntil().isAfter(now));
            failures.compute(key, (k, f) -> {
                int count = (f == null || (f.lockedUntil() != null && !f.lockedUntil().isAfter(now))) ? 1 : f.count() + 1;
                return new Failures(count, count >= MAX_FAILURES ? now.plus(LOCK) : null);
            });
            throw new ApiException(HttpStatus.UNAUTHORIZED, "ADMIN_LOGIN_FAILED", "아이디 또는 비밀번호가 맞지 않습니다.");
        }
        failures.remove(key);
        Admin admin = found.get();
        jdbc.sql("UPDATE admin_user SET last_login_at = ? WHERE id = ?")
                .params(Timestamp.from(clock.now()), admin.id()).update();
        AccessTokens.Issued issued = tokens.issueAdmin(admin.id(), admin.role());
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(new Session(admin.id(), admin.loginId(), admin.role(), issued.accessToken(), issued.expiresAt()));
    }

    record Password(@NotBlank @Size(max = 200) String current, @NotBlank @Size(min = 10, max = 200) String next) {}

    @PostMapping("/password")
    @Transactional
    public ResponseEntity<Void> password(@Valid @RequestBody Password body) {
        long id = current.id();
        String hash = jdbc.sql("SELECT password_hash FROM admin_user WHERE id = ?").param(id).query(String.class).single();
        if (!passwords.matches(body.current(), hash))
            throw new ApiException(HttpStatus.CONFLICT, "PASSWORD_WRONG", "지금 비밀번호가 맞지 않습니다.");
        jdbc.sql("UPDATE admin_user SET password_hash = ? WHERE id = ?").params(passwords.encode(body.next()), id).update();
        audit.write(id, "PASSWORD_CHANGE", "admin", id, "비밀번호 변경", java.util.Map.of());
        return ResponseEntity.noContent().build();
    }
}
