package com.musictycoon.ai;

import java.security.Principal;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.error.ApiException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Size;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;
import tools.jackson.databind.JsonNode;

/** ARTIST ON AI manager (ai-manager.md 15). Separate security chain: see SecurityConfig#artistOnAiApi. */
@RestController
@RequestMapping("/api/v1/ai/artiston")
class ArtistOnAiController {
    record SessionRequest(@NotNull @Size(max = 64) String installId) {}

    record ChatRequest(@Size(max = 64) String conversationId, @NotNull @Size(max = 400) String message,
                       @Size(max = 32) String entry, JsonNode snapshot) {}

    record FeedbackRequest(@NotBlank @Size(max = 64) String traceId, int score, @Size(max = 400) String reason) {}

    private final ArtistOnAiService ai;

    ArtistOnAiController(ArtistOnAiService ai) {
        this.ai = ai;
    }

    /** The client address comes from the proxy when server.forward-headers-strategy is set (deploy: Caddy). */
    @PostMapping("/session")
    ArtistOnAiService.Session session(@Valid @RequestBody SessionRequest request, HttpServletRequest http) {
        return ai.session(request.installId(), http.getRemoteAddr());
    }

    @PostMapping("/chat")
    AiService.Answer chat(@Valid @RequestBody ChatRequest request, Principal principal) {
        return ai.chat(install(principal), request.conversationId(), request.message(), request.entry(), request.snapshot());
    }

    @PostMapping("/feedback")
    ResponseEntity<Void> feedback(@Valid @RequestBody FeedbackRequest request, Principal principal) {
        ai.feedback(install(principal), request.traceId(), request.score(), request.reason());
        return ResponseEntity.noContent().build();
    }

    private static long install(Principal principal) {
        return AccessTokens.installIdOf(principal).orElseThrow(
                () -> new ApiException(HttpStatus.UNAUTHORIZED, "AI_SESSION_EXPIRED", "AI 매니저를 다시 연결해 주세요."));
    }
}
