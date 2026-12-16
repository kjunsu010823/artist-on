package com.musictycoon.ops;

import java.util.OptionalLong;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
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
                try {
                    gate.check(request.getMethod(), request.getRequestURI(), userId);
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
