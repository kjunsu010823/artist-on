package com.musictycoon.production;

import java.util.List;

import com.musictycoon.artist.TrainingCompletion;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.gig.GigCompletion;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotEmpty;
import jakarta.validation.constraints.NotNull;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/productions")
class ProductionController {
    record StartRequest(@NotNull Long genreId, @NotEmpty List<@Valid Slot> slots) {}

    record Slot(@NotNull Long sessionId, @NotNull Long artistId) {}

    record Started(long productionId, ProductionReads.Current current) {}

    record Releases(List<ProductionAdvice.Release> items) {}

    private final CurrentAgency currentAgency;
    private final ProductionService productions;
    private final ProductionReads reads;
    private final TrainingCompletion training;
    private final GigCompletion gigs;
    private final ProductionAdvice advice;

    ProductionController(CurrentAgency currentAgency, ProductionService productions, ProductionReads reads,
                         TrainingCompletion training, GigCompletion gigs, ProductionAdvice advice) {
        this.advice = advice;
        this.currentAgency = currentAgency;
        this.productions = productions;
        this.reads = reads;
        this.training = training;
        this.gigs = gigs;
    }

    /** Everything the studio needs in one call: genres with next song and stems, own artists, cost table, current. */
    @GetMapping("/board")
    ResponseEntity<ProductionReads.Board> board() {
        long agencyId = currentAgency.id();
        // A player may enter the studio before the next scheduler tick.
        training.completeDue(agencyId);
        gigs.completeDue(agencyId);
        return noStore(reads.board(agencyId));
    }

    /** FR-021: best lineup for one genre now and when every member is free, with expected score and revenue. */
    @GetMapping("/advice")
    ResponseEntity<ProductionAdvice.Advice> advice(@RequestParam long genreId) {
        long agencyId = currentAgency.id();
        training.completeDue(agencyId);
        gigs.completeDue(agencyId);
        return noStore(advice.advise(agencyId, genreId));
    }

    /** FR-021: latest releases with the streak penalty that applied. limit 1..10. */
    @GetMapping("/releases")
    ResponseEntity<Releases> releases(@RequestParam(defaultValue = "5") int limit) {
        return noStore(new Releases(advice.recent(currentAgency.id(), limit)));
    }

    @GetMapping("/current")
    ResponseEntity<ProductionReads.Current> current() {
        return noStore(reads.current(currentAgency.id()).orElseThrow(
                () -> new ApiException(HttpStatus.NOT_FOUND, "NO_PRODUCTION", "진행 중인 제작이 없습니다.")));
    }

    @PostMapping
    ResponseEntity<Started> start(@Valid @RequestBody StartRequest body) {
        long agencyId = currentAgency.id();
        training.completeDue(agencyId);
        gigs.completeDue(agencyId);
        long id = productions.start(agencyId, body.genreId(),
                body.slots().stream().map(s -> new ProductionService.SlotRequest(s.sessionId(), s.artistId())).toList());
        return ResponseEntity.status(HttpStatus.CREATED).cacheControl(CacheControl.noStore())
                .body(new Started(id, reads.current(agencyId).orElseThrow()));
    }

    @PostMapping("/{id}/cancel")
    ResponseEntity<ProductionService.Cancelled> cancel(@PathVariable long id) {
        return noStore(productions.cancel(currentAgency.id(), id));
    }

    @PostMapping("/{id}/release")
    ResponseEntity<ProductionService.ReleaseResult> release(@PathVariable long id) {
        return noStore(productions.release(currentAgency.id(), id));
    }

    private static <T> ResponseEntity<T> noStore(T body) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(body);
    }
}
