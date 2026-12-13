package com.musictycoon.artist;

import com.musictycoon.common.auth.CurrentAgency;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/trainings")
class TrainingController {
    record Start(@NotNull @Positive Long artistId, @NotNull @Positive Long sessionId, @NotNull @Positive Long expectedCost) {}

    private final CurrentAgency current;
    private final TrainingService training;

    TrainingController(CurrentAgency current, TrainingService training) {
        this.current = current;
        this.training = training;
    }

    @GetMapping
    ResponseEntity<TrainingService.Board> board() {
        return noStore(training.board(current.id()));
    }

    @PostMapping
    ResponseEntity<TrainingService.Board> start(@Valid @RequestBody Start request) {
        return noStore(training.start(current.id(), request.artistId(), request.sessionId(), request.expectedCost()));
    }

    private static ResponseEntity<TrainingService.Board> noStore(TrainingService.Board board) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(board);
    }
}
