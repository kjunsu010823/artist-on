package com.musictycoon.common.auth;

import java.security.Principal;
import java.util.Optional;
import java.util.OptionalLong;

import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.core.Authentication;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationToken;
import org.springframework.stereotype.Component;

/**
 * The logged-in player. Feature code never takes an agency id from the client: it asks this.
 * <pre>long agencyId = currentAgency.id();   // 401 without a token, 403 without an active agency</pre>
 */
@Component
public class CurrentAgency {
    private final JdbcClient jdbc;

    public CurrentAgency(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    /** user_account.id carried by a verified player token, or empty for anything else. */
    public static OptionalLong userIdOf(Principal principal) {
        if (principal instanceof JwtAuthenticationToken token
                && AccessTokens.PLAYER.equals(token.getToken().getClaimAsString(AccessTokens.KIND_CLAIM))) {
            try {
                return OptionalLong.of(Long.parseLong(token.getName()));
            } catch (NumberFormatException e) {
                return OptionalLong.empty();
            }
        }
        return OptionalLong.empty();
    }

    public long userId() {
        Authentication authentication = SecurityContextHolder.getContext().getAuthentication();
        return userIdOf(authentication).orElseThrow(
                () -> new ApiException(HttpStatus.UNAUTHORIZED, "UNAUTHORIZED", "다시 로그인해 주세요."));
    }

    /** The agency of the current player, if the account is active and has created one. */
    public Optional<Long> find() {
        return find(false);
    }

    private Optional<Long> find(boolean lockAgency) {
        return jdbc.sql("""
                        SELECT a.id FROM agency a JOIN user_account u ON u.id = a.user_id
                        WHERE a.user_id = ? AND u.status = 'ACTIVE'
                        """ + (lockAgency ? " FOR UPDATE OF a" : ""))
                .param(userId())
                .query(Long.class)
                .optional();
    }

    /**
     * 403 ACCOUNT_RESTRICTED when an operator suspended or banned the account after this token was issued (the client
     * logs in again and shows why), 403 NO_AGENCY when the agency is not created yet.
     */
    public long id() {
        return requireId(false);
    }

    /** Resolve and lock only the agency, in the caller's transaction. Read dependent state after this returns. */
    public long idForUpdate() {
        return requireId(true);
    }

    private long requireId(boolean lockAgency) {
        return find(lockAgency).orElseThrow(() -> {
            String status = jdbc.sql("SELECT status FROM user_account WHERE id = ?").param(userId())
                    .query(String.class).optional().orElse("ACTIVE");
            return "ACTIVE".equals(status)
                    ? new ApiException(HttpStatus.FORBIDDEN, "NO_AGENCY", "기획사를 먼저 만들어 주세요.")
                    : new ApiException(HttpStatus.FORBIDDEN, "ACCOUNT_RESTRICTED", "이용이 제한된 계정입니다.");
        });
    }
}
