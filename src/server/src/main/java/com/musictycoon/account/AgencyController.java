package com.musictycoon.account;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** Agency creation right after the first login (FR-001, SCR-020). */
@RestController
@RequestMapping("/api/v1/agency")
class AgencyController {
    record CreateRequest(@NotNull String name) {}

    /** {@code code} is null when the name can be used; otherwise the same code the create call would return. */
    record NameCheck(String name, boolean available, String code, String message) {}

    private final AgencyOnboarding onboarding;
    private final CurrentAgency current;

    AgencyController(AgencyOnboarding onboarding, CurrentAgency current) {
        this.onboarding = onboarding;
        this.current = current;
    }

    @PostMapping
    ResponseEntity<AgencyOnboarding.Created> create(@Valid @RequestBody CreateRequest body) {
        return ResponseEntity.status(HttpStatus.CREATED).cacheControl(CacheControl.noStore())
                .body(onboarding.create(current.userId(), body.name()));
    }

    /** Lets the name screen say "사용할 수 있어요" before the player commits. The create call checks again. */
    @GetMapping("/name-check")
    ResponseEntity<NameCheck> check(@RequestParam String name) {
        current.userId();
        NameCheck result;
        try {
            String normalized = onboarding.validate(name);
            result = onboarding.isTaken(normalized)
                    ? new NameCheck(normalized, false, "NAME_TAKEN", "이미 있는 기획사 이름이에요.")
                    : new NameCheck(normalized, true, null, "사용할 수 있는 이름이에요.");
        } catch (ApiException e) {
            result = new NameCheck(name, false, e.code(), e.getMessage());
        }
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(result);
    }
}
