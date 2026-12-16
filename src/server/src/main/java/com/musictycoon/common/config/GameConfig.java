package com.musictycoon.common.config;

import java.math.BigDecimal;
import java.util.HashMap;
import java.util.Map;
import java.util.Optional;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import org.springframework.web.context.request.RequestAttributes;
import org.springframework.web.context.request.RequestContextHolder;

/**
 * Balance values in the game_config table (NFR-005). Keys start with the owning feature, for example
 * {@code production.cost.4} or {@code auction.extend.seconds}. Each owner adds its keys in its own migration.
 * An operator change applies without a restart: one HTTP request reads the table once and then keeps to what it saw,
 * so a request never mixes values from before and after a balance patch. Scheduled jobs read every time.
 */
@Component
public class GameConfig {
    static final String CACHE = GameConfig.class.getName() + ".CACHE";

    private final JdbcClient jdbc;

    public GameConfig(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    public Optional<String> find(String key) {
        Map<String, String> seen = seenByThisRequest();
        if (seen == null) {
            return jdbc.sql("SELECT `value` FROM game_config WHERE `key` = ?").param(key).query(String.class).optional();
        }
        if (seen.isEmpty()) {
            jdbc.sql("SELECT `key`, `value` FROM game_config").query(r -> {
                seen.put(r.getString(1), r.getString(2));
            });
        }
        return Optional.ofNullable(seen.get(key));
    }

    @SuppressWarnings("unchecked")
    private static Map<String, String> seenByThisRequest() {
        RequestAttributes request = RequestContextHolder.getRequestAttributes();
        return request == null ? null : (Map<String, String>) request.getAttribute(CACHE, RequestAttributes.SCOPE_REQUEST);
    }

    static Map<String, String> emptyCache() {
        return new HashMap<>();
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
