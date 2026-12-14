package com.musictycoon.gig;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.production.ProductionService;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import jakarta.validation.constraints.PositiveOrZero;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/gigs")
class GigController {
    record Start(@NotNull @Positive Long artistId, @NotNull @Positive Long gigId,
                 @NotNull @PositiveOrZero Long expectedPay, @NotNull @Positive Integer expectedMinutes) {}

    private final CurrentAgency current;
    private final ProductionService productions;
    private final GigService gigs;

    GigController(CurrentAgency current, ProductionService productions, GigService gigs) {
        this.current = current;
        this.productions = productions;
        this.gigs = gigs;
    }

    @GetMapping
    ResponseEntity<GigService.Board> board() {
        long agencyId = current.id();
        productions.completeDueForAgency(agencyId);
        return noStore(gigs.board(agencyId));
    }

    @PostMapping
    ResponseEntity<GigService.Board> start(@Valid @RequestBody Start request) {
        long agencyId = current.id();
        productions.completeDueForAgency(agencyId);
        return noStore(gigs.start(agencyId, request.artistId(), request.gigId(),
                request.expectedPay(), request.expectedMinutes()));
    }

    private static ResponseEntity<GigService.Board> noStore(GigService.Board board) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(board);
    }
}
