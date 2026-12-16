package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.support.TransactionTemplate;

/**
 * DRAFT → REVIEW → SCHEDULED → APPLIED (or REJECTED / CANCELLED / FAILED), and APPLIED → ROLLED_BACK.
 *
 * <p>All values of a patch change in one transaction, and only when each still has the value the author saw. The
 * author cannot approve their own patch unless they are an ADMIN who writes why; that is recorded as a solo approval.
 */
@Service
class BalancePatches implements OpsTasks.Source {
    record Change(String target, String oldValue, String newValue) {}

    record Patch(long id, String title, String note, String status, String author, long authorId, String reviewer,
                 String reviewNote, Instant reviewedAt, Instant applyAt, Instant appliedAt, Long rollbackOf, String failure,
                 Instant createdAt, List<Change> changes, String forecast) {}

    record Draft(String title, String note, List<Change> changes) {}

    /** The same numbers for equal spans before and after the patch. */
    record Window(long activeAgencies, long releases, double averageScore, double averageRevenue, long unlocks, long issued,
                  long spent, long trainings, long gigs) {}

    record Impact(Instant appliedAt, double hours, Window before, Window after) {}

    private static final String COLUMNS = """
            SELECT p.id, p.title, p.note, p.status, a.login_id, p.author_id, r.login_id, p.review_note, p.reviewed_at,
                   p.apply_at, p.applied_at, p.rollback_of, p.failure, p.created_at, p.forecast
            FROM balance_patch p JOIN admin_user a ON a.id = p.author_id LEFT JOIN admin_user r ON r.id = p.reviewer_id
            """;

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final BalanceCatalog catalog;
    private final OpsAudit audit;
    private final LiveHub live;
    private final TransactionTemplate tx;

