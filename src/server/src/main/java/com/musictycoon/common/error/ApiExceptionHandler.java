package com.musictycoon.common.error;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.dao.DataAccessResourceFailureException;
import org.springframework.dao.QueryTimeoutException;
import org.springframework.dao.RecoverableDataAccessException;
import org.springframework.dao.TransientDataAccessResourceException;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpMethod;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.http.converter.HttpMessageNotReadableException;
import org.springframework.web.HttpMediaTypeNotSupportedException;
import org.springframework.web.HttpRequestMethodNotSupportedException;
import org.springframework.web.bind.MissingServletRequestParameterException;
import org.springframework.transaction.CannotCreateTransactionException;
import org.springframework.transaction.TransactionSystemException;
import org.springframework.web.bind.MethodArgumentNotValidException;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.RestControllerAdvice;
import org.springframework.web.method.annotation.MethodArgumentTypeMismatchException;

/** Every error body is {@code {"code": "...", "message": "..."}}. */
@RestControllerAdvice
public class ApiExceptionHandler {
    public record ErrorBody(String code, String message) {}

    static final String DB_UNAVAILABLE = "SERVICE_UNAVAILABLE";
    private static final Logger log = LoggerFactory.getLogger(ApiExceptionHandler.class);

    @ExceptionHandler(ApiException.class)
    ResponseEntity<ErrorBody> api(ApiException e) {
        return ResponseEntity.status(e.status()).body(new ErrorBody(e.code(), e.getMessage()));
    }

    @ExceptionHandler({MethodArgumentNotValidException.class, HttpMessageNotReadableException.class,
            MissingServletRequestParameterException.class, MethodArgumentTypeMismatchException.class})
    ResponseEntity<ErrorBody> badRequest(Exception e) {
        return ResponseEntity.status(HttpStatus.BAD_REQUEST)
                .body(new ErrorBody("INVALID_REQUEST", "요청 형식이 올바르지 않습니다."));
    }

    /** QA-D-005 (NEG-03): Spring's own body for these broke the {code, message} shape the game reads. */
    @ExceptionHandler(HttpMediaTypeNotSupportedException.class)
    ResponseEntity<ErrorBody> unsupportedMediaType(HttpMediaTypeNotSupportedException e) {
        return ResponseEntity.status(HttpStatus.UNSUPPORTED_MEDIA_TYPE)
                .body(new ErrorBody("UNSUPPORTED_MEDIA_TYPE", "JSON 형식(application/json)으로 보내 주세요."));
    }

    @ExceptionHandler(HttpRequestMethodNotSupportedException.class)
    ResponseEntity<ErrorBody> methodNotAllowed(HttpRequestMethodNotSupportedException e) {
        var answer = ResponseEntity.status(HttpStatus.METHOD_NOT_ALLOWED);
        if (e.getSupportedHttpMethods() != null) answer.allow(e.getSupportedHttpMethods().toArray(new HttpMethod[0]));
        return answer.body(new ErrorBody("METHOD_NOT_ALLOWED", "지원하지 않는 요청 방식입니다."));
    }

    /**
     * The database could not be reached in time (QA R-05): no connection from the pool, a cut or silent socket, or
     * a statement timeout. A 503 the game can show beats a 500 or a client timeout. The write normally did not
     * commit, so the player can try again; if the cut came during the commit itself, the expected-state guards
     * (STALE_ROLL_COUNT, ALREADY_RECRUITED, ...) reject the repeat instead of applying it twice.
     * TransactionSystemException is the commit or rollback itself failing on a dead connection (RES-02 found it
     * as a 500: "JDBC rollback failed").
     */
    @ExceptionHandler({DataAccessResourceFailureException.class, TransientDataAccessResourceException.class,
            RecoverableDataAccessException.class, QueryTimeoutException.class, CannotCreateTransactionException.class,
            TransactionSystemException.class})
    ResponseEntity<ErrorBody> databaseUnavailable(Exception e) {
        log.warn("Database unavailable, answered 503: {}", e.toString());
        return ResponseEntity.status(HttpStatus.SERVICE_UNAVAILABLE)
                .header(HttpHeaders.RETRY_AFTER, "5")
                .body(new ErrorBody(DB_UNAVAILABLE, "서버가 잠시 바쁩니다. 잠시 뒤에 다시 시도해 주세요."));
    }
}
