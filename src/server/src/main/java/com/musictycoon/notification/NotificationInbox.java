package com.musictycoon.notification;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.List;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-018. The HUD and inbox include every unread event, even announcements omitted from the away summary. */
@Service
public class NotificationInbox {
    record Entry(long notificationId, String type, String message, String linkTarget,
                 Instant createdAt, boolean read, Instant readAt) {}
    record Page(List<Entry> notifications, long unreadCount, Long nextBeforeId) {}
    record ReadResult(int updatedCount, long unreadCount) {}

    private final JdbcClient jdbc;
    private final GameClock clock;

    NotificationInbox(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    public long unreadCount(long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM notification WHERE agency_id = ? AND read_at IS NULL")
                .param(agencyId).query(Long.class).single();
    }

    @Transactional(readOnly = true)
    public Page list(long agencyId, Long beforeId, int limit) {
        if (limit < 1 || limit > 100) {
            throw new ApiException(HttpStatus.BAD_REQUEST, "INVALID_REQUEST", "알림은 한 번에 1~100건까지 조회할 수 있어요.");
        }
        // Keep the order stable across pages, even for events created in the same second.
        String sql = """
                SELECT id, type, message, link_target, created_at, read_at
                FROM notification WHERE agency_id = :agency
                """;
        if (beforeId != null) {
            sql += " AND (created_at < :time OR (created_at = :time AND id < :before))";
        }
        var query = jdbc.sql(sql + " ORDER BY created_at DESC, id DESC LIMIT :size")
                .param("agency", agencyId).param("size", limit + 1);
        if (beforeId != null) {
            Timestamp time = jdbc.sql("SELECT created_at FROM notification WHERE agency_id = ? AND id = ?")
                    .params(agencyId, beforeId).query(Timestamp.class).optional().orElseThrow(NotificationInbox::missing);
            query.param("time", time).param("before", beforeId);
        }
        List<Entry> rows = query.query((rs, n) -> {
            Timestamp readAt = rs.getTimestamp("read_at");
            return new Entry(rs.getLong("id"), rs.getString("type"), rs.getString("message"),
                    rs.getString("link_target"), rs.getTimestamp("created_at").toInstant(),
                    readAt != null, readAt == null ? null : readAt.toInstant());
        }).list();
        boolean more = rows.size() > limit;
        return new Page(more ? rows.subList(0, limit) : rows, unreadCount(agencyId),
                more ? rows.get(limit - 1).notificationId() : null);
    }

    @Transactional
    public ReadResult read(long agencyId, long id) {
        int updated = jdbc.sql("UPDATE notification SET read_at = ? WHERE agency_id = ? AND id = ? AND read_at IS NULL")
                .params(now(), agencyId, id).update();
        if (updated == 0 && jdbc.sql("SELECT id FROM notification WHERE agency_id = ? AND id = ?")
                .params(agencyId, id).query(Long.class).optional().isEmpty()) {
            throw missing();
        }
        return new ReadResult(updated, unreadCount(agencyId));
    }

    @Transactional
    public ReadResult readAll(long agencyId) {
        int updated = jdbc.sql("UPDATE notification SET read_at = ? WHERE agency_id = ? AND read_at IS NULL")
                .params(now(), agencyId).update();
        return new ReadResult(updated, unreadCount(agencyId));
    }

    private Timestamp now() {
        return Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS));
    }

    private static ApiException missing() {
        return new ApiException(HttpStatus.NOT_FOUND, "NOTIFICATION_NOT_FOUND", "알림을 찾을 수 없어요.");
    }
}