    BalancePatches(JdbcClient jdbc, GameClock clock, BalanceCatalog catalog, OpsAudit audit, LiveHub live,
                   TransactionTemplate tx) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.catalog = catalog;
        this.audit = audit;
        this.live = live;
        this.tx = tx;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        return List.of(new OpsTasks.Task("예약 밸런스 패치", Duration.ofSeconds(5), this::applyDue));
    }

    List<Patch> list() {
        List<Patch> patches = jdbc.sql(COLUMNS + " ORDER BY p.id DESC LIMIT 100")
                .query((r, n) -> patch(r, List.of(), false)).list();
        if (patches.isEmpty()) return patches;
        Map<Long, List<Change>> changes = new LinkedHashMap<>();
        jdbc.sql("SELECT patch_id, target, old_value, new_value FROM balance_patch_change WHERE patch_id IN (:ids) ORDER BY target")
                .param("ids", patches.stream().map(Patch::id).toList())
                .query(r -> {
                    changes.computeIfAbsent(r.getLong(1), k -> new ArrayList<>())
                            .add(new Change(r.getString(2), r.getString(3), r.getString(4)));
                });
        return patches.stream().map(p -> new Patch(p.id(), p.title(), p.note(), p.status(), p.author(), p.authorId(),
                p.reviewer(), p.reviewNote(), p.reviewedAt(), p.applyAt(), p.appliedAt(), p.rollbackOf(), p.failure(),
                p.createdAt(), changes.getOrDefault(p.id(), List.of()), null)).toList();
    }

    Patch find(long id) {
        List<Change> changes = jdbc.sql("SELECT target, old_value, new_value FROM balance_patch_change WHERE patch_id = ? ORDER BY target")
                .param(id).query((r, n) -> new Change(r.getString(1), r.getString(2), r.getString(3))).list();
        return jdbc.sql(COLUMNS + " WHERE p.id = ?").param(id).query((r, n) -> patch(r, changes, true)).optional()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "PATCH_NOT_FOUND", "밸런스 패치를 찾을 수 없습니다."));
    }

    Patch create(long adminId, Draft draft) {
        return tx.execute(s -> {
            List<Change> changes = check(draft.changes());
            KeyHolder key = new GeneratedKeyHolder();
            jdbc.sql("INSERT INTO balance_patch (title, note, author_id) VALUES (?, ?, ?)")
                    .params(draft.title().strip(), note(draft), adminId).update(key);
            long id = key.getKey().longValue();
            insert(id, changes);
            audit.write(adminId, "PATCH_CREATE", "patch", id, "밸런스 패치 초안 「" + draft.title().strip() + "」", detail(changes));
            return find(id);
        });
    }

    /** Only the author edits, and only before review. Old values are read again from the game. */
    Patch edit(long adminId, long id, Draft draft) {
        return tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "DRAFT", "REJECTED");
            onlyAuthor(patch, adminId);
            List<Change> changes = check(draft.changes());
            jdbc.sql("UPDATE balance_patch SET title = ?, note = ?, status = 'DRAFT', forecast = NULL WHERE id = ?")
                    .params(draft.title().strip(), note(draft), id).update();
            jdbc.sql("DELETE FROM balance_patch_change WHERE patch_id = ?").param(id).update();
            insert(id, changes);
            audit.write(adminId, "PATCH_EDIT", "patch", id, "밸런스 패치 수정 「" + draft.title().strip() + "」", detail(changes));
            return find(id);
        });
    }

    /** @param forecast the simulation the author looked at, kept as evidence for the reviewer */
    Patch submit(long adminId, long id, String forecast) {
        return tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "DRAFT");
            onlyAuthor(patch, adminId);
            jdbc.sql("UPDATE balance_patch SET status = 'REVIEW', forecast = ? WHERE id = ?")
                    .params(Arrays.asList(forecast, id)).update();
            audit.write(adminId, "PATCH_SUBMIT", "patch", id, "검토 요청 「" + patch.title() + "」", Map.of());
            return find(id);
        });
    }

    /** @param applyAt null applies it right away */
    Patch approve(long adminId, boolean admin, long id, String note, Instant applyAt) {
        Patch approved = tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "REVIEW");
            boolean solo = patch.authorId() == adminId;
            String reason = note == null ? "" : note.strip();
            if (solo && !admin) throw conflict("PATCH_SELF_REVIEW", "자기가 쓴 패치는 다른 운영자가 승인해야 합니다.");
            if (solo && reason.length() < 5) throw conflict("PATCH_SOLO_REASON", "혼자 승인하려면 사유를 5자 이상 적어 주세요.");
            Instant now = clock.now();
            if (applyAt != null && !applyAt.isAfter(now))
                throw new ApiException(HttpStatus.BAD_REQUEST, "APPLY_AT_PAST", "예약 시각은 지금보다 뒤여야 합니다.");
            jdbc.sql("UPDATE balance_patch SET status = 'SCHEDULED', reviewer_id = ?, review_note = ?, reviewed_at = ?, apply_at = ? WHERE id = ?")
                    .params(Arrays.asList(adminId, reason, Timestamp.from(now),
                            applyAt == null ? null : Timestamp.from(applyAt.truncatedTo(ChronoUnit.SECONDS)), id)).update();
            audit.write(adminId, solo ? "PATCH_APPROVE_SOLO" : "PATCH_APPROVE", "patch", id,
                    (solo ? "단독 승인" : "승인") + " 「" + patch.title() + "」",
                    Map.of("note", reason, "applyAt", applyAt == null ? "now" : applyAt.toString()));
            return find(id);
        });
        return applyAt == null ? apply(adminId, id) : approved;
    }

    Patch reject(long adminId, long id, String note) {
        return tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "REVIEW");
            jdbc.sql("UPDATE balance_patch SET status = 'REJECTED', reviewer_id = ?, review_note = ?, reviewed_at = ? WHERE id = ?")
                    .params(adminId, note.strip(), Timestamp.from(clock.now()), id).update();
            audit.write(adminId, "PATCH_REJECT", "patch", id, "반려 「" + patch.title() + "」", Map.of("note", note.strip()));
            return find(id);
        });
    }

    Patch cancel(long adminId, long id) {
        return tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "DRAFT", "REVIEW", "REJECTED", "SCHEDULED", "FAILED");
            jdbc.sql("UPDATE balance_patch SET status = 'CANCELLED' WHERE id = ?").param(id).update();
            audit.write(adminId, "PATCH_CANCEL", "patch", id, "취소 「" + patch.title() + "」", Map.of());
            return find(id);
        });
    }

    void applyDue() {
        jdbc.sql("SELECT id FROM balance_patch WHERE status = 'SCHEDULED' AND (apply_at IS NULL OR apply_at <= ?) ORDER BY apply_at, id")
                .param(Timestamp.from(clock.now())).query(Long.class).list().forEach(id -> apply(null, id));
    }

    /** Changes every value together. A value that moved since the draft stops the whole patch and marks it FAILED. */
    private Patch apply(Long adminId, long id) {
        String failure = tx.execute(s -> {
            Patch patch = lock(id);
            if (!patch.status().equals("SCHEDULED")) return null;
            for (Change c : patch.changes()) {
                if (catalog.replace(c.target(), c.oldValue(), c.newValue())) continue;
                s.setRollbackOnly();
                return c.target() + " 값이 초안을 쓸 때(" + c.oldValue() + ")와 달라 적용하지 않았습니다.";
            }
            // Two patches can each be fine alone and still not fit together, so look at the result once more.
            Map<String, String> result = new LinkedHashMap<>();
            catalog.values().forEach(v -> result.put(v.spec().target(), v.value()));
            String broken = BalanceCatalog.conflict(result);
            if (broken != null) {
                s.setRollbackOnly();
                return broken;
            }
            jdbc.sql("UPDATE balance_patch SET status = 'APPLIED', applied_at = ?, applied_by = ? WHERE id = ?")
                    .params(Arrays.asList(Timestamp.from(clock.now().truncatedTo(ChronoUnit.SECONDS)), adminId, id)).update();
            if (patch.rollbackOf() != null)
                jdbc.sql("UPDATE balance_patch SET status = 'ROLLED_BACK' WHERE id = ?").param(patch.rollbackOf()).update();
            audit.write(adminId, "PATCH_APPLY", "patch", id, "적용 「" + patch.title() + "」", detail(patch.changes()));
            return null;
        });
        if (failure != null)
            tx.executeWithoutResult(s -> {
                jdbc.sql("UPDATE balance_patch SET status = 'FAILED', failure = ? WHERE id = ?").params(failure, id).update();
                audit.write(adminId, "PATCH_FAIL", "patch", id, "적용 실패: " + failure, Map.of());
            });
        Patch patch = find(id);
        live.broadcast("patch", Map.of("id", id, "title", patch.title(), "status", patch.status()));
        return patch;
    }

    /** Puts the old values back as a new applied patch. Fails when a later patch changed the same value. */
    Patch rollback(long adminId, long id, String reason) {
        long created = tx.execute(s -> {
            Patch patch = lock(id);
            require(patch, "APPLIED");
            String title = "롤백 · " + patch.title();
            KeyHolder key = new GeneratedKeyHolder();
            jdbc.sql("""
                            INSERT INTO balance_patch (title, note, status, author_id, reviewer_id, review_note, reviewed_at, rollback_of)
                            VALUES (?, ?, 'SCHEDULED', ?, ?, '긴급 롤백', ?, ?)
                            """)
                    .params(title.length() > 120 ? title.substring(0, 120) : title, reason.strip(), adminId, adminId,
                            Timestamp.from(clock.now()), id).update(key);
            long reverse = key.getKey().longValue();
            insert(reverse, patch.changes().stream().map(c -> new Change(c.target(), c.newValue(), c.oldValue())).toList());
            audit.write(adminId, "PATCH_ROLLBACK", "patch", id, "롤백 「" + patch.title() + "」", Map.of("reason", reason.strip()));
            return reverse;
        });
        return apply(adminId, created);
    }

    /** Compares the time since the patch (at most {@code hours}) with the same length just before it. */
    Impact impact(long id, int hours) {
        Patch patch = find(id);
        if (patch.appliedAt() == null) throw conflict("PATCH_NOT_APPLIED", "아직 적용하지 않은 패치입니다.");
        Instant from = patch.appliedAt();
        Instant limit = from.plus(Math.clamp(hours, 1, 24 * 14), ChronoUnit.HOURS);
        Instant to = limit.isAfter(clock.now()) ? clock.now() : limit;
        Duration span = Duration.between(from, to);
        return new Impact(from, Telemetry.round(span.toSeconds() / 3600.0), window(from.minus(span), from), window(from, to));
    }

    private Window window(Instant from, Instant to) {
        Timestamp a = Timestamp.from(from);
        Timestamp b = Timestamp.from(to);
        double[] releases = jdbc.sql("""
                        SELECT COUNT(*), COALESCE(AVG(score), 0), COALESCE(AVG(revenue), 0) FROM `release`
                        WHERE released_at >= ? AND released_at < ?
                        """).params(a, b).query((r, n) -> new double[] {r.getDouble(1), r.getDouble(2), r.getDouble(3)}).single();
        long[] money = jdbc.sql("""
                        SELECT COUNT(DISTINCT agency_id), COALESCE(SUM(GREATEST(delta, 0)), 0), COALESCE(SUM(GREATEST(-delta, 0)), 0)
                        FROM currency_ledger WHERE created_at >= ? AND created_at < ?
                        """).params(a, b).query((r, n) -> new long[] {r.getLong(1), r.getLong(2), r.getLong(3)}).single();
        return new Window(money[0], (long) releases[0], Telemetry.round(releases[1]), Telemetry.round(releases[2]),
                count("SELECT COUNT(*) FROM unlocked_song WHERE unlocked_at >= ? AND unlocked_at < ?", a, b), money[1], money[2],
                count("SELECT COUNT(*) FROM training WHERE started_at >= ? AND started_at < ?", a, b),
                count("SELECT COUNT(*) FROM gig_assignment WHERE started_at >= ? AND started_at < ?", a, b));
    }

    private long count(String sql, Object... params) {
        return jdbc.sql(sql).params(List.of(params)).query(Long.class).single();
    }

    private List<Change> check(List<Change> requested) {
        if (requested == null || requested.isEmpty()) throw bad("PATCH_EMPTY", "바꿀 값이 없습니다.");
        Map<String, BalanceCatalog.Value> current = new LinkedHashMap<>();
        Map<String, String> result = new LinkedHashMap<>();
        catalog.values().forEach(v -> {
            current.put(v.spec().target(), v);
            result.put(v.spec().target(), v.value());
        });
        Map<String, Change> changes = new LinkedHashMap<>();
        for (Change c : requested) {
            BalanceCatalog.Value value = c.target() == null ? null : current.get(c.target());
            if (value == null || c.newValue() == null) throw bad("PATCH_TARGET_UNKNOWN", "바꿀 수 없는 항목입니다: " + c.target());
            String next = c.newValue().replace(" ", "");
            if (next.equals(value.value())) continue;
            String problem = BalanceCatalog.problem(value.spec(), next);
            if (problem != null) throw bad("PATCH_VALUE_INVALID", problem);
            changes.put(c.target(), new Change(c.target(), value.value(), next));
            result.put(c.target(), next);
        }
        if (changes.isEmpty()) throw bad("PATCH_EMPTY", "지금 값과 달라진 항목이 없습니다.");
        String conflict = BalanceCatalog.conflict(result);
        if (conflict != null) throw bad("PATCH_VALUE_INVALID", conflict);
        return List.copyOf(changes.values());
    }

    private void insert(long id, List<Change> changes) {
        for (Change c : changes)
            jdbc.sql("INSERT INTO balance_patch_change (patch_id, target, old_value, new_value) VALUES (?, ?, ?, ?)")
                    .params(id, c.target(), c.oldValue(), c.newValue()).update();
    }

    private Patch lock(long id) {
        jdbc.sql("SELECT id FROM balance_patch WHERE id = ? FOR UPDATE").param(id).query(Long.class).optional();
        return find(id);
    }

    private static void onlyAuthor(Patch patch, long adminId) {
        if (patch.authorId() != adminId) throw conflict("PATCH_NOT_AUTHOR", "초안을 쓴 운영자만 할 수 있습니다.");
    }

    private static void require(Patch patch, String... statuses) {
        if (!List.of(statuses).contains(patch.status()))
            throw conflict("PATCH_STATUS", "다른 운영자가 먼저 처리했습니다. 새로고침해 주세요.");
    }

    private static String note(Draft draft) {
        return draft.note() == null ? "" : draft.note().strip();
    }

    private static Map<String, Object> detail(List<Change> changes) {
        Map<String, Object> detail = new LinkedHashMap<>();
        changes.forEach(c -> detail.put(c.target(), c.oldValue() + " → " + c.newValue()));
        return detail;
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }

    private static ApiException bad(String code, String message) {
        return new ApiException(HttpStatus.BAD_REQUEST, code, message);
    }

    private static Patch patch(java.sql.ResultSet r, List<Change> changes, boolean forecast) throws java.sql.SQLException {
        return new Patch(r.getLong(1), r.getString(2), r.getString(3), r.getString(4), r.getString(5), r.getLong(6),
                r.getString(7), r.getString(8), Alerts.instant(r.getTimestamp(9)), Alerts.instant(r.getTimestamp(10)),
                Alerts.instant(r.getTimestamp(11)), r.getObject(12, Long.class), r.getString(13),
                Alerts.instant(r.getTimestamp(14)), changes, forecast ? r.getString(15) : null);
    }
}
