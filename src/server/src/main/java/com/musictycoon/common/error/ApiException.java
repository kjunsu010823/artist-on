package com.musictycoon.common.error;

import org.springframework.http.HttpStatus;

/**
 * A failure the client should show. {@code code} is stable and the Unity client branches on it;
 * {@code message} is Korean text that can be shown as is.
 */
public class ApiException extends RuntimeException {
    private final HttpStatus status;
    private final String code;

    public ApiException(HttpStatus status, String code, String message) {
        super(message);
        this.status = status;
        this.code = code;
    }

    public HttpStatus status() {
        return status;
    }

    public String code() {
        return code;
    }
}
