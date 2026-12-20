package com.musictycoon.common.auth;

import java.time.Duration;
import java.time.Instant;

import com.musictycoon.common.MusicTycoonProperties;
import com.musictycoon.common.time.GameClock;
import org.springframework.security.oauth2.jose.jws.MacAlgorithm;
import org.springframework.security.oauth2.jwt.JwsHeader;
import org.springframework.security.oauth2.jwt.JwtClaimsSet;
import org.springframework.security.oauth2.jwt.JwtEncoder;
import org.springframework.security.oauth2.jwt.JwtEncoderParameters;
import org.springframework.stereotype.Component;

/**
 * Issues access tokens after the caller has checked the account. Player and operator tokens share the signing key
 * but carry a different {@code kind}, and each API only accepts its own kind.
 */
@Component
public class AccessTokens {
    static final String KIND_CLAIM = "kind";
    static final String PLAYER = "player";
    static final String ADMIN = "admin";
    /** ARTIST ON app install (no account). Only the /api/v1/ai/artiston chain accepts this kind. */
    static final String INSTALL = "install";
    static final String ROLE_CLAIM = "role";
    static final String SCOPE_CLAIM = "scope";
    /** FR-021: what the AI manager may read for one question. See {@link AiReadScopeFilter} for the allowlist. */
    public static final String AI_READ = "ai-read";
    static final Duration AI_READ_LIFETIME = Duration.ofMinutes(2);
    public static final String AI_ARTISTON = "ai-artiston";
    static final Duration INSTALL_LIFETIME = Duration.ofDays(30);

    public record Issued(String accessToken, Instant expiresAt) {}

    private final JwtEncoder encoder;
    private final GameClock clock;
    private final Duration playerLifetime;
    private final Duration adminLifetime;

    public AccessTokens(JwtEncoder encoder, GameClock clock, MusicTycoonProperties properties) {
        this.encoder = encoder;
        this.clock = clock;
        this.playerLifetime = Duration.ofMinutes(properties.auth().accessTokenMinutes());
        this.adminLifetime = Duration.ofMinutes(properties.admin().accessTokenMinutes());
    }

    public Issued issue(long userId) {
        return encode(JwtClaimsSet.builder().subject(Long.toString(userId)).claim(KIND_CLAIM, PLAYER), playerLifetime);
    }

    /**
     * A short player token the AI service uses to read this player's game state while answering one question. Same
     * signature and kind as the player's own token, so the normal APIs and their ownership checks apply unchanged;
     * the scope claim limits it to the GET allowlist.
     */
    public Issued issueAiRead(long userId) {
        return encode(JwtClaimsSet.builder().subject(Long.toString(userId)).claim(KIND_CLAIM, PLAYER)
                .claim(SCOPE_CLAIM, AI_READ), AI_READ_LIFETIME);
    }

    /**
     * ARTIST ON AI (ai-manager.md 15.2 AI-5): the subject is ai_install.id. A different kind from player tokens, so it can
     * never reach a player API, and a player token can never reach the ARTIST ON AI API.
     */
    public Issued issueInstall(long installId) {
        return encode(JwtClaimsSet.builder().subject(Long.toString(installId)).claim(KIND_CLAIM, INSTALL)
                .claim(SCOPE_CLAIM, AI_ARTISTON), INSTALL_LIFETIME);
    }

    /** ai_install.id of a verified install token, or empty for anything else. */
    public static java.util.OptionalLong installIdOf(java.security.Principal principal) {
        if (principal instanceof org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationToken t
                && INSTALL.equals(t.getToken().getClaimAsString(KIND_CLAIM))
                && AI_ARTISTON.equals(t.getToken().getClaimAsString(SCOPE_CLAIM))) {
            try {
                return java.util.OptionalLong.of(Long.parseLong(t.getName()));
            } catch (NumberFormatException e) {
                return java.util.OptionalLong.empty();
            }
        }
        return java.util.OptionalLong.empty();
    }

    /** @param role VIEWER, OPERATOR or ADMIN */
    public Issued issueAdmin(long adminId, String role) {
        return encode(JwtClaimsSet.builder().subject(Long.toString(adminId)).claim(KIND_CLAIM, ADMIN)
                .claim(ROLE_CLAIM, role), adminLifetime);
    }

    private Issued encode(JwtClaimsSet.Builder claims, Duration lifetime) {
        Instant now = clock.now();
        Instant expires = now.plus(lifetime);
        JwtClaimsSet set = claims.issuedAt(now).expiresAt(expires).build();
        String token = encoder.encode(JwtEncoderParameters.from(JwsHeader.with(MacAlgorithm.HS256).build(), set))
                .getTokenValue();
        return new Issued(token, expires);
    }
}
