package com.musictycoon.admin;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.ItemNames;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.mail.MailService;
import com.musictycoon.ops.OpsAudit;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * User search, grant (by mail), revoke (at once) and sanctions for operators (FR-015, SCR-101 · 102).
 * Every money action writes admin_audit_log with its reason and the balance before and after.
 */
@Service
class AdminUserService {
    record UserRow(long userId, String provider, String status, Instant createdAt, Instant lastLoginAt, Long agencyId,
                   String agencyName, Integer level, Long currency) {}

    record Detail(UserRow user, int artists, int releases, int unlockedSongs, Instant trueEndingAt, long unclaimedMail,
                  List<Ledger> ledger, List<Sanction> sanctions, List<Audit> audits, List<Holding> items) {}

    record Holding(long itemId, String code, String name, int quantity) {}

    record Ledger(long id, long delta, long balanceAfter, String reason, String refType, Long refId, Instant at) {}

    record Sanction(long id, String kind, String reason, Instant startsAt, Instant endsAt, String adminLoginId,
                    Instant createdAt) {}

    /** Item actions carry itemName and itemQty; before and after are then the item quantity, not currency. */
    record Audit(long id, String action, long currencyDelta, String itemName, int itemQty, String reason,
                 long beforeValue, long afterValue, String adminLoginId, Instant createdAt) {}

    private static final Map<String, String> SANCTION_NAMES = Map.of("WARNING", "경고", "SUSPEND", "기간 정지", "BAN", "영구 정지", "LIFT", "정지 해제");
    private static final String USER_COLUMNS = """
            SELECT u.id, u.provider, u.status, u.created_at, u.last_login_at, a.id, a.name, a.level, a.currency
            FROM user_account u LEFT JOIN agency a ON a.user_id = u.id
            """;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final WalletService wallet;
    private final MailService mail;
    private final MailQuery mailbox;
    private final GameConfig config;
    private final OpsAudit chain;

