package com.musictycoon.agency;

import com.musictycoon.agency.FacilityRules.Type;
import com.musictycoon.common.auth.CurrentAgency;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Positive;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/facilities")
class FacilityController {
    record Upgrade(@NotNull @Pattern(regexp = "OFFICE|PRACTICE|STUDIO") String type,
                   @NotNull @Positive Integer expectedLevel, @NotNull @Positive Long expectedCost) {}

    private final CurrentAgency current;
    private final FacilityService facilities;

    FacilityController(CurrentAgency current, FacilityService facilities) {
        this.current = current;
        this.facilities = facilities;
    }

    @GetMapping
    ResponseEntity<FacilityService.Board> board() {
        return noStore(facilities.currentBoard(current.userId()).orElseGet(() -> facilities.board(current.id())));
    }

    @PostMapping("/upgrade")
    ResponseEntity<FacilityService.Board> upgrade(@Valid @RequestBody Upgrade request) {
        return noStore(facilities.upgrade(current.id(), Type.valueOf(request.type()),
                request.expectedLevel(), request.expectedCost()));
    }

    private static ResponseEntity<FacilityService.Board> noStore(FacilityService.Board board) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(board);
    }
}
