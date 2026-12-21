package com.musictycoon.wallet;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;

import com.musictycoon.common.time.GameClock;
import com.musictycoon.wallet.StarterContract.State;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * Online founding contract v1. No device clock, reported earnings or requested balance.
 * All callers serialize on agency, including the grouped returning-guest login.
 */
@Service
@Transactional
public class IdleSettlement {
    private static final Logger log = LoggerFactory.getLogger(IdleSettlement.class);
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final boolean enroll;

    public IdleSettlement(JdbcClient jdbc, GameClock clock, @Value("${game.idle.enroll:true}") boolean enroll) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.enroll = enroll;
    }

    /** A known rollback can be isolated to the affected guest without replaying an uncertain commit. */
    public static final class InvalidContract extends IllegalStateException {
        InvalidContract() { super("Check idle contract owner and ledger"); }
    }

    private record Account(long id, long balance, boolean guided) {}
    private record Contract(long id, long artist, Instant through, boolean working, State state, Long posted,
                            Timestamp resumesAt) {
        int pausedTicks(int ticks) {
            if (working) return 0;
            if (resumesAt == null) return ticks;
            long seconds = resumesAt.toInstant().getEpochSecond() - through.getEpochSecond();
            return Math.clamp(seconds / 30, 0, ticks);
        }
    }

    public void settle(long agencyId) {
        settleLocked(jdbc.sql("""
                        SELECT id, currency, tutorial_done_at IS NULL AND tutorial_skipped_at IS NULL
                        FROM agency WHERE id = ? FOR UPDATE
                        """).param(agencyId).query((r, n) -> new Account(r.getLong(1), r.getLong(2), r.getBoolean(3))).list());
    }

    public void login(List<Long> userIds) {
        if (userIds.isEmpty()) return;
        settleLocked(jdbc.sql("""
                        SELECT id, currency, tutorial_done_at IS NULL AND tutorial_skipped_at IS NULL
                        FROM agency WHERE user_id IN (:users) ORDER BY id FOR UPDATE
                        """).param("users", userIds)
                .query((r, n) -> new Account(r.getLong(1), r.getLong(2), r.getBoolean(3))).list());
    }

    /** Called before changing availability, in the same transaction as the artist update. */
    public void beforeAssignment(long artistId) {
        jdbc.sql("SELECT owner_agency_id FROM artist WHERE id = ? AND owner_agency_id IS NOT NULL")
                .param(artistId).query(Long.class).optional().ifPresent(this::settle);
    }

    /** Read-only boards can quote available funds without periodically writing a ledger entry. */
    @Transactional(readOnly = true)
    public long preview(long agencyId, long balance) {
        var rows = contracts(List.of(agencyId), false);
        if (rows.isEmpty() || rows.getFirst().through() == null) return balance;
        Contract c = rows.getFirst();
        int ticks = Math.clamp((clock.now().getEpochSecond() - c.through().getEpochSecond()) / 30,
                0, StarterContract.MAX_TICKS);
        return advance(c, ticks, balance).balance();
    }

    private List<Contract> contracts(List<Long> eligible, boolean lock) {
        // Every writer first locks the owner, including creation. Never gap-lock the missing
        // checkpoint in the outer join: unrelated first visits could deadlock on the same gap.
        return jdbc.sql("""
                        SELECT a.id, r.id, s.settled_through, r.status = 'IDLE',
                               s.work_ticks, s.rest_ticks, s.support_ticks, s.bill_carry,
                               (SELECT l.balance_after FROM currency_ledger l WHERE l.agency_id = a.id
                                ORDER BY l.id DESC LIMIT 1 %s) AS posted,
                               CASE r.status
                                 WHEN 'TRAINING' THEN (SELECT t.ends_at FROM training t WHERE t.artist_id=r.id
                                                      ORDER BY t.id DESC LIMIT 1)
                                 WHEN 'ON_GIG' THEN (SELECT g.ends_at FROM gig_assignment g WHERE g.artist_id=r.id
                                                    ORDER BY g.id DESC LIMIT 1)
                               END AS resumes_at
                        FROM agency a
                        LEFT JOIN agency_settlement s ON s.agency_id = a.id
                        LEFT JOIN artist r ON r.id = COALESCE(s.artist_id,
                          (SELECT x.id FROM artist x WHERE x.owner_agency_id = a.id AND x.status <> 'DISCARDED'
                           ORDER BY x.id LIMIT 1)) AND r.owner_agency_id = a.id AND r.status <> 'DISCARDED'
                        WHERE a.id IN (:ids) %s
                        """.formatted(lock ? "FOR SHARE" : "", lock ? "FOR UPDATE OF a" : "")).param("ids", eligible).query((r, n) -> {
                    Timestamp through = r.getTimestamp(3);
                    return new Contract(r.getLong(1), r.getLong(2), through == null ? null : through.toInstant(),
                            r.getBoolean(4), new State(r.getInt(5), r.getInt(6), r.getInt(7), r.getInt(8)),
                            r.getObject(9, Long.class), r.getTimestamp(10));
                }).list();
    }

    private static StarterContract.Result advance(Contract c, int ticks, long balance) {
        // A delayed completion job must not erase paid work after the scheduled end.
        int paused = c.pausedTicks(ticks);
        var pause = StarterContract.apply(c.state(), false, paused, balance);
        var work = StarterContract.apply(pause.state(), true, ticks - paused, pause.balance());
        return new StarterContract.Result(work.state(), work.earned(), pause.paid() + work.paid(), work.balance());
    }

    private void settleLocked(List<Account> accounts) {
        List<Long> eligible = accounts.stream().filter(a -> !a.guided()).map(Account::id).toList();
        if (eligible.isEmpty()) return;
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        var contracts = contracts(eligible, true);
        var init = new ArrayList<Object>();
        var progress = new ArrayList<Object>();
        var history = new ArrayList<Object>();
        var postings = new ArrayList<Object>();
        var balances = new ArrayList<Object>();
        var changed = new ArrayList<Long>();
        for (Contract c : contracts) {
            if (c.through() == null && (!enroll || c.artist() == 0)) continue;
            Account a = accounts.stream().filter(x -> x.id() == c.id()).findFirst().orElseThrow();
            if ((c.through() != null && c.artist() == 0)
                    || (c.posted() == null ? a.balance() != 0 : c.posted() != a.balance())) {
                log.warn("Idle settlement invariant failed for agency {}", c.id());
                throw new InvalidContract();
            }
            if (c.through() == null) {
                // Debut uses 20 stamina. No payout for any time before the first eligible server event.
                Collections.addAll(init, c.id(), c.artist(), Timestamp.from(now), 25, 0, 2880, 0);
                continue;
            }
            long elapsed = (now.getEpochSecond() - c.through().getEpochSecond()) / 30;
            if (elapsed <= 0) continue;
            int ticks = (int) Math.min(elapsed, StarterContract.MAX_TICKS);
            Instant end = c.through().plusSeconds(elapsed * 30);
            long ref = end.getEpochSecond();
            int paused = c.pausedTicks(ticks);
            var result = advance(c, ticks, a.balance());
            long paid = result.paid();
            var s = result.state();
            Collections.addAll(history, c.id(), ref, c.through().getEpochSecond(), ticks, elapsed - ticks,
                    paused, result.earned(), paid);
            Collections.addAll(progress, c.id(), c.artist(), Timestamp.from(end), s.workTicks(), s.restTicks(),
                    s.supportTicks(), s.billCarry());
            if (result.earned() > 0)
                Collections.addAll(postings, c.id(), result.earned(), Math.addExact(a.balance(), result.earned()), "IDLE_WORK", ref);
            if (paid > 0)
                Collections.addAll(postings, c.id(), -paid, result.balance(), "IDLE_BILL", ref);
            if (result.balance() != a.balance()) {
                Collections.addAll(balances, c.id(), result.balance());
                changed.add(c.id());
            }
        }
        String cursor = """
                INSERT INTO agency_settlement
                    (agency_id, artist_id, settled_through, work_ticks, rest_ticks, support_ticks, bill_carry) VALUES
                """;
        if (!init.isEmpty()) insert(cursor, "(?,?,?,?,?,?,?)", 7, init);
        if (history.isEmpty()) return;
        insert("""
                INSERT INTO settlement_history
                    (agency_id, through_epoch, from_epoch, applied_ticks, skipped_ticks, paused_ticks, earned, paid) VALUES
                """, "(?,?,?,?,?,?,?,?)", 8, history);
        jdbc.sql(cursor + rows("(?,?,?,?,?,?,?)", progress.size() / 7) + """
                 AS next_state ON DUPLICATE KEY UPDATE
                    settled_through=next_state.settled_through, work_ticks=next_state.work_ticks,
                    rest_ticks=next_state.rest_ticks, support_ticks=next_state.support_ticks,
                    bill_carry=next_state.bill_carry
                """).params(progress).update();
        if (!changed.isEmpty()) {
            String cases = " WHEN ? THEN ?".repeat(changed.size());
            balances.addAll(changed);
            int updated = jdbc.sql("UPDATE agency SET currency = CASE id" + cases
                            + " END WHERE id IN (" + rows("?", changed.size()) + ")")
                    .params(balances).update();
            if (updated != changed.size()) throw new IllegalStateException("Missing settlement owner");
        }
        if (!postings.isEmpty())
            insert("""
                    INSERT INTO currency_ledger (agency_id, delta, balance_after, reason, ref_type, ref_id) VALUES
                    """, "(?,?,?,?,'settlement_history',?)", 5, postings);
    }

    private void insert(String prefix, String row, int width, List<Object> values) {
        jdbc.sql(prefix + rows(row, values.size() / width)).params(values).update();
    }

    private static String rows(String item, int count) {
        return String.join(",", Collections.nCopies(count, item));
    }
}
