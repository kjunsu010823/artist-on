package com.musictycoon.ops;

import java.io.IOException;
import java.util.UUID;

import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.slf4j.MDC;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

/** Outermost filter: measures player requests including security, and gives each one an id for logs and support. */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE + 10)
class TelemetryFilter extends OncePerRequestFilter {
    static final String REQUEST_ID = "requestId";

    private final Telemetry telemetry;

    TelemetryFilter(Telemetry telemetry) {
        this.telemetry = telemetry;
    }

    @Override
    protected boolean shouldNotFilter(HttpServletRequest request) {
        return !request.getRequestURI().startsWith("/api/");
    }

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain)
            throws ServletException, IOException {
        String id = UUID.randomUUID().toString().substring(0, 8);
        RequestTrace trace = RequestTrace.start(id);
        MDC.put(REQUEST_ID, id);
        response.setHeader("X-Request-Id", id);
        int status = 500;
        try {
            chain.doFilter(request, response);
            status = response.getStatus();
        } finally {
            telemetry.record(request.getMethod(), request.getRequestURI(), status, trace);
            RequestTrace.clear();
            MDC.remove(REQUEST_ID);
        }
    }
}
