package com.musictycoon.ops;

import java.time.Duration;
import java.time.Instant;
import java.time.ZoneId;
import java.time.format.DateTimeFormatter;
import java.util.EnumMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/**
 * Maintenance window and per-channel locks. Every player request asks this, so the settings are kept in memory and
 * read again every few seconds (another server may have changed them). If the table cannot be read, the last known
 * settings stay: a database hiccup must not open or close the game.
 */
@Component
class Gate implements OpsTasks.Source {
    /** @param allowUserIds players who can still play, to check the game before opening it again */
    record Maintenance(boolean enabled, Instant startsAt, Instant endsAt, String message, List<Long> allowUserIds) {
        static final Maintenance OFF = new Maintenance(false, null, null, "", List.of());

        Maintenance {
            message = message == null ? "" : message;
            allowUserIds = allowUserIds == null ? List.of() : List.copyOf(allowUserIds);
        }

        boolean active(Instant now) {
            return enabled && (startsAt == null || !now.isBefore(startsAt)) && (endsAt == null || now.isBefore(endsAt));
        }
    }

    record Lock(Domain domain, String message) {}

    record Locks(List<Lock> locked) {
        Locks {
            locked = locked == null ? List.of() : List.copyOf(locked);
        }
    }

    static final String MAINTENANCE = "maintenance";
    static final String LOCKS = "locks";
    private static final Logger log = LoggerFactory.getLogger(Gate.class);
    private static final DateTimeFormatter TIME = DateTimeFormatter.ofPattern("M월 d일 HH:mm");

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final JsonMapper json;
    private volatile Maintenance maintenance = Maintenance.OFF;
    private volatile Map<Domain, String> locks = Map.of();
    private volatile boolean loaded;

    Gate(JdbcClient jdbc, GameClock clock, JsonMapper json) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.json = json;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(OpsTasks.Task.everyProcess("점검·잠금 설정 확인", Duration.ofSeconds(5), this::refresh));
    }

    void refresh() {
        try {
            Map<String, String> rows = new java.util.HashMap<>();
            jdbc.sql("SELECT `key`, `value` FROM ops_setting").query(rs -> {
                rows.put(rs.getString(1), rs.getString(2));
            });
            maintenance = rows.containsKey(MAINTENANCE) ? json.readValue(rows.get(MAINTENANCE), Maintenance.class)
                    : Maintenance.OFF;
            Map<Domain, String> next = new EnumMap<>(Domain.class);
            if (rows.containsKey(LOCKS))
                json.readValue(rows.get(LOCKS), Locks.class).locked().forEach(l -> next.put(l.domain(), l.message()));
            locks = next;
            loaded = true;
        } catch (RuntimeException e) {
            log.warn("Could not read ops_setting, keeping the previous switches: {}", e.toString());
        }
    }

    /** @param adminId null for an automatic change (AiSwitch) */
    void save(String key, Object value, Long adminId) {
        jdbc.sql("""
                        INSERT INTO ops_setting (`key`, `value`, updated_by, updated_at) VALUES (?, ?, ?, CURRENT_TIMESTAMP(3))
                        ON DUPLICATE KEY UPDATE `value` = VALUES(`value`), updated_by = VALUES(updated_by), updated_at = VALUES(updated_at)
                        """)
                .params(key, json.writeValueAsString(value), adminId).update();
    }

    Maintenance maintenance() {
        if (!loaded) refresh();
        return maintenance;
    }

    Map<Domain, String> locks() {
        if (!loaded) refresh();
        return locks;
    }

    boolean inMaintenance() {
        return maintenance().active(clock.now());
    }

    /** Throws 503 when the request must wait. The game shows the message as is. */
    void check(String method, String path, Long userId) {
        Maintenance m = maintenance();
        if (m.active(clock.now()) && (userId == null || !m.allowUserIds().contains(userId)))
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "MAINTENANCE", describe(m, clock.zone()));
        Domain domain = Domain.of(path);
        String message = locks().get(domain);
        if (message != null && domain.blocks(method, path))
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "FEATURE_LOCKED",
                    message.isBlank() ? "잠시 이용할 수 없는 기능입니다. 잠시 후 다시 시도해 주세요." : message);
    }

    private static String describe(Maintenance m, ZoneId zone) {
        String text = m.message().isBlank() ? "서버 점검 중입니다." : m.message();
        return m.endsAt() == null ? text : text + " (" + TIME.withZone(zone).format(m.endsAt()) + " 종료 예정)";
    }
}
