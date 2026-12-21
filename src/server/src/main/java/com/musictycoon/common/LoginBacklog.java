package com.musictycoon.common;

import java.util.concurrent.atomic.AtomicInteger;

import io.micrometer.core.instrument.MeterRegistry;
import jakarta.servlet.http.HttpServletRequest;
import org.springframework.stereotype.Component;
import org.springframework.web.context.request.NativeWebRequest;
import org.springframework.web.context.request.async.DeferredResult;
import org.springframework.web.context.request.async.DeferredResultProcessingInterceptor;
import org.springframework.web.context.request.async.WebAsyncUtils;

/** Count accepted guest renewals until the servlet response completes, including the redispatch. */
@Component
public final class LoginBacklog implements DeferredResultProcessingInterceptor {
    private final AtomicInteger pending = new AtomicInteger();

    public LoginBacklog(MeterRegistry registry) {
        registry.gauge("game.login.responses.pending", pending);
    }

    public void track(HttpServletRequest request) {
        WebAsyncUtils.getAsyncManager(request).registerDeferredResultInterceptor(this, this);
    }

    @Override
    public <T> void preProcess(NativeWebRequest request, DeferredResult<T> result) {
        pending.incrementAndGet();
    }

    @Override
    public <T> void afterCompletion(NativeWebRequest request, DeferredResult<T> result) {
        pending.decrementAndGet();
    }

    public int pending() {
        return pending.get();
    }
}
