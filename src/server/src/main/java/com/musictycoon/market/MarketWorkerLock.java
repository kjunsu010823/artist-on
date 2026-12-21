package com.musictycoon.market;

import java.sql.Connection;
import java.sql.SQLException;
import java.util.function.Supplier;

import javax.sql.DataSource;
import org.springframework.stereotype.Component;

/** A MySQL session lock serializes launches and recovery across worker processes. */
@Component
class MarketWorkerLock {
    private static final String KEY = "SHA2(CONCAT(DATABASE(), ':artist-on-market'), 256)";
    private final DataSource dataSource;
    private final ThreadLocal<Connection> holder = new ThreadLocal<>();

    MarketWorkerLock(DataSource dataSource) {
        this.dataSource = dataSource;
    }

    <T> T exclusive(Supplier<T> action) {
        try (Connection connection = dataSource.getConnection()) {
            if (scalar(connection, "SELECT GET_LOCK(" + KEY + ",0)") != 1) {
                throw new IllegalStateException("Another market worker owns the database lock");
            }
            holder.set(connection);
            try {
                return action.get();
            } finally {
                holder.remove();
                try {
                    if (scalar(connection, "SELECT RELEASE_LOCK(" + KEY + ")") != 1) {
                        connection.abort(Runnable::run);
                    }
                } catch (SQLException error) {
                    // Never return a session with an uncertain lock state to the pool.
                    connection.abort(Runnable::run);
                    throw error;
                }
            }
        } catch (SQLException error) {
            throw new IllegalStateException("Cannot acquire or release market worker lock", error);
        }
    }

    void verifyOwner() {
        Connection connection = holder.get();
        try {
            if (connection == null ||
                    scalar(connection, "SELECT IS_USED_LOCK(" + KEY + ") = CONNECTION_ID()") != 1) {
                throw new IllegalStateException("Market worker lost its database lock");
            }
        } catch (SQLException error) {
            throw new IllegalStateException("Market worker lock connection lost", error);
        }
    }

    private int scalar(Connection connection, String sql) throws SQLException {
        try (var statement = connection.createStatement(); var rows = statement.executeQuery(sql)) {
            if (!rows.next()) throw new SQLException("No lock result");
            return rows.getInt(1);
        }
    }
}
