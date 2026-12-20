package com.musictycoon.common.auth;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.SecureRandom;
import java.time.Clock;
import java.time.Duration;
import java.util.List;
import javax.crypto.SecretKey;
import javax.crypto.spec.SecretKeySpec;

import com.musictycoon.common.MusicTycoonProperties;
import com.nimbusds.jose.jwk.source.ImmutableSecret;
import jakarta.servlet.DispatcherType;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;
import org.springframework.core.annotation.Order;
import org.springframework.http.HttpMethod;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.authorization.AuthorizationDecision;
import org.springframework.security.config.annotation.web.builders.HttpSecurity;
import org.springframework.security.config.http.SessionCreationPolicy;
import org.springframework.security.core.GrantedAuthority;
import org.springframework.security.core.authority.SimpleGrantedAuthority;
import org.springframework.security.crypto.bcrypt.BCryptPasswordEncoder;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.security.oauth2.core.DelegatingOAuth2TokenValidator;
import org.springframework.security.oauth2.jose.jws.MacAlgorithm;
import org.springframework.security.oauth2.jwt.JwtClaimValidator;
import org.springframework.security.oauth2.jwt.JwtDecoder;
import org.springframework.security.oauth2.jwt.JwtEncoder;
import org.springframework.security.oauth2.jwt.JwtTimestampValidator;
import org.springframework.security.oauth2.jwt.NimbusJwtDecoder;
import org.springframework.security.oauth2.jwt.NimbusJwtEncoder;
import org.springframework.security.oauth2.server.resource.InvalidBearerTokenException;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationToken;
import org.springframework.security.web.SecurityFilterChain;

/**
 * Two stateless APIs with {@code Authorization: Bearer <token>} signed by this server (HS256):
 * <ul>
 *   <li>/admin/api/** — operator tokens; roles VIEWER &lt; OPERATOR &lt; ADMIN (D-53)</li>
 *   <li>everything else — player tokens; the subject is user_account.id</li>
 * </ul>
 */
@Configuration(proxyBeanMethods = false)
class SecurityConfig {
    private static final Logger log = LoggerFactory.getLogger(SecurityConfig.class);

