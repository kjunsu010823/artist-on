package com.musictycoon.account;

import java.time.Clock;
import java.time.Duration;
import java.util.List;
import java.util.Set;

import com.musictycoon.common.MusicTycoonProperties;
import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.security.oauth2.core.DelegatingOAuth2TokenValidator;
import org.springframework.security.oauth2.core.OAuth2TokenValidator;
import org.springframework.security.oauth2.jwt.Jwt;
import org.springframework.security.oauth2.jwt.JwtClaimNames;
import org.springframework.security.oauth2.jwt.JwtClaimValidator;
import org.springframework.security.oauth2.jwt.JwtException;
import org.springframework.security.oauth2.jwt.JwtTimestampValidator;
import org.springframework.security.oauth2.jwt.NimbusJwtDecoder;
import org.springframework.stereotype.Component;

/** Verifies against Google's published keys: signature, expiry, issuer and that the audience is one of our clients. */
@Component
class GoogleJwksIdTokens implements GoogleIdTokens {
    private static final String CERTS = "https://www.googleapis.com/oauth2/v3/certs";
    private static final Set<String> ISSUERS = Set.of("accounts.google.com", "https://accounts.google.com");

    private final List<String> clientIds;
    private final NimbusJwtDecoder decoder;

    GoogleJwksIdTokens(MusicTycoonProperties properties, Clock clock) {
        this.clientIds = properties.auth().googleClientIds();
        this.decoder = NimbusJwtDecoder.withJwkSetUri(CERTS).build();
        JwtTimestampValidator expiry = new JwtTimestampValidator(Duration.ofSeconds(60));
        expiry.setClock(clock);
        OAuth2TokenValidator<Jwt> issuer = new JwtClaimValidator<String>(JwtClaimNames.ISS, ISSUERS::contains);
        OAuth2TokenValidator<Jwt> audience = new JwtClaimValidator<List<String>>(JwtClaimNames.AUD,
                aud -> aud != null && aud.stream().anyMatch(clientIds::contains));
        decoder.setJwtValidator(new DelegatingOAuth2TokenValidator<>(expiry, issuer, audience));
    }

    @Override
    public String verify(String idToken) {
        if (clientIds.isEmpty())
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "GOOGLE_NOT_CONFIGURED", "Google 로그인을 아직 사용할 수 없습니다.");
        try {
            String subject = decoder.decode(idToken).getSubject();
            if (subject == null || subject.isBlank()) throw new JwtException("no subject");
            return subject;
        } catch (JwtException e) {
            throw new ApiException(HttpStatus.UNAUTHORIZED, "GOOGLE_TOKEN_INVALID", "Google 인증을 확인할 수 없습니다. 다시 시도해 주세요.");
        }
    }
}
