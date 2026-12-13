package com.musictycoon.artist;

import com.musictycoon.common.auth.CurrentAgency;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/artists/recruit")
class PaidRecruitController {
    record Refresh(@NotNull @Positive Long boardId, @NotNull @Positive Integer expectedCost) {}
    record Confirm(@NotNull @Positive Long candidateId, @NotNull @Positive Integer expectedCost) {}

    private final CurrentAgency current;
    private final PaidRecruitService recruitment;

    PaidRecruitController(CurrentAgency current, PaidRecruitService recruitment) {
        this.current = current;
        this.recruitment = recruitment;
    }

    /** Reloading may replace an expired board, but never spends currency. */
    @PostMapping("/open")
    ResponseEntity<PaidRecruitService.Board> open() {
        return noStore(recruitment.open(current.id()));
    }

    @PostMapping("/refresh")
    ResponseEntity<PaidRecruitService.Board> refresh(@Valid @RequestBody Refresh body) {
        return noStore(recruitment.refresh(current.id(), body.boardId(), body.expectedCost()));
    }

    @PostMapping("/confirm")
    ResponseEntity<PaidRecruitService.Board> confirm(@Valid @RequestBody Confirm body) {
        return noStore(recruitment.confirm(current.id(), body.candidateId(), body.expectedCost()));
    }

    private static ResponseEntity<PaidRecruitService.Board> noStore(PaidRecruitService.Board board) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(board);
    }
}
