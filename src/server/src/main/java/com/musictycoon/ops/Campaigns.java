package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;
import tools.jackson.databind.json.JsonMapper;

/**
 * One mail or notice to many agencies, now or at a time. Sending first fixes the recipient list, then works through it
 * in batches. The list row is the mail's unique source, so a restart in the middle continues without sending twice.
 */
@Service
class Campaigns implements OpsTasks.Source {
    /** Empty fields do not filter. agencyIds, when given, picks exactly those. */
    record Segment(Integer minLevel, Integer maxLevel, String provider, Integer activeDays, Integer inactiveDays,
                   Boolean ending, List<Long> agencyIds) {}

    record Request(String kind, String title, String body, long currencyAmount, Long itemId, int itemQty, Segment segment,
                   String reason, Instant sendAt) {}

    record Campaign(long id, String kind, String title, String body, long currencyAmount, Long itemId, String itemName,
                    int itemQty, String segment, String reason, String status, Instant sendAt, int targetCount,
                    int sentCount, Integer claimedCount, String author, Instant finishedAt, Instant createdAt) {}

    record Preview(long count, List<String> sample, long totalCurrency) {}

    private static final int BATCH = 500;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final JsonMapper json;
    private final OpsAudit audit;
    private final LiveHub live;
    private final TransactionTemplate tx;

