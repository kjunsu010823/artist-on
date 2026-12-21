package com.musictycoon.common.error;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.List;
import java.util.Set;

import org.junit.jupiter.api.Test;
import org.springframework.http.HttpMethod;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.web.HttpMediaTypeNotSupportedException;
import org.springframework.web.HttpRequestMethodNotSupportedException;
import org.springframework.web.bind.MissingServletRequestParameterException;

/** QA-D-005 (NEG-03): framework errors answer in the game's {code, message} shape too. */
class ErrorBodyShapeTest {
    private final ApiExceptionHandler handler = new ApiExceptionHandler();

    @Test
    void plainTextBodyIsA415TheGameCanRead() {
        var answer = handler.unsupportedMediaType(
                new HttpMediaTypeNotSupportedException(MediaType.TEXT_PLAIN, List.of(MediaType.APPLICATION_JSON)));
        assertThat(answer.getStatusCode()).isEqualTo(HttpStatus.UNSUPPORTED_MEDIA_TYPE);
        assertThat(answer.getBody().code()).isEqualTo("UNSUPPORTED_MEDIA_TYPE");
        assertThat(answer.getBody().message()).isNotBlank();
    }

    @Test
    void wrongMethodIsA405WithAllowAndTheGameShape() {
        var answer = handler.methodNotAllowed(new HttpRequestMethodNotSupportedException("DELETE", Set.of("GET", "POST")));
        assertThat(answer.getStatusCode()).isEqualTo(HttpStatus.METHOD_NOT_ALLOWED);
        assertThat(answer.getHeaders().getAllow()).contains(HttpMethod.GET, HttpMethod.POST);
        assertThat(answer.getBody().code()).isEqualTo("METHOD_NOT_ALLOWED");
    }

    @Test
    void missingParameterIsTheUsualInvalidRequest() {
        var answer = handler.badRequest(new MissingServletRequestParameterException("page", "int"));
        assertThat(answer.getStatusCode()).isEqualTo(HttpStatus.BAD_REQUEST);
        assertThat(answer.getBody().code()).isEqualTo("INVALID_REQUEST");
    }
}
