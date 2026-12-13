package com.musictycoon.admin;

import java.sql.Timestamp;
import java.time.Instant;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.crypto.password.PasswordEncoder;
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

    private final JdbcClient jdbc;
    private final PasswordEncoder passwords;
    private final AccessTokens tokens;
    private final GameClock clock;

    AdminAuthController(JdbcClient jdbc, PasswordEncoder passwords, AccessTokens tokens, GameClock clock) {
        this.jdbc = jdbc;
        this.passwords = passwords;
        this.tokens = tokens;
        this.clock = clock;
    }

    @PostMapping("/login")
    ResponseEntity<Session> login(@Valid @RequestBody Login body) {
        Admin admin = jdbc.sql("SELECT id, login_id, password_hash, role FROM admin_user WHERE login_id = ?")
                .param(body.loginId())
                .query((rs, n) -> new Admin(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getString(4)))
                .optional()
                .filter(a -> passwords.matches(body.password(), a.passwordHash()))
                .orElseThrow(() -> new ApiException(HttpStatus.UNAUTHORIZED, "ADMIN_LOGIN_FAILED",
                        "아이디 또는 비밀번호가 맞지 않습니다."));
        jdbc.sql("UPDATE admin_user SET last_login_at = ? WHERE id = ?")
                .params(Timestamp.from(clock.now()), admin.id()).update();
        AccessTokens.Issued issued = tokens.issueAdmin(admin.id(), admin.role());
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(new Session(admin.id(), admin.loginId(), admin.role(), issued.accessToken(), issued.expiresAt()));
    }
}
