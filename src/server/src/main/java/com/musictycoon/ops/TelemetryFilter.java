package com.musictycoon.ops;

import java.io.IOException;
import java.util.UUID;

import jakarta.servlet.AsyncEvent;
import jakarta.servlet.AsyncListener;
import jakarta.servlet.FilterChain;
import jakarta.servlet.ServletException;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.core.Ordered;
import org.springframework.core.annotation.Order;
import org.springframework.stereotype.Component;
import org.springframework.web.filter.OncePerRequestFilter;

/** Outermost filter: measures player requests including security, and gives each one an id for logs and support. */
@Component
@Order(Ordered.HIGHEST_PRECEDENCE + 10)
class TelemetryFilter extends OncePerRequestFilter {
    static final String REQUEST_ID = "requestId";
    private static final String ASYNC_TRACE = TelemetryFilter.class.getName() + ".trace";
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
    protected boolean shouldNotFilterAsyncDispatch() {
        return false;
    }

    @Override
    protected void doFilterInternal(HttpServletRequest request, HttpServletResponse response, FilterChain chain)
            throws ServletException, IOException {
        RequestTrace trace;
        if (isAsyncDispatch(request) && request.getAttribute(ASYNC_TRACE) instanceof RequestTrace saved) {
            trace = saved;
            RequestTrace.bind(trace);
        } else {
            trace = RequestTrace.start(UUID.randomUUID().toString().substring(0, 8));
            response.setHeader("X-Request-Id", trace.id);
            trace.client = client(request.getHeader(APP_HEADER));
            trace.bytesIn = Math.max(0, request.getContentLengthLong());
        }
        ByteCounter counted = new ByteCounter(response);
        int status = 500;
        try {
            chain.doFilter(request, counted);
            status = response.getStatus();
        } finally {
            try {
                if (request.isAsyncStarted()) awaitResponse(request, counted, trace);
                else finish(request, counted, trace, status);
            } finally {
                RequestTrace.clear();
            }
        }
    }

    // MVC renders on ASYNC redispatch. A timeout or disconnect can skip that dispatch.
    private void awaitResponse(HttpServletRequest request, ByteCounter response, RequestTrace trace) {
        request.setAttribute(ASYNC_TRACE, trace);
        try {
            request.getAsyncContext().addListener(new AsyncListener() {
                private volatile int fallback = HttpServletResponse.SC_INTERNAL_SERVER_ERROR;

                @Override public void onTimeout(AsyncEvent event) {
                    fallback = HttpServletResponse.SC_SERVICE_UNAVAILABLE;
                }

                @Override public void onError(AsyncEvent event) {}
                @Override public void onStartAsync(AsyncEvent event) {}

                @Override public void onComplete(AsyncEvent event) {
                    int status = response.getStatus();
                    finish(request, response, trace, status >= 400 ? status : fallback);
                }
            });
        } catch (IllegalStateException alreadyComplete) {
            finish(request, response, trace, HttpServletResponse.SC_INTERNAL_SERVER_ERROR);
        }
    }

    private void finish(HttpServletRequest request, ByteCounter counted, RequestTrace trace, int status) {
        if (!trace.finish()) return;
        trace.bytesOut = counted.bytes();
        // Reporting play is not itself gameplay traffic.
        if (!request.getRequestURI().equals(PlayTelemetryController.PATH))
            telemetry.record(request.getMethod(), request.getRequestURI(), status, trace);
    }

    static String client(String header) {
        var app = APP.matcher(header == null ? "" : header);
        return app.matches() ? app.group(1) + " " + app.group(2) : Telemetry.UNKNOWN_CLIENT;
    }
}
