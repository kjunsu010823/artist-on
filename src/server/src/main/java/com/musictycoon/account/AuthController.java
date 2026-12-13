package com.musictycoon.account;

import java.time.Instant;

import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/auth")
class AuthController {
    record GuestLogin(@NotBlank @Size(max = 100) String guestKey) {}

    /** guestKey only comes back once, on creation. previousLoginAt feeds the away summary (FR-019). */
    record SessionResponse(long userId, String accessToken, Instant expiresAt, String guestKey,
                           Instant previousLoginAt, boolean hasAgency) {
        static SessionResponse of(AccountService.Session s) {
            return new SessionResponse(s.userId(), s.accessToken(), s.expiresAt(), s.guestKey(),
                    s.previousLoginAt(), s.hasAgency());
        }
    }

    private final AccountService accounts;

    AuthController(AccountService accounts) {
        this.accounts = accounts;
    }

    @PostMapping("/guest")
    ResponseEntity<SessionResponse> createGuest() {
        return ResponseEntity.status(HttpStatus.CREATED).cacheControl(CacheControl.noStore())
                .body(SessionResponse.of(accounts.createGuest()));
    }

    @PostMapping("/guest/session")
    ResponseEntity<SessionResponse> loginGuest(@Valid @RequestBody GuestLogin body) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(SessionResponse.of(accounts.loginGuest(body.guestKey())));
    }
}