    Campaigns(JdbcClient jdbc, GameClock clock, GameConfig config, JsonMapper json, OpsAudit audit, LiveHub live,
              TransactionTemplate tx) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.json = json;
        this.audit = audit;
        this.live = live;
        this.tx = tx;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(new OpsTasks.Task("우편·공지 발송", Duration.ofSeconds(5), this::sendDue));
    }

    private record Filter(String where, List<Object> params) {}

    private Filter filter(Segment s) {
        StringBuilder where = new StringBuilder(" FROM agency a JOIN user_account u ON u.id = a.user_id WHERE u.status = 'ACTIVE'");
        List<Object> params = new ArrayList<>();
        if (s == null) return new Filter(where.toString(), params);
        if (s.agencyIds() != null && !s.agencyIds().isEmpty()) {
            if (s.agencyIds().size() > 500) throw bad("직접 고르는 기획사는 500곳까지입니다.");
            where.append(" AND a.id IN (").append("?,".repeat(s.agencyIds().size() - 1)).append("?)");
            params.addAll(s.agencyIds());
        }
        if (s.minLevel() != null) {
            where.append(" AND a.level >= ?");
            params.add(s.minLevel());
        }
        if (s.maxLevel() != null) {
            where.append(" AND a.level <= ?");
            params.add(s.maxLevel());
        }
        if (s.provider() != null && !s.provider().isBlank()) {
            where.append(" AND u.provider = ?");
            params.add(s.provider());
        }
        if (s.activeDays() != null) {
            where.append(" AND u.last_login_at >= ?");
            params.add(Timestamp.from(clock.now().minus(Duration.ofDays(s.activeDays()))));
        }
        if (s.inactiveDays() != null) {
            where.append(" AND COALESCE(u.last_login_at, u.created_at) < ?");
            params.add(Timestamp.from(clock.now().minus(Duration.ofDays(s.inactiveDays()))));
        }
        if (s.ending() != null) where.append(s.ending() ? " AND a.true_ending_at IS NOT NULL" : " AND a.true_ending_at IS NULL");
        return new Filter(where.toString(), params);
    }

    Preview preview(Segment segment, long currency) {
        Filter f = filter(segment);
        long count = jdbc.sql("SELECT COUNT(*)" + f.where()).params(f.params()).query(Long.class).single();
        List<String> sample = jdbc.sql("SELECT a.name" + f.where() + " ORDER BY u.last_login_at DESC LIMIT 8").params(f.params())
                .query(String.class).list();
        return new Preview(count, sample, Math.multiplyExact(count, Math.max(0, currency)));
    }

    Campaign create(long adminId, Request r) {
        boolean mail = r.kind().equals("MAIL");
        if (mail && r.currencyAmount() <= 0 && (r.itemId() == null || r.itemQty() <= 0))
            throw bad("우편에는 재화나 아이템이 있어야 합니다. 글만 보내려면 공지를 쓰세요.");
        if (r.itemId() != null && r.itemQty() <= 0) throw bad("아이템 수량을 적어 주세요.");
        if (!mail && (r.currencyAmount() > 0 || r.itemId() != null)) throw bad("공지에는 재화나 아이템을 넣을 수 없습니다.");
        if (r.itemId() != null && jdbc.sql("SELECT COUNT(*) FROM item WHERE id = ?").param(r.itemId()).query(Long.class).single() == 0)
            throw new ApiException(HttpStatus.NOT_FOUND, "ITEM_NOT_FOUND", "아이템을 찾을 수 없습니다.");
        long targets = preview(r.segment(), 0).count();
        if (targets == 0) throw bad("조건에 맞는 기획사가 없습니다.");
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        Instant at = r.sendAt() == null || r.sendAt().isBefore(now) ? now : r.sendAt().truncatedTo(ChronoUnit.SECONDS);
        return tx.execute(s -> {
            KeyHolder key = new GeneratedKeyHolder();
            jdbc.sql("""
                            INSERT INTO ops_campaign (kind, title, body, currency_amount, item_id, item_qty, segment, reason,
                                                      send_at, target_count, author_id)
                            VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                            """)
                    .params(Arrays.asList(r.kind(), r.title().strip(), r.body() == null ? "" : r.body().strip(),
                            r.currencyAmount(), r.itemId(), r.itemId() == null ? 0 : r.itemQty(),
                            json.writeValueAsString(r.segment() == null ? Map.of() : r.segment()), r.reason().strip(),
                            Timestamp.from(at), targets, adminId)).update(key);
            long id = key.getKey().longValue();
            audit.write(adminId, "CAMPAIGN_CREATE", "campaign", id, (mail ? "전체 우편 「" : "공지 「") + r.title().strip() + "」 예상 " + targets + "곳",
                    Map.of("currency", r.currencyAmount(), "itemId", r.itemId() == null ? 0 : r.itemId(), "itemQty", r.itemQty(),
                            "reason", r.reason().strip(), "sendAt", at.toString()));
            return find(id);
        });
    }

    Campaign cancel(long adminId, long id) {
        return tx.execute(s -> {
            if (jdbc.sql("UPDATE ops_campaign SET status = 'CANCELLED', finished_at = ? WHERE id = ? AND status = 'SCHEDULED'")
                    .params(Timestamp.from(clock.now()), id).update() != 1) {
                find(id);
                throw new ApiException(HttpStatus.CONFLICT, "CAMPAIGN_STARTED", "이미 발송을 시작했거나 끝난 건입니다.");
            }
            Campaign c = find(id);
            audit.write(adminId, "CAMPAIGN_CANCEL", "campaign", id, "발송 취소 「" + c.title() + "」", Map.of());
            return c;
        });
    }

    void sendDue() {
        jdbc.sql("SELECT id FROM ops_campaign WHERE status = 'SENDING' OR (status = 'SCHEDULED' AND send_at <= ?) ORDER BY send_at, id")
                .param(Timestamp.from(clock.now())).query(Long.class).list().forEach(this::send);
    }

    private void send(long id) {
        tx.executeWithoutResult(s -> begin(id));
        while (Boolean.TRUE.equals(tx.execute(s -> batch(id)))) {
            live.broadcast("campaign", find(id));
        }
        live.broadcast("campaign", find(id));
    }

    private void begin(long id) {
        if (jdbc.sql("UPDATE ops_campaign SET status = 'SENDING' WHERE id = ? AND status = 'SCHEDULED'").param(id).update() != 1) return;
        String segment = jdbc.sql("SELECT segment FROM ops_campaign WHERE id = ?").param(id).query(String.class).single();
        Filter f = filter(json.readValue(segment, Segment.class));
        List<Object> params = new ArrayList<>();
        params.add(id);
        params.addAll(f.params());
        int targets = jdbc.sql("INSERT INTO ops_campaign_target (campaign_id, agency_id) SELECT ?, a.id" + f.where() + " ORDER BY a.id")
                .params(params).update();
        jdbc.sql("UPDATE ops_campaign SET target_count = ? WHERE id = ?").params(targets, id).update();
    }

    /** Returns true while there is more to send. The rows and their sent marks commit together. */
    private boolean batch(long id) {
        jdbc.sql("SELECT id FROM ops_campaign WHERE id = ? FOR UPDATE").param(id).query(Long.class).single();
        List<Long> rows = jdbc.sql("SELECT id FROM ops_campaign_target WHERE campaign_id = ? AND sent = FALSE ORDER BY id LIMIT " + BATCH)
                .param(id).query(Long.class).list();
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        if (rows.isEmpty()) {
            int done = jdbc.sql("UPDATE ops_campaign SET status = 'DONE', finished_at = ? WHERE id = ? AND status = 'SENDING'")
                    .params(Timestamp.from(now), id).update();
            if (done == 1) {
                Campaign c = find(id);
                audit.write(null, "CAMPAIGN_DONE", "campaign", id, "발송 완료 「" + c.title() + "」 " + c.sentCount() + "곳", Map.of());
            }
            return false;
        }
        long first = rows.get(0);
        long last = rows.get(rows.size() - 1);
        Timestamp expires = Timestamp.from(now.plus(config.getInt("mail.expire.days"), ChronoUnit.DAYS));
        jdbc.sql("""
                        INSERT INTO mail (agency_id, type, title, currency_amount, item_id, item_qty, source_type, source_id, created_at, expires_at)
                        SELECT t.agency_id, 'REWARD', c.title, c.currency_amount, c.item_id, c.item_qty, 'ops_campaign_target', t.id, ?, ?
                        FROM ops_campaign_target t JOIN ops_campaign c ON c.id = t.campaign_id
                        WHERE t.campaign_id = ? AND t.id BETWEEN ? AND ? AND t.sent = FALSE AND c.kind = 'MAIL'
                        """).params(Timestamp.from(now), expires, id, first, last).update();
        jdbc.sql("""
                        INSERT INTO notification (agency_id, type, message, link_target, created_at)
                        SELECT t.agency_id, 'NOTICE', IF(c.body = '', c.title, CONCAT(c.title, '. ', c.body)), NULL, ?
                        FROM ops_campaign_target t JOIN ops_campaign c ON c.id = t.campaign_id
                        WHERE t.campaign_id = ? AND t.id BETWEEN ? AND ? AND t.sent = FALSE AND c.kind = 'NOTICE'
                        """).params(Timestamp.from(now), id, first, last).update();
        int sent = jdbc.sql("UPDATE ops_campaign_target SET sent = TRUE WHERE campaign_id = ? AND id BETWEEN ? AND ? AND sent = FALSE")
                .params(id, first, last).update();
        jdbc.sql("UPDATE ops_campaign SET sent_count = sent_count + ? WHERE id = ?").params(sent, id).update();
        return true;
    }

    private static final String COLUMNS = """
            SELECT c.id, c.kind, c.title, c.body, c.currency_amount, c.item_id, i.name, c.item_qty, c.segment, c.reason,
                   c.status, c.send_at, c.target_count, c.sent_count, u.login_id, c.finished_at, c.created_at,
                   IF(c.kind = 'MAIL', (SELECT COUNT(*) FROM ops_campaign_target t
                       JOIN mail m ON m.source_type = 'ops_campaign_target' AND m.source_id = t.id
                       WHERE t.campaign_id = c.id AND m.claimed_at IS NOT NULL), NULL)
            FROM ops_campaign c JOIN admin_user u ON u.id = c.author_id LEFT JOIN item i ON i.id = c.item_id
            """;

    List<Campaign> list() {
        return jdbc.sql(COLUMNS + " ORDER BY c.id DESC LIMIT 50").query(Campaigns::row).list();
    }

    Campaign find(long id) {
        return jdbc.sql(COLUMNS + " WHERE c.id = ?").param(id).query(Campaigns::row).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "CAMPAIGN_NOT_FOUND", "발송 건을 찾을 수 없습니다."));
    }

    private static Campaign row(java.sql.ResultSet r, int n) throws java.sql.SQLException {
        return new Campaign(r.getLong(1), r.getString(2), r.getString(3), r.getString(4), r.getLong(5),
                r.getObject(6, Long.class), r.getString(7), r.getInt(8), r.getString(9), r.getString(10), r.getString(11),
                r.getTimestamp(12).toInstant(), r.getInt(13), r.getInt(14), r.getObject(18, Integer.class), r.getString(15),
                Alerts.instant(r.getTimestamp(16)), r.getTimestamp(17).toInstant());
    }

    private static ApiException bad(String message) {
        return new ApiException(HttpStatus.BAD_REQUEST, "CAMPAIGN_INVALID", message);
    }
}
