package com.musictycoon.account;

import java.time.Instant;
import java.util.concurrent.CompletionStage;

import com.musictycoon.common.LoginBacklog;
import com.musictycoon.common.auth.CurrentAgency;
import jakarta.servlet.http.HttpServletRequest;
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

    record GoogleLogin(@NotBlank @Size(max = 4096) String idToken) {}

    record Linked(boolean linked) {}

    /** guestKey only comes back once, on creation. previousLoginAt feeds the away summary (FR-019). */
    record SessionResponse(long userId, String accessToken, Instant expiresAt, String guestKey,
                           Instant previousLoginAt, boolean hasAgency) {
        static SessionResponse of(AccountService.Session s) {
            return new SessionResponse(s.userId(), s.accessToken(), s.expiresAt(), s.guestKey(),
                    s.previousLoginAt(), s.hasAgency());
        }
    }

    private final AccountService accounts;
    private final GuestLogins logins;
    private final LoginBacklog backlog;
    private final GoogleIdTokens google;
    private final CurrentAgency current;

    AuthController(AccountService accounts, GoogleIdTokens google, CurrentAgency current, GuestLogins logins,
                   LoginBacklog backlog) {
        this.backlog = backlog;
        this.accounts = accounts;
        this.logins = logins;
        this.google = google;
        this.current = current;
    }

    @PostMapping("/guest")
    ResponseEntity<SessionResponse> createGuest() {
        return ResponseEntity.status(HttpStatus.CREATED).cacheControl(CacheControl.noStore())
                .body(SessionResponse.of(accounts.createGuest()));
    }

    @PostMapping("/guest/session")
    CompletionStage<ResponseEntity<SessionResponse>> loginGuest(@Valid @RequestBody GuestLogin body,
                                                                  HttpServletRequest request) {
        backlog.track(request);
        return logins.login(body.guestKey()).thenApply(session -> ResponseEntity.ok()
                .cacheControl(CacheControl.noStore()).body(SessionResponse.of(session)));
    }

    @PostMapping("/google")
    ResponseEntity<SessionResponse> loginGoogle(@Valid @RequestBody GoogleLogin body) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(SessionResponse.of(accounts.loginGoogle(google.verify(body.idToken()))));
    }

    /** Needs the guest's own access token. */
    @PostMapping("/google/link")
    ResponseEntity<Linked> link(@Valid @RequestBody GoogleLogin body) {
        accounts.linkGoogle(current.userId(), google.verify(body.idToken()));
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Linked(true));
    }
}
