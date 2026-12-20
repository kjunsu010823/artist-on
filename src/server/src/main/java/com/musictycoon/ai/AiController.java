package com.musictycoon.ai;

import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/** SCR-030 AI manager panel (FR-021). Locked as the AI channel from the ops console. */
@RestController
@RequestMapping("/api/v1/ai")
class AiController {
    record ChatRequest(@Size(max = 64) String conversationId, @NotNull @Size(max = 400) String message,
                       @Size(max = 32) String entry) {}

    record FeedbackRequest(@NotBlank @Size(max = 64) String traceId, int score, @Size(max = 400) String reason) {}

    private final AiService ai;

    AiController(AiService ai) {
        this.ai = ai;
    }

    @GetMapping("/suggestions")
    ResponseEntity<AiService.Suggestions> suggestions() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(ai.suggestions());
    }

    @PostMapping("/chat")
    AiService.Answer chat(@Valid @RequestBody ChatRequest request) {
        return ai.chat(request.conversationId(), request.message(), request.entry());
    }

    @PostMapping("/feedback")
    ResponseEntity<Void> feedback(@Valid @RequestBody FeedbackRequest request) {
        ai.feedback(request.traceId(), request.score(), request.reason());
        return ResponseEntity.noContent().build();
    }
}
