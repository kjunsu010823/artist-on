package com.musictycoon.ops;

import java.util.OptionalLong;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import jakarta.servlet.DispatcherType;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.servlet.http.HttpServletResponse;
import org.springframework.context.annotation.Configuration;
import org.springframework.web.servlet.HandlerInterceptor;
import org.springframework.web.servlet.HandlerMapping;
import org.springframework.web.servlet.config.annotation.InterceptorRegistry;
import org.springframework.web.servlet.config.annotation.WebMvcConfigurer;

/** Runs after security and routing, before the controller: names the request and asks the {@link Gate}. */
@Configuration(proxyBeanMethods = false)
class OpsWebConfig implements WebMvcConfigurer {
    private static final String ADMITTED_LOGIN = OpsWebConfig.class.getName() + ".admittedGuestSession";
    private static final String ADMITTED_HUD = OpsWebConfig.class.getName() + ".admittedHudUser";
    private final Gate gate;

    OpsWebConfig(Gate gate) {
        this.gate = gate;
    }

    @Override
    public void addInterceptors(InterceptorRegistry registry) {
        registry.addInterceptor(new HandlerInterceptor() {
            @Override
            public boolean preHandle(HttpServletRequest request, HttpServletResponse response, Object handler) {
                RequestTrace trace = RequestTrace.current();
                OptionalLong user = CurrentAgency.userIdOf(request.getUserPrincipal());
                Long userId = user.isPresent() ? user.getAsLong() : null;
                if (trace != null) {
                    Object pattern = request.getAttribute(HandlerMapping.BEST_MATCHING_PATTERN_ATTRIBUTE);
                    trace.route = pattern == null ? null : pattern.toString();
                    trace.userId = userId;
                }
                // The app keeps reporting during maintenance: that is how the console sees who is waiting.
                if (request.getRequestURI().equals(PlayTelemetryController.PATH)) return true;
                // Rendering an accepted login after commit must not check a second maintenance window.
                boolean login = "POST".equals(request.getMethod())
                        && "/api/v1/auth/guest/session".equals(request.getRequestURI());
                if (login && request.getDispatcherType() == DispatcherType.ASYNC
                        && Boolean.TRUE.equals(request.getAttribute(ADMITTED_LOGIN))) return true;
                boolean hud = userId != null && "GET".equals(request.getMethod())
                        && "/api/v1/hub/hud".equals(request.getRequestURI());
                // Only render the result of this same authenticated player's already admitted read.
                if (hud && request.getDispatcherType() == DispatcherType.ASYNC
                        && userId.equals(request.getAttribute(ADMITTED_HUD))) return true;
                try {
                    gate.check(request.getMethod(), request.getRequestURI(), userId);
                    if (request.getDispatcherType() == DispatcherType.REQUEST) {
                        if (login) request.setAttribute(ADMITTED_LOGIN, Boolean.TRUE);
                        if (hud) request.setAttribute(ADMITTED_HUD, userId);
                    }
                } catch (ApiException e) {
                    if (trace != null) trace.errorCode = e.code(); // afterCompletion is not called for a refusal here
                    throw e;
                }
                return true;
            }

            @Override
            public void afterCompletion(HttpServletRequest request, HttpServletResponse response, Object handler,
                                        Exception failure) {
                RequestTrace trace = RequestTrace.current();
                if (trace == null) return;
                Object handled = request.getAttribute(org.springframework.web.servlet.DispatcherServlet.EXCEPTION_ATTRIBUTE);
                if (failure == null && handled instanceof Exception e) failure = e;
                if (failure instanceof ApiException api) trace.errorCode = api.code();
                else if (failure != null) trace.errorCode = failure.getClass().getSimpleName();
            }
        }).addPathPatterns("/api/**");
    }
}
