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

/** Issues player access tokens. Only the account feature calls this, after it has checked the account. */
@Component
public class AccessTokens {
    static final String KIND_CLAIM = "kind";
    static final String PLAYER = "player";

    public record Issued(String accessToken, Instant expiresAt) {}

    private final JwtEncoder encoder;
    private final GameClock clock;
    private final Duration lifetime;

    public AccessTokens(JwtEncoder encoder, GameClock clock, MusicTycoonProperties properties) {
        this.encoder = encoder;
        this.clock = clock;
        this.lifetime = Duration.ofMinutes(properties.auth().accessTokenMinutes());
    }

    public Issued issue(long userId) {
        Instant now = clock.now();
        Instant expires = now.plus(lifetime);
        JwtClaimsSet claims = JwtClaimsSet.builder()
                .subject(Long.toString(userId))
                .issuedAt(now)
                .expiresAt(expires)
                .claim(KIND_CLAIM, PLAYER)
                .build();
        String token = encoder.encode(JwtEncoderParameters.from(JwsHeader.with(MacAlgorithm.HS256).build(), claims))
                .getTokenValue();
        return new Issued(token, expires);
    }
}
