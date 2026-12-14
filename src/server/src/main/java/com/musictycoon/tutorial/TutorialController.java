package com.musictycoon.tutorial;

import com.musictycoon.common.auth.CurrentAgency;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/tutorial")
class TutorialController {
    record Progress(TutorialService.State state) {}

    private final CurrentAgency current;
    private final TutorialService tutorial;

    TutorialController(CurrentAgency current, TutorialService tutorial) {
        this.current = current;
        this.tutorial = tutorial;
    }

    @PostMapping("/open")
    ResponseEntity<Progress> open() {
        return noStore(tutorial.open(current.id()));
    }

    @PostMapping("/skip")
    ResponseEntity<Progress> skip() {
        return noStore(tutorial.skip(current.id()));
    }

    private static ResponseEntity<Progress> noStore(TutorialService.State state) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Progress(state));
    }
}
