package com.musictycoon.hubpreview;

import java.io.IOException;
import java.security.Principal;
import java.security.SecureRandom;
import java.time.Instant;
import java.util.Base64;
import java.util.Map;
import java.util.concurrent.ConcurrentHashMap;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletRequestWrapper;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.filter.OncePerRequestFilter;

/** Exists only in the local preview module. IDs identify fixtures in its isolated database. */
@RestController
public final class PreviewSessions extends OncePerRequestFilter {
    enum Fixture { primary, alternate }
    private final SecureRandom random = new SecureRandom();
    private final Map<String, Ticket> tickets = new ConcurrentHashMap<>();

    record PreviewUser(long id) implements Principal {
        @Override public String getName() { return "preview:" + id; }
    }

    private record Ticket(PreviewUser user, Instant expires) {}
    public record Session(String accessToken) {}

    @GetMapping("/dev/session")
    public ResponseEntity<Session> session(@RequestParam(name = "fixture", defaultValue = "primary") Fixture fixture) {
        Instant now = Instant.now();
        tickets.entrySet().removeIf(entry -> !entry.getValue().expires().isAfter(now));
        byte[] bytes = new byte[32];
        random.nextBytes(bytes);
        String token = Base64.getUrlEncoder().withoutPadding().encodeToString(bytes);
        long fixtureUser = fixture == Fixture.primary ? 101 : 102;
        tickets.put(token, new Ticket(new PreviewUser(fixtureUser), now.plusSeconds(1800)));
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Session(token));
    }

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain)
            throws ServletException, IOException {
        String auth = request.getHeader("Authorization");
        if (auth == null || !auth.startsWith("Bearer ")) {
            chain.doFilter(request, response);
            return;
        }
        Ticket ticket = tickets.get(auth.substring(7));
        if (ticket == null || !ticket.expires().isAfter(Instant.now())) {
            chain.doFilter(request, response);
            return;
        }
        chain.doFilter(new HttpServletRequestWrapper(request) {
            @Override public Principal getUserPrincipal() { return ticket.user(); }
        }, response);
    }
}