    @Bean
    @Order(1)
    SecurityFilterChain adminApi(HttpSecurity http, SecretKey accessTokenKey, Clock clock, JdbcClient jdbc) throws Exception {
        http.securityMatcher("/admin/api/**")
                .csrf(csrf -> csrf.disable())
                .sessionManagement(session -> session.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(requests -> requests
                        // The end of a live stream comes back as an async dispatch of a request that was already allowed.
                        .dispatcherTypeMatchers(DispatcherType.ASYNC, DispatcherType.ERROR).permitAll()
                        .requestMatchers(HttpMethod.POST, "/admin/api/auth/login").permitAll()
                        .requestMatchers(HttpMethod.POST, "/admin/api/auth/password").hasRole("VIEWER")
                        .requestMatchers("/admin/api/admins/**").hasRole("ADMIN")
                        .requestMatchers(HttpMethod.GET, "/admin/api/**").hasRole("VIEWER")
                        .anyRequest().hasRole("OPERATOR"))
                .oauth2ResourceServer(resource -> resource.jwt(jwt -> jwt
                        .decoder(decoder(accessTokenKey, clock, AccessTokens.ADMIN))
                        .jwtAuthenticationConverter(token -> new JwtAuthenticationToken(token,
                                roles(currentRole(jdbc, token.getSubject())), token.getSubject()))));
        return http.build();
    }

    /**
     * ARTIST ON AI (ADR-027): the session call is open (the app has no account), chat needs an install token. Comes
     * before the player chain so these paths never accept a player or ai-read token.
     */
    @Bean
    @Order(2)
    SecurityFilterChain artistOnAiApi(HttpSecurity http, SecretKey accessTokenKey, Clock clock) throws Exception {
        http.securityMatcher("/api/v1/ai/artiston/**")
                .csrf(csrf -> csrf.disable())
                .sessionManagement(session -> session.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(requests -> requests
                        .dispatcherTypeMatchers(DispatcherType.ASYNC, DispatcherType.ERROR).permitAll()
                        .requestMatchers(HttpMethod.POST, ARTISTON_SESSION).permitAll()
                        .anyRequest().authenticated())
                .oauth2ResourceServer(resource -> resource
                        .bearerTokenResolver(request -> ARTISTON_SESSION.equals(request.getRequestURI()) ? null
                                : DEFAULT_RESOLVER.resolve(request))
                        .jwt(jwt -> jwt.decoder(decoder(accessTokenKey, clock, AccessTokens.INSTALL))));
        return http.build();
    }

    static final String ARTISTON_SESSION = "/api/v1/ai/artiston/session";

    @Bean
    @Order(3)
    SecurityFilterChain playerApi(HttpSecurity http, SecretKey accessTokenKey, Clock clock) throws Exception {
        http.csrf(csrf -> csrf.disable())
                .sessionManagement(session -> session.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(requests -> requests
                        .requestMatchers(HttpMethod.POST, "/api/v1/auth/guest", "/api/v1/auth/guest/session",
                                "/api/v1/auth/google").permitAll()
                        .requestMatchers("/actuator/health", "/actuator/health/**", "/actuator/info", "/error").permitAll()
                        .requestMatchers("/swagger-ui.html", "/swagger-ui/**", "/v3/api-docs/**").permitAll()
                        .anyRequest().authenticated())
                .oauth2ResourceServer(resource -> resource
                        .bearerTokenResolver(request -> LOGIN_PATHS.contains(request.getRequestURI()) ? null
                                : DEFAULT_RESOLVER.resolve(request))
                        .jwt(jwt -> jwt.decoder(decoder(accessTokenKey, clock, AccessTokens.PLAYER))))
                .addFilterAfter(new AiReadScopeFilter(), org.springframework.security.oauth2.server.resource.web
                        .authentication.BearerTokenAuthenticationFilter.class);
        return http.build();
    }

    /** The role as it is now, not as it was at login: lowering or disabling an operator works at once. */
    private static String currentRole(JdbcClient jdbc, String adminId) {
        return jdbc.sql("SELECT role FROM admin_user WHERE id = ? AND enabled = TRUE").param(Long.parseLong(adminId))
                .query(String.class).optional()
                .orElseThrow(() -> new InvalidBearerTokenException("Operator is disabled or gone"));
    }

    /**
     * /actuator/prometheus for the metrics collector only, with its own fixed token (MUSIC_TYCOON_METRICS_TOKEN).
     * Without a token nobody can read it.
     */
    @Bean
    @Order(0)
    SecurityFilterChain metricsScrape(HttpSecurity http, @Value("${musictycoon.ops.metrics-token:}") String token) throws Exception {
        byte[] expected = ("Bearer " + token).getBytes(StandardCharsets.UTF_8);
        http.securityMatcher("/actuator/prometheus")
                .csrf(csrf -> csrf.disable())
                .sessionManagement(session -> session.sessionCreationPolicy(SessionCreationPolicy.STATELESS))
                .authorizeHttpRequests(requests -> requests.anyRequest().access((authentication, context) -> {
                    String given = context.getRequest().getHeader("Authorization");
                    return new AuthorizationDecision(!token.isBlank() && given != null
                            && MessageDigest.isEqual(expected, given.getBytes(StandardCharsets.UTF_8)));
                }));
        return http.build();
    }

    /** Login calls ignore any old bearer in the header, so an expired token never blocks getting a new one. */
    private static final java.util.Set<String> LOGIN_PATHS =
            java.util.Set.of("/api/v1/auth/guest", "/api/v1/auth/guest/session", "/api/v1/auth/google");
    private static final org.springframework.security.oauth2.server.resource.web.DefaultBearerTokenResolver DEFAULT_RESOLVER =
            new org.springframework.security.oauth2.server.resource.web.DefaultBearerTokenResolver();

    /** A higher role includes the lower ones. */
    static List<GrantedAuthority> roles(String role) {
        List<String> chain = switch (role == null ? "" : role) {
            case "ADMIN" -> List.of("ADMIN", "OPERATOR", "VIEWER");
            case "OPERATOR" -> List.of("OPERATOR", "VIEWER");
            case "VIEWER" -> List.of("VIEWER");
            default -> List.of();
        };
        return chain.stream().<GrantedAuthority>map(r -> new SimpleGrantedAuthority("ROLE_" + r)).toList();
    }

    /** Expiry is judged with the same server clock that issued the token; the kind must match the API. */
    private static JwtDecoder decoder(SecretKey key, Clock clock, String kind) {
        NimbusJwtDecoder decoder = NimbusJwtDecoder.withSecretKey(key).macAlgorithm(MacAlgorithm.HS256).build();
        JwtTimestampValidator expiry = new JwtTimestampValidator(Duration.ZERO);
        expiry.setClock(clock);
        decoder.setJwtValidator(new DelegatingOAuth2TokenValidator<>(
                expiry, new JwtClaimValidator<String>(AccessTokens.KIND_CLAIM, kind::equals)));
        return decoder;
    }

    @Bean
    SecretKey accessTokenKey(MusicTycoonProperties properties) {
        String secret = properties.auth().jwtSecret();
        byte[] bytes;
        if (secret == null || secret.isBlank()) {
            log.warn("MUSIC_TYCOON_JWT_SECRET is empty: using a random key. Tokens stop working after a restart.");
            bytes = new byte[32];
            new SecureRandom().nextBytes(bytes);
        } else {
            bytes = secret.getBytes(StandardCharsets.UTF_8);
            if (bytes.length < 32) throw new IllegalStateException("MUSIC_TYCOON_JWT_SECRET needs at least 32 bytes");
        }
        return new SecretKeySpec(bytes, "HmacSHA256");
    }

    @Bean
    JwtEncoder jwtEncoder(SecretKey accessTokenKey) {
        return new NimbusJwtEncoder(new ImmutableSecret<>(accessTokenKey));
    }

    @Bean
    PasswordEncoder passwordEncoder() {
        return new BCryptPasswordEncoder();
    }
}
