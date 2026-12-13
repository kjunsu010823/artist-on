package com.musictycoon.admin;

import java.sql.Timestamp;
import java.time.Instant;
import java.util.List;

import com.musictycoon.common.error.ApiException;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/** Operator accounts; ADMIN role only (SecurityConfig). */
@RestController
@RequestMapping("/admin/api/admins")
class AdminAccountController {
    record Operator(long id, String loginId, String role, Instant lastLoginAt, Instant createdAt) {}

    record Create(@Pattern(regexp = "[a-z0-9._-]{4,50}") String loginId, @Size(min = 10, max = 200) String password,
                  @Pattern(regexp = "VIEWER|OPERATOR|ADMIN") String role) {}

    record Role(@Pattern(regexp = "VIEWER|OPERATOR|ADMIN") String role) {}

    private final JdbcClient jdbc;
    private final PasswordEncoder passwords;
    private final CurrentAdmin current;

    AdminAccountController(JdbcClient jdbc, PasswordEncoder passwords, CurrentAdmin current) {
        this.jdbc = jdbc;
        this.passwords = passwords;
        this.current = current;
    }

    @GetMapping
    ResponseEntity<List<Operator>> list() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(
                jdbc.sql("SELECT id, login_id, role, last_login_at, created_at FROM admin_user ORDER BY id")
                        .query((rs, n) -> new Operator(rs.getLong(1), rs.getString(2), rs.getString(3),
                                instant(rs.getTimestamp(4)), instant(rs.getTimestamp(5))))
                        .list());
    }

    @PostMapping
    ResponseEntity<Operator> create(@Valid @RequestBody Create body) {
        try {
            jdbc.sql("INSERT INTO admin_user (login_id, password_hash, role) VALUES (?, ?, ?)")
                    .params(body.loginId(), passwords.encode(body.password()), body.role()).update();
        } catch (DuplicateKeyException e) {
            throw new ApiException(HttpStatus.CONFLICT, "LOGIN_ID_TAKEN", "이미 있는 아이디입니다.");
        }
        return ResponseEntity.status(HttpStatus.CREATED).body(find(body.loginId()));
    }

    @PutMapping("/{id}/role")
    ResponseEntity<Operator> role(@PathVariable long id, @Valid @RequestBody Role body) {
        if (id == current.id() && !"ADMIN".equals(body.role()))
            throw new ApiException(HttpStatus.CONFLICT, "SELF_DEMOTION", "자기 자신의 관리자 권한은 내릴 수 없습니다.");
        if (jdbc.sql("UPDATE admin_user SET role = ? WHERE id = ?").params(body.role(), id).update() == 0)
            throw new ApiException(HttpStatus.NOT_FOUND, "ADMIN_NOT_FOUND", "운영자를 찾을 수 없습니다.");
        String loginId = jdbc.sql("SELECT login_id FROM admin_user WHERE id = ?").param(id).query(String.class).single();
        return ResponseEntity.ok(find(loginId));
    }

    private Operator find(String loginId) {
        return jdbc.sql("SELECT id, login_id, role, last_login_at, created_at FROM admin_user WHERE login_id = ?")
                .param(loginId)
                .query((rs, n) -> new Operator(rs.getLong(1), rs.getString(2), rs.getString(3),
                        instant(rs.getTimestamp(4)), instant(rs.getTimestamp(5))))
                .single();
    }

    private static Instant instant(Timestamp value) {
        return value == null ? null : value.toInstant();
    }
}
