package com.musictycoon.ai;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.ArrayList;
import java.util.List;
import java.util.Set;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.auth.AiReadScopeFilter;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.beans.factory.annotation.Qualifier;
import org.springframework.web.bind.annotation.RequestMethod;
import org.springframework.web.servlet.mvc.method.annotation.RequestMappingHandlerMapping;

/** T-S03 / T-S04: the AI token reads only the allowlist, for every endpoint that exists now or is added later. */
class AiReadScopeTest extends IntegrationTest {
    private static final Set<String> LOGIN_PATHS = Set.of("/api/v1/auth/guest", "/api/v1/auth/guest/session",
            "/api/v1/auth/google");

    @Autowired
    @Qualifier("requestMappingHandlerMapping")
    RequestMappingHandlerMapping mappings;
    @Autowired
    AccessTokens tokens;

    @Test
    void everyMappedEndpointOutsideTheGetAllowlistRefusesTheAiToken() {
        Player p = newPlayer(600);
        String ai = tokens.issueAiRead(p.userId()).accessToken();
        List<String> wrong = new ArrayList<>();
        int checked = 0;
        for (var entry : mappings.getHandlerMethods().entrySet()) {
            var info = entry.getKey();
            if (info.getPathPatternsCondition() == null) continue;
            Set<RequestMethod> methods = info.getMethodsCondition().getMethods();
            for (String pattern : info.getPathPatternsCondition().getPatternValues()) {
                if (pattern.startsWith("/admin/") || LOGIN_PATHS.contains(pattern)) continue;
                String path = pattern.replaceAll("\\{[^}]+}", "1");
                for (RequestMethod method : methods.isEmpty() ? Set.of(RequestMethod.GET, RequestMethod.POST) : methods) {
                    if (method != RequestMethod.GET && method != RequestMethod.POST && method != RequestMethod.PUT
                            && method != RequestMethod.DELETE && method != RequestMethod.PATCH) continue;
                    Reply reply = call(method, path, ai);
                    if (path.startsWith("/api/v1/ai/artiston/")) {
                        // Own chain that accepts only install tokens (ADR-027); the session call is open like login.
                        checked++;
                        if (!path.endsWith("/session") && reply.status() != 401) wrong.add("open " + method + " " + path + " -> " + reply.status());
                        continue;
                    }
                    boolean allowed = method == RequestMethod.GET && AiReadScopeFilter.ALLOWED_GET.contains(path);
                    checked++;
                    if (allowed && reply.status() == 403) wrong.add("blocked " + method + " " + path);
                    if (!allowed && !"AI_SCOPE_DENIED".equals(reply.code())) wrong.add("open " + method + " " + path + " -> " + reply.status());
                }
            }
        }
        assertThat(checked).isGreaterThan(40);
        assertThat(wrong).isEmpty();
    }

    @Test
    void allowlistedReadsReturnThisPlayersData() {
        Player p = newPlayer(777);
        String ai = tokens.issueAiRead(p.userId()).accessToken();
        Reply hud = get("/api/v1/hub/hud", ai);
        assertThat(hud.status()).isEqualTo(200);
        assertThat(hud.body().get("balance").asLong()).isEqualTo(777);
    }

    @Test
    void expiredOrForgedAiTokensAreUnauthorized() {
        Player p = newPlayer(600);
        String ai = tokens.issueAiRead(p.userId()).accessToken();
        String forged = ai.substring(0, ai.length() - 4) + (ai.endsWith("AAAA") ? "BBBB" : "AAAA");
        assertThat(get("/api/v1/hub/hud", forged).status()).isEqualTo(401);
        clock.advance(Duration.ofMinutes(2).plusSeconds(1));
        assertThat(get("/api/v1/hub/hud", ai).status()).isEqualTo(401);
    }

    @Test
    void thePlayersOwnTokenIsUnaffected() {
        Player p = newPlayer(600);
        assertThat(post("/api/v1/ai/feedback", p.token(), "{\"traceId\":\"t\",\"score\":1}").code())
                .isNotEqualTo("AI_SCOPE_DENIED");
    }

    private Reply call(RequestMethod method, String path, String token) {
        return switch (method) {
            case GET -> get(path, token);
            case PUT -> put(path, token, "{}");
            default -> post(path, token, "{}");
        };
    }
}
