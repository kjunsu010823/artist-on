package com.musictycoon.common.auth;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.util.Set;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.security.core.Authentication;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.security.oauth2.server.resource.authentication.JwtAuthenticationToken;
import org.springframework.web.filter.OncePerRequestFilter;

/**
 * FR-021: a token with scope {@code ai-read} may only GET the paths the AI manager's tools use. Everything else,
 * including every write and the AI API itself, gets 403 AI_SCOPE_DENIED. Even a fully hijacked prompt cannot make
 * the AI spend money, bid or start anything: the server refuses, not the prompt.
 */
public class AiReadScopeFilter extends OncePerRequestFilter {
    /** Keep in sync with src/ai/aimanager/tools/registry.py. AiReadScopeTest checks every mapped endpoint. */
    public static final Set<String> ALLOWED_GET = Set.of(
            "/api/v1/hub/hud",
            "/api/v1/productions/board",
            "/api/v1/productions/advice",
            "/api/v1/productions/releases",
            "/api/v1/trainings",
            "/api/v1/facilities",
            "/api/v1/gigs",
            "/api/v1/songs",
            "/api/v1/auctions");

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain)
            throws ServletException, IOException {
        Authentication auth = SecurityContextHolder.getContext().getAuthentication();
        if (auth instanceof JwtAuthenticationToken token
                && AccessTokens.AI_READ.equals(token.getToken().getClaimAsString(AccessTokens.SCOPE_CLAIM))
                && !("GET".equals(request.getMethod()) && ALLOWED_GET.contains(request.getRequestURI()))) {
            response.setStatus(HttpServletResponse.SC_FORBIDDEN);
            response.setContentType("application/json");
            response.setCharacterEncoding(StandardCharsets.UTF_8.name());
            response.getWriter().write("{\"code\":\"AI_SCOPE_DENIED\",\"message\":\"AI 읽기 전용 토큰으로는 쓸 수 없는 기능입니다.\"}");
            return;
        }
        chain.doFilter(request, response);
    }
}
