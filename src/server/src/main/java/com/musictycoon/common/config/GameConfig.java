package com.musictycoon.common.config;

import java.math.BigDecimal;
import java.util.Optional;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * Balance values in the game_config table (NFR-005). Keys start with the owning feature, for example
 * {@code production.cost.4} or {@code auction.extend.seconds}. Each owner adds its keys in its own migration.
 * Values are read on every call so an operator change applies without a restart.
 */
@Component
public class GameConfig {
    private final JdbcClient jdbc;

    public GameConfig(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    public Optional<String> find(String key) {
        return jdbc.sql("SELECT `value` FROM game_config WHERE `key` = ?")
                .param(key)
                .query(String.class)
                .optional();
    }

    /** @throws IllegalStateException when the key is missing: a missing balance value is a deployment error. */
    public String get(String key) {
        return find(key).orElseThrow(() -> new IllegalStateException("game_config has no key: " + key));
    }

    public int getInt(String key) {
        return Integer.parseInt(get(key).trim());
    }

    public long getLong(String key) {
        return Long.parseLong(get(key).trim());
    }

    public BigDecimal getDecimal(String key) {
        return new BigDecimal(get(key).trim());
    }
}
