package com.musictycoon.ops;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.util.concurrent.atomic.AtomicReference;
import java.util.function.Consumer;

import com.musictycoon.common.error.ApiException;
import jakarta.servlet.AsyncEvent;
import jakarta.servlet.DispatcherType;
import org.junit.jupiter.api.Test;
import org.slf4j.MDC;
import org.springframework.http.HttpStatus;
import org.springframework.mock.web.MockAsyncContext;
import org.springframework.mock.web.MockHttpServletRequest;
import org.springframework.mock.web.MockHttpServletResponse;
import org.springframework.web.servlet.HandlerInterceptor;
import org.springframework.web.servlet.config.annotation.InterceptorRegistration;
import org.springframework.web.servlet.config.annotation.InterceptorRegistry;

class AsyncLoginTelemetryTest {
    private static final String LOGIN = "/api/v1/auth/guest/session";
    private final Telemetry telemetry = new Telemetry();
    private final TelemetryFilter filter = new TelemetryFilter(telemetry);
    private final MockHttpServletRequest request = new MockHttpServletRequest("POST", LOGIN);
    private final MockHttpServletResponse response = new MockHttpServletResponse();
    private final AtomicReference<Consumer<Runnable>> worker = new AtomicReference<>();

    @Test
    void onlyAnAlreadyAdmittedGuestLoginCanRenderDuringMaintenance() throws Exception {
        var gate = new Gate(null, null, null) {
            boolean closed;
            @Override void check(String method, String path, Long userId) {
                if (closed) throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "MAINTENANCE", "closed");
            }
        };
        var registry = new InterceptorRegistry() {
            HandlerInterceptor interceptor;
            @Override public InterceptorRegistration addInterceptor(HandlerInterceptor value) {
                interceptor = value;
                return super.addInterceptor(value);
            }
        };
        new OpsWebConfig(gate).addInterceptors(registry);
        var handler = new Object();
        assertThat(registry.interceptor.preHandle(request, response, handler)).isTrue();
        gate.closed = true;
        request.setDispatcherType(DispatcherType.ASYNC);
        assertThat(registry.interceptor.preHandle(request, response, handler)).isTrue();
        request.setRequestURI("/api/v1/hub/hud");
        assertThatThrownBy(() -> registry.interceptor.preHandle(request, response, handler))
                .isInstanceOf(ApiException.class);
        var fresh = new MockHttpServletRequest("POST", LOGIN);
        assertThatThrownBy(() -> registry.interceptor.preHandle(fresh, response, handler))
                .isInstanceOf(ApiException.class);
        fresh.setDispatcherType(DispatcherType.ASYNC);
        assertThatThrownBy(() -> registry.interceptor.preHandle(fresh, response, handler))
                .isInstanceOf(ApiException.class);
    }

    private MockAsyncContext start() throws Exception {
        request.setAsyncSupported(true);
        filter.doFilter(request, response, (req, res) -> {
            RequestTrace.current().route = LOGIN;
            worker.set(RequestTrace.capture());
            req.startAsync(req, res);
        });
        assertThat(telemetry.traces("latest", 5)).isEmpty();
        assertThat(RequestTrace.current()).isNull();
        return (MockAsyncContext) request.getAsyncContext();
    }

    @Test
    void recordsOnlyTheFinalResponseWithWorkerSqlAndTheSameRequestId() throws Exception {
        MockAsyncContext async = start();
        String id = response.getHeader("X-Request-Id");
        worker.get().accept(() -> {
            assertThat(MDC.get(TelemetryFilter.REQUEST_ID)).isEqualTo(id);
            RequestTrace.current().sql("SELECT ?", 2, false);
        });
        assertThat(RequestTrace.current()).isNull();
        assertThat(MDC.get(TelemetryFilter.REQUEST_ID)).isNull();

        request.setAsyncStarted(false);
        request.setDispatcherType(DispatcherType.ASYNC);
        filter.doFilter(request, response, (req, res) -> {
            assertThat(RequestTrace.current().id).isEqualTo(id);
            response.setStatus(401);
            res.getOutputStream().write(new byte[23]);
        });
        async.complete();
        assertThat(telemetry.traces("latest", 5)).singleElement().satisfies(t -> {
            assertThat(t.id()).isEqualTo(id);
            assertThat(t.status()).isEqualTo(401);
            assertThat(t.sqlCount()).isOne();
        });
        assertThat(telemetry.routes(1)).singleElement().satisfies(t -> assertThat(t.bytesOut()).isEqualTo(23));
    }

    @Test
    void timeoutWithoutRedispatchFinishesOnceAndLateWorkerFailureLeavesNoTraceBound() throws Exception {
        MockAsyncContext async = start();
        for (var listener : async.getListeners()) listener.onTimeout(new AsyncEvent(async));
        async.complete();
        assertThatThrownBy(() -> worker.get().accept(() -> {
            RequestTrace.current().sql("SELECT ?", 5, false);
            throw new IllegalStateException("late result");
        })).isInstanceOf(IllegalStateException.class);
        assertThat(RequestTrace.current()).isNull();
        assertThat(MDC.get(TelemetryFilter.REQUEST_ID)).isNull();
        assertThat(telemetry.traces("latest", 5)).singleElement().satisfies(t -> {
            assertThat(t.status()).isEqualTo(503);
            assertThat(t.sqlCount()).isZero();
        });
    }
}
