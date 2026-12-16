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
    /** The game names itself on every call: "android/1.0". */
    static final String APP_HEADER = "X-App";
    private static final java.util.regex.Pattern APP = java.util.regex.Pattern.compile("([a-z]{2,10})/([0-9A-Za-z.-]{1,16})");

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
        trace.client = client(request.getHeader(APP_HEADER));
        trace.bytesIn = Math.max(0, request.getContentLengthLong());
        ByteCounter counted = new ByteCounter(response);
        int status = 500;
        try {
            chain.doFilter(request, counted);
            status = response.getStatus();
        } finally {
            trace.bytesOut = counted.bytes();
            // What the app reports about itself is not play: counting it would hide how much the game really asks.
            if (!request.getRequestURI().equals(PlayTelemetryController.PATH))
                telemetry.record(request.getMethod(), request.getRequestURI(), status, trace);
            RequestTrace.clear();
            MDC.remove(REQUEST_ID);
        }
    }

    static String client(String header) {
        var app = APP.matcher(header == null ? "" : header);
        return app.matches() ? app.group(1) + " " + app.group(2) : Telemetry.UNKNOWN_CLIENT;
    }
}
