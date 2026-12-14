package com.musictycoon.artist;

import com.musictycoon.common.auth.CurrentAgency;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/artists/first-recruit")
class FirstRecruitController {
    record Reroll(@NotNull Integer expectedRollCount) {}
    record Confirm(@NotNull Integer rollNumber) {}

    private final CurrentAgency current;
    private final FirstRecruitService recruitment;

    FirstRecruitController(CurrentAgency current, FirstRecruitService recruitment) {
        this.current = current;
        this.recruitment = recruitment;
    }

    /** Get or create the signed-in agency's offer. Reopening never consumes a roll. */
    @PostMapping("/open")
    ResponseEntity<FirstRecruitService.Offer> open() {
        return noStore(recruitment.open(current.id()));
    }

    @PostMapping("/reroll")
    ResponseEntity<FirstRecruitService.Offer> reroll(@Valid @RequestBody Reroll body) {
        return noStore(recruitment.reroll(current.id(), body.expectedRollCount()));
    }

    @PostMapping("/confirm")
    ResponseEntity<FirstRecruitService.Offer> confirm(@Valid @RequestBody Confirm body) {
        return noStore(recruitment.confirm(current.id(), body.rollNumber()));
    }

    private static ResponseEntity<FirstRecruitService.Offer> noStore(FirstRecruitService.Offer offer) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(offer);
    }
}
