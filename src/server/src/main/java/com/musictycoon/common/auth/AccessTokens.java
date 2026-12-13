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
    static final String ROLE_CLAIM = "role";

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
