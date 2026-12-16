package com.musictycoon.admin;

import java.time.Instant;

import org.springframework.security.core.Authentication;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationToken;
import org.springframework.stereotype.Component;

/** The operator behind the current /admin/api request (admin_user.id). Security already checked the role. */
@Component
public class CurrentAdmin {
    public long id() {
        return Long.parseLong(authentication().getName());
    }

    public boolean isAdmin() {
        return authentication().getAuthorities().stream().anyMatch(a -> "ROLE_ADMIN".equals(a.getAuthority()));
    }

    public Instant tokenExpiresAt() {
        Instant expires = authentication() instanceof JwtAuthenticationToken token ? token.getToken().getExpiresAt() : null;
        return expires == null ? Instant.now() : expires;
    }

    private static Authentication authentication() {
        return SecurityContextHolder.getContext().getAuthentication();
    }
}
