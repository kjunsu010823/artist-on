package com.musictycoon.common;

import io.swagger.v3.oas.models.Components;
import io.swagger.v3.oas.models.OpenAPI;
import io.swagger.v3.oas.models.info.Info;
import io.swagger.v3.oas.models.security.SecurityRequirement;
import io.swagger.v3.oas.models.security.SecurityScheme;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Configuration;

/**
 * Swagger UI at /swagger-ui.html. Press Authorize and paste an accessToken from /api/v1/auth/guest
 * (or an operator token for /admin/api). Field-level docs live in docs/06-api/api-spec.md.
 */
@Configuration(proxyBeanMethods = false)
class OpenApiConfig {
    @Bean
    OpenAPI musicTycoonApi() {
        return new OpenAPI()
                .info(new Info().title("음악 타이쿤 API").version("v1")
                        .description("플레이어 API (/api/v1)와 운영자 API (/admin/api). 오류 본문은 {code, message}."))
                .components(new Components().addSecuritySchemes("bearer",
                        new SecurityScheme().type(SecurityScheme.Type.HTTP).scheme("bearer").bearerFormat("JWT")))
                .addSecurityItem(new SecurityRequirement().addList("bearer"));
    }
}