    AdminUserService(JdbcClient jdbc, GameClock clock, WalletService wallet, MailService mail,
                     MailQuery mailbox, GameConfig config, OpsAudit chain) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.wallet = wallet;
        this.mail = mail;
        this.mailbox = mailbox;
        this.config = config;
        this.chain = chain;
    }

    /** A number finds that user id; text finds agency names containing it. Blank lists the newest 50. */
    List<UserRow> search(String query) {
        String q = query == null ? "" : query.trim();
        if (q.isEmpty())
            return jdbc.sql(USER_COLUMNS + " ORDER BY u.id DESC LIMIT 50").query(this::userRow).list();
        if (q.chars().allMatch(Character::isDigit) && q.length() < 18)
            return jdbc.sql(USER_COLUMNS + " WHERE u.id = ? OR a.id = ? ORDER BY u.id DESC LIMIT 50")
                    .params(Long.parseLong(q), Long.parseLong(q)).query(this::userRow).list();
        String like = "%" + q.replace("\\", "\\\\").replace("%", "\\%").replace("_", "\\_") + "%";
        return jdbc.sql(USER_COLUMNS + " WHERE a.name LIKE ? ORDER BY u.id DESC LIMIT 50")
                .param(like).query(this::userRow).list();
    }

    Detail detail(long userId) {
        UserRow user = user(userId);
        Long agency = user.agencyId();
        if (agency == null)
            return new Detail(user, 0, 0, 0, null, 0, List.of(), sanctions(userId), List.of(), List.of());
        return new Detail(user,
                count("SELECT COUNT(*) FROM artist WHERE owner_agency_id = ? AND status <> 'DISCARDED'", agency),
                count("SELECT COUNT(*) FROM `release` WHERE agency_id = ?", agency),
                count("SELECT COUNT(*) FROM unlocked_song WHERE agency_id = ?", agency),
                jdbc.sql("SELECT true_ending_at FROM agency WHERE id = ?").param(agency)
                        .query((rs, n) -> instant(rs.getTimestamp(1))).list().get(0),
                mailbox.countUnclaimed(agency),
                jdbc.sql("""
                                SELECT id, delta, balance_after, reason, ref_type, ref_id, created_at FROM currency_ledger
                                WHERE agency_id = ? ORDER BY id DESC LIMIT 30
                                """)
                        .param(agency)
                        .query((rs, n) -> new Ledger(rs.getLong(1), rs.getLong(2), rs.getLong(3), rs.getString(4),
                                rs.getString(5), rs.getObject(6, Long.class), instant(rs.getTimestamp(7))))
                        .list(),
                sanctions(userId),
                jdbc.sql(AUDIT_COLUMNS + " WHERE l.target_agency_id = ? ORDER BY l.id DESC LIMIT 30")
                        .param(agency)
                        .query(this::auditRow)
                        .list(),
                jdbc.sql("""
                                SELECT i.id, i.code, i.name, v.quantity FROM item_inventory v JOIN item i ON i.id = v.item_id
                                WHERE v.agency_id = ? AND v.quantity > 0 ORDER BY i.id
                                """)
                        .param(agency)
                        .query((rs, n) -> new Holding(rs.getLong(1), rs.getString(2),
                                ItemNames.display(rs.getString(2), rs.getString(3)), rs.getInt(4)))
                        .list());
    }

    /** Sends the money as a mail the player claims (FR-007). The audit's after value is what the claim will give. */
    @Transactional
    Audit grant(long adminId, long userId, long amount, String reason) {
        long agency = lockAgencyOf(userId);
        long before = wallet.balance(agency);
        if (amount > Long.MAX_VALUE - before)
            throw new ApiException(HttpStatus.CONFLICT, "MAIL_OVERFLOW", "지급 후 재화가 보유 한도를 초과합니다.");
        long auditId = audit(adminId, agency, "GRANT", amount, reason, before, before + amount);
        mail.send(agency, MailService.MailType.ADMIN_GRANT, amount, "admin_audit_log", auditId);
        return chained(adminId, userId, audit(auditId));
    }

    /** Takes the money at once; refuses (409) when the balance is short. */
    @Transactional
    Audit revoke(long adminId, long userId, long amount, String reason) {
        long agency = lockAgencyOf(userId);
        long before = wallet.balance(agency);
        if (before < amount)
            throw new ApiException(HttpStatus.CONFLICT, "INSUFFICIENT_CURRENCY", "보유 재화(" + before + ")보다 많이 회수할 수 없습니다.");
        long auditId = audit(adminId, agency, "REVOKE", -amount, reason, before, before - amount);
        wallet.spend(agency, amount, "ADMIN_REVOKE", new WalletService.Ref("admin_audit_log", auditId));
        return chained(adminId, userId, audit(auditId));
    }

    /** WARNING keeps the status; SUSPEND for some days, BAN for good, LIFT back to ACTIVE (D-53). */
    @Transactional
    Sanction sanction(long adminId, long userId, String kind, String reason, Integer days) {
        user(userId);
        Instant now = clock.now();
        Instant ends = null;
        String status = switch (kind) {
            case "WARNING" -> null;
            case "SUSPEND" -> {
                if (days == null || days < 1 || days > 3650)
                    throw new ApiException(HttpStatus.BAD_REQUEST, "DAYS_INVALID", "정지 기간은 1~3650일입니다.");
                ends = now.plus(Duration.ofDays(days));
                yield "SUSPENDED";
            }
            case "BAN" -> "BANNED";
            case "LIFT" -> "ACTIVE";
            default -> throw new ApiException(HttpStatus.BAD_REQUEST, "KIND_INVALID", "제재 종류가 올바르지 않습니다.");
        };
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO account_sanction (user_id, admin_id, kind, reason, starts_at, ends_at)
                        VALUES (?, ?, ?, ?, ?, ?)
                        """)
                .params(userId, adminId, kind, reason.trim(), Timestamp.from(now), ends == null ? null : Timestamp.from(ends))
                .update(keys);
        if (status != null)
            jdbc.sql("UPDATE user_account SET status = ? WHERE id = ?").params(status, userId).update();
        long id = keys.getKey().longValue();
        Sanction saved = sanctions(userId).stream().filter(s -> s.id() == id).findFirst().orElseThrow();
        chain.write(adminId, "SANCTION_" + kind, "user", userId, "유저 " + userId + " " + SANCTION_NAMES.get(kind) + " · " + saved.reason(),
                Map.of("sanctionId", id, "reason", saved.reason(), "endsAt", String.valueOf(saved.endsAt())));
        return saved;
    }

    private long audit(long adminId, long agency, String action, long delta, String reason, long before, long after) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO admin_audit_log (admin_id, target_agency_id, action, currency_delta, reason, before_value, after_value)
                        VALUES (?, ?, ?, ?, ?, ?, ?)
                        """)
                .params(adminId, agency, action, delta, reason.trim(), before, after)
                .update(keys);
        return keys.getKey().longValue();
    }

    /** The per-user log above answers "what happened to this player"; the chain proves nobody edited it later. */
    private Audit chained(long adminId, long userId, Audit a) {
        String what = a.itemName() == null ? "재화 " + Math.abs(a.currencyDelta()) : a.itemName() + " " + a.itemQty() + "개";
        chain.write(adminId, a.action(), "user", userId, "유저 " + userId + " " + (a.action().equals("GRANT") ? "지급 " : "회수 ") + what
                        + " · " + a.reason(),
                Map.of("logId", a.id(), "before", a.beforeValue(), "after", a.afterValue(), "reason", a.reason()));
        return a;
    }

    private Audit audit(long id) {
        return jdbc.sql(AUDIT_COLUMNS + " WHERE l.id = ?").param(id).query(this::auditRow).single();
    }

    private static final String AUDIT_COLUMNS = """
            SELECT l.id, l.action, l.currency_delta, i.name, l.item_qty, l.reason, l.before_value, l.after_value,
                   au.login_id, l.created_at, i.code
            FROM admin_audit_log l JOIN admin_user au ON au.id = l.admin_id LEFT JOIN item i ON i.id = l.item_id
            """;

    private Audit auditRow(java.sql.ResultSet rs, int n) throws java.sql.SQLException {
        return new Audit(rs.getLong(1), rs.getString(2), rs.getLong(3), ItemNames.display(rs.getString(11), rs.getString(4)),
                rs.getInt(5), rs.getString(6), rs.getLong(7), rs.getLong(8), rs.getString(9), instant(rs.getTimestamp(10)));
    }

    // ---------- items (D-44: for now items exist only to be granted and revoked by operators) ----------

    /** Item and currency mail use the same clock and configured lifetime, fixed at the time of the grant. */
    @Transactional
    Audit grantItem(long adminId, long userId, long itemId, int qty, String reason) {
        long agency = lockAgencyOf(userId);
        String name = itemName(itemId);
        int before = quantity(agency, itemId);
        long auditId = itemAudit(adminId, agency, "GRANT", itemId, qty, reason, before, (long) before + qty);
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        jdbc.sql("""
                        INSERT INTO mail (agency_id, type, title, item_id, item_qty, source_type, source_id, created_at, expires_at)
                        VALUES (?, 'ADMIN_GRANT', ?, ?, ?, 'admin_audit_log', ?, ?, ?)
                        """)
                .params(agency, "운영자 지급 · " + name, itemId, qty, auditId, Timestamp.from(now),
                        Timestamp.from(now.plus(config.getInt("mail.expire.days"), ChronoUnit.DAYS)))
                .update();
        return chained(adminId, userId, audit(auditId));
    }

    /** Takes items at once; refuses (409) when the player holds fewer. */
    @Transactional
    Audit revokeItem(long adminId, long userId, long itemId, int qty, String reason) {
        long agency = lockAgencyOf(userId);
        itemName(itemId);
        int before = quantity(agency, itemId);
        int changed = jdbc.sql("""
                        UPDATE item_inventory SET quantity = quantity - ? WHERE agency_id = ? AND item_id = ? AND quantity >= ?
                        """).params(qty, agency, itemId, qty).update();
        if (changed == 0)
            throw new ApiException(HttpStatus.CONFLICT, "INSUFFICIENT_ITEM", "보유 수량(" + before + ")보다 많이 회수할 수 없습니다.");
        return chained(adminId, userId, audit(itemAudit(adminId, agency, "REVOKE", itemId, qty, reason, before, before - qty)));
    }

    private long itemAudit(long adminId, long agency, String action, long itemId, int qty, String reason, long before,
                           long after) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO admin_audit_log (admin_id, target_agency_id, action, currency_delta, item_id, item_qty,
                                                     reason, before_value, after_value)
                        VALUES (?, ?, ?, 0, ?, ?, ?, ?, ?)
                        """)
                .params(adminId, agency, action, itemId, qty, reason.trim(), before, after)
                .update(keys);
        return keys.getKey().longValue();
    }

    private int quantity(long agency, long itemId) {
        return jdbc.sql("SELECT quantity FROM item_inventory WHERE agency_id = ? AND item_id = ?")
                .params(agency, itemId).query(Integer.class).optional().orElse(0);
    }

    private String itemName(long itemId) {
        return jdbc.sql("SELECT code, name FROM item WHERE id = ?").param(itemId)
                .query((rs, n) -> ItemNames.display(rs.getString(1), rs.getString(2))).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "ITEM_NOT_FOUND", "아이템을 찾을 수 없습니다."));
    }

    private List<Sanction> sanctions(long userId) {
        return jdbc.sql("""
                        SELECT s.id, s.kind, s.reason, s.starts_at, s.ends_at, au.login_id, s.created_at
                        FROM account_sanction s JOIN admin_user au ON au.id = s.admin_id
                        WHERE s.user_id = ? ORDER BY s.id DESC
                        """)
                .param(userId)
                .query((rs, n) -> new Sanction(rs.getLong(1), rs.getString(2), rs.getString(3), instant(rs.getTimestamp(4)),
                        instant(rs.getTimestamp(5)), rs.getString(6), instant(rs.getTimestamp(7))))
                .list();
    }

    private UserRow user(long userId) {
        return jdbc.sql(USER_COLUMNS + " WHERE u.id = ?").param(userId).query(this::userRow).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "USER_NOT_FOUND", "유저를 찾을 수 없습니다."));
    }

    // Match mail claims: lock the agency before reading balances or touching inventory and audit rows.
    private long lockAgencyOf(long userId) {
        return jdbc.sql("SELECT id FROM agency WHERE user_id = ? FOR UPDATE").param(userId).query(Long.class)
                .optional().orElseThrow(() -> {
                    user(userId); // Keep USER_NOT_FOUND distinct from NO_AGENCY.
                    return new ApiException(HttpStatus.CONFLICT, "NO_AGENCY", "기획사를 만들지 않은 유저입니다.");
                });
    }

    private int count(String sql, long id) {
        return jdbc.sql(sql).param(id).query(Long.class).single().intValue();
    }

    private UserRow userRow(java.sql.ResultSet rs, int n) throws java.sql.SQLException {
        return new UserRow(rs.getLong(1), rs.getString(2), rs.getString(3), instant(rs.getTimestamp(4)),
                instant(rs.getTimestamp(5)), rs.getObject(6, Long.class), rs.getString(7), rs.getObject(8, Integer.class),
                rs.getObject(9, Long.class));
    }

    private static Instant instant(Timestamp value) {
        return value == null ? null : value.toInstant();
    }
}
