package com.musictycoon.ops;

import java.nio.charset.StandardCharsets;
import java.security.MessageDigest;
import java.security.NoSuchAlgorithmException;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.HexFormat;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;
import tools.jackson.databind.json.JsonMapper;

/**
 * Writes what operators change as a hash chain. Call it last inside the transaction that makes the change: it locks
 * the single chain head until commit, so the record and the change succeed or fail together.
 */
@Service
public class OpsAudit {
    record Entry(long id, Instant at, Long adminId, String adminLoginId, String action, String targetType, String targetId,
                 String summary, String detail, String prevHash, String hash) {}

    /** @param brokenAt first row whose hash does not match, or null when the chain is whole */
    record Verification(boolean intact, long checked, Long brokenAt, String lastHash) {}

    record DayCount(LocalDate date, String adminLoginId, String action, long count) {}

    private static final String COLUMNS = """
            SELECT o.id, o.at, o.admin_id, u.login_id, o.action, o.target_type, o.target_id, o.summary, o.detail,
                   o.prev_hash, o.hash
            FROM ops_audit o LEFT JOIN admin_user u ON u.id = o.admin_id
            """;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final JsonMapper json;

    OpsAudit(JdbcClient jdbc, GameClock clock, JsonMapper json) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.json = json;
    }

    /** @param adminId the operator, or null for scheduled work */
    @Transactional(propagation = Propagation.MANDATORY)
    public void write(Long adminId, String action, String targetType, Object targetId, String summary, Map<String, ?> detail) {
        record Head(long id, String hash) {}
        Head head = jdbc.sql("SELECT last_id, last_hash FROM ops_audit_head WHERE one = 1 FOR UPDATE")
                .query((r, n) -> new Head(r.getLong(1), r.getString(2))).single();
        long id = head.id() + 1;
        Instant at = clock.now().truncatedTo(ChronoUnit.MILLIS);
        String target = String.valueOf(targetId);
        String text = summary.length() > 300 ? summary.substring(0, 299) + "…" : summary;
        String body = json.writeValueAsString(detail);
        String hash = hash(head.hash(), id, at, adminId, action, targetType, target, text, body);
        jdbc.sql("""
                        INSERT INTO ops_audit (id, at, admin_id, action, target_type, target_id, summary, detail, prev_hash, hash)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                        """)
                .params(java.util.Arrays.asList(id, Timestamp.from(at), adminId, action, targetType, target, text, body,
                        head.hash(), hash)).update();
        jdbc.sql("UPDATE ops_audit_head SET last_id = ?, last_hash = ? WHERE one = 1").params(id, hash).update();
    }

    List<Entry> list(Long beforeId, Long adminId, String action, String query, int limit) {
        StringBuilder where = new StringBuilder(" WHERE 1 = 1");
        List<Object> params = new ArrayList<>();
        if (beforeId != null) {
            where.append(" AND o.id < ?");
            params.add(beforeId);
        }
        if (adminId != null) {
            where.append(" AND o.admin_id = ?");
            params.add(adminId);
        }
        if (action != null && !action.isBlank()) {
            where.append(" AND o.action LIKE ?");
            params.add(like(action) + "%");
        }
        if (query != null && !query.isBlank()) {
            where.append(" AND (o.summary LIKE ? OR o.target_id = ?)");
            params.add("%" + like(query.strip()) + "%");
            params.add(query.strip());
        }
        params.add(Math.clamp(limit, 1, 200));
        return jdbc.sql(COLUMNS + where + " ORDER BY o.id DESC LIMIT ?").params(params).query(OpsAudit::entry).list();
    }

    /** How much operators did, by Korean calendar day. */
    List<DayCount> activity(int days) {
        LocalDate first = clock.today().minusDays(days - 1L);
        String offset = clock.zone().getRules().getOffset(clock.now()).getId().replace("Z", "+00:00");
        return jdbc.sql("""
                        SELECT DATE(CONVERT_TZ(o.at, '+00:00', ?)) d, u.login_id, o.action, COUNT(*)
                        FROM ops_audit o LEFT JOIN admin_user u ON u.id = o.admin_id
                        WHERE o.at >= ? GROUP BY d, u.login_id, o.action ORDER BY d
                        """).params(offset, Timestamp.from(first.atStartOfDay(clock.zone()).toInstant()))
                .query((r, n) -> new DayCount(r.getDate(1).toLocalDate(), r.getString(2), r.getString(3), r.getLong(4))).list();
    }

    /** Recomputes every hash from the first row, in pages. */
    @Transactional(readOnly = true)
    Verification verify() {
        String previous = "0".repeat(64);
        long checked = 0;
        while (true) {
            List<Entry> page = jdbc.sql(COLUMNS + " WHERE o.id > ? ORDER BY o.id LIMIT 1000").param(checked)
                    .query(OpsAudit::entry).list();
            for (Entry e : page) {
                String expected = hash(previous, e.id(), e.at(), e.adminId(), e.action(), e.targetType(), e.targetId(),
                        e.summary(), e.detail());
                // A missing id is a deleted row, a different hash an edited one.
                if (e.id() != checked + 1 || !e.prevHash().equals(previous) || !e.hash().equals(expected))
                    return new Verification(false, checked, checked + 1, previous);
                previous = e.hash();
                checked++;
            }
            if (page.size() < 1000) break;
        }
        // Deleting rows from the end leaves a valid shorter chain; the head remembers how long it was.
        long expected = jdbc.sql("SELECT last_id FROM ops_audit_head WHERE one = 1").query(Long.class).single();
        return checked == expected ? new Verification(true, checked, null, previous)
                : new Verification(false, checked, checked + 1, previous);
    }

    private static Entry entry(java.sql.ResultSet r, int n) throws java.sql.SQLException {
        return new Entry(r.getLong(1), r.getTimestamp(2).toInstant(), r.getObject(3, Long.class), r.getString(4),
                r.getString(5), r.getString(6), r.getString(7), r.getString(8), r.getString(9), r.getString(10),
                r.getString(11));
    }

    private static String hash(String previous, long id, Instant at, Long adminId, String action, String targetType,
                               String targetId, String summary, String detail) {
        // Unit separators keep "ab" + "c" different from "a" + "bc".
        String text = String.join("\u001f", previous, Long.toString(id), Long.toString(at.toEpochMilli()),
                String.valueOf(adminId), action, targetType, targetId, summary, detail);
        try {
            return HexFormat.of().formatHex(MessageDigest.getInstance("SHA-256").digest(text.getBytes(StandardCharsets.UTF_8)));
        } catch (NoSuchAlgorithmException e) {
            throw new IllegalStateException(e);
        }
    }

    static String like(String text) {
        return text.replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_");
    }
}
