package com.musictycoon.common.error;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.SQLTransientConnectionException;

import org.junit.jupiter.api.Test;
import org.springframework.boot.env.YamlPropertySourceLoader;
import org.springframework.core.env.PropertySource;
import org.springframework.core.io.ClassPathResource;
import org.springframework.dao.QueryTimeoutException;
import org.springframework.dao.RecoverableDataAccessException;
import org.springframework.http.HttpHeaders;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.CannotGetJdbcConnectionException;
import org.springframework.transaction.CannotCreateTransactionException;
import org.springframework.transaction.TransactionSystemException;

/** QA R-05 / RES-02: a database that cannot answer gives the game a quick 503, not a 500 or a client timeout. */
class DatabaseUnavailableTest {
    private final ApiExceptionHandler handler = new ApiExceptionHandler();

    @Test
    void noConnectionFromThePoolIsA503ThePlayerCanRetry() {
        var noConnection = new CannotGetJdbcConnectionException("Failed to obtain JDBC Connection",
                new SQLTransientConnectionException("HikariPool-1 - Connection is not available, request timed out after 3000ms"));
        for (Exception e : new Exception[] {noConnection,
                new CannotCreateTransactionException("Could not open JDBC Connection for transaction", noConnection),
                new RecoverableDataAccessException("Communications link failure"),
                new QueryTimeoutException("Statement cancelled due to timeout"),
                // RES-02: the cut came between the statement and the rollback
                new TransactionSystemException("JDBC rollback failed", new java.sql.SQLException("Connection is closed"))}) {
            var answer = handler.databaseUnavailable(e);
            assertThat(answer.getStatusCode()).isEqualTo(HttpStatus.SERVICE_UNAVAILABLE);
            assertThat(answer.getHeaders().getFirst(HttpHeaders.RETRY_AFTER)).isEqualTo("5");
            assertThat(answer.getBody().code()).isEqualTo(ApiExceptionHandler.DB_UNAVAILABLE);
            assertThat(answer.getBody().message()).isNotBlank();
        }
    }

    @Test
    void productionGivesUpWellInsideTheGamesEightSecondTimeout() throws Exception {
        PropertySource<?> prod = new YamlPropertySourceLoader()
                .load("prod", new ClassPathResource("application-prod.yml")).getFirst();
        int wait = defaultOf(prod, "spring.datasource.hikari.connection-timeout");
        int validate = defaultOf(prod, "spring.datasource.hikari.validation-timeout");
        int tcp = defaultOf(prod, "spring.datasource.hikari.data-source-properties.connectTimeout");
        int socket = defaultOf(prod, "spring.datasource.hikari.data-source-properties.socketTimeout");

        assertThat(wait).isBetween(250, 5000); // Hikari refuses less than 250 ms; the game waits 8 s
        assertThat(validate).isLessThan(wait);
        assertThat(tcp).isLessThanOrEqualTo(wait);
        assertThat(socket).isGreaterThan(wait); // a slow but working statement still finishes
    }

    /** "${ENV:3000}" -> 3000 */
    private static int defaultOf(PropertySource<?> source, String key) {
        String raw = String.valueOf(source.getProperty(key));
        assertThat(raw).as(key).matches("\\$\\{[A-Z_]+:\\d+}");
        return Integer.parseInt(raw.substring(raw.indexOf(':') + 1, raw.length() - 1));
    }
}
