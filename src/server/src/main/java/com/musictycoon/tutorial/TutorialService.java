package com.musictycoon.tutorial;

import com.musictycoon.wallet.IdleSettlement;

import java.sql.Timestamp;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-017. The guide follows committed game actions, including actions taken on another device. */
@Service
@Transactional
class TutorialService {
    enum State { RECRUIT, STUDIO, PRODUCING, READY, COMPLETED, SKIPPED }

    private record Flags(boolean completed, boolean skipped) {}

    private final IdleSettlement idle;
    private final JdbcClient jdbc;
    private final GameClock clock;

    TutorialService(IdleSettlement idle, JdbcClient jdbc, GameClock clock) {
        this.idle = idle;
        this.jdbc = jdbc;
        this.clock = clock;
    }

    public State open(long agencyId) {
        return resolve(agencyId, false);
    }

    public State skip(long agencyId) {
        return resolve(agencyId, true);
    }

    private State resolve(long agencyId, boolean skip) {
        // Take the same lock as recruitment and production before reading the first snapshot.
        Flags flags = jdbc.sql("""
                        SELECT tutorial_done_at IS NOT NULL, tutorial_skipped_at IS NOT NULL
                        FROM agency WHERE id = ? FOR UPDATE
                        """).param(agencyId)
                .query((rs, n) -> new Flags(rs.getBoolean(1), rs.getBoolean(2))).single();
        if (flags.completed() || recordFirstRelease(agencyId))
            return flags.skipped() ? State.SKIPPED : State.COMPLETED;
        if (flags.skipped()) return State.SKIPPED;
        if (skip) {
            // Production uses tutorial_done_at to price the first song. Skipping only hides the guide.
            jdbc.sql("UPDATE agency SET tutorial_skipped_at = ? WHERE id = ?")
                    .params(Timestamp.from(clock.now()), agencyId).update();
            idle.settle(agencyId);
            return State.SKIPPED;
        }

        return jdbc.sql("""
                        SELECT status, ends_at FROM production
                        WHERE agency_id = ? AND status IN ('IN_PROGRESS', 'DONE')
                        """).param(agencyId)
                .query((rs, n) -> "DONE".equals(rs.getString(1)) || !rs.getTimestamp(2).toInstant().isAfter(clock.now())
                        ? State.READY : State.PRODUCING)
                .optional().orElseGet(() -> beforeProduction(agencyId));
    }

    /** A lost release response or an older client must not make the player repeat a release. */
    private boolean recordFirstRelease(long agencyId) {
        var released = jdbc.sql("""
                        SELECT released_at FROM `release` WHERE agency_id = ? ORDER BY released_at, id LIMIT 1
                        """).param(agencyId).query(Timestamp.class).optional();
        if (released.isEmpty()) return false;
        jdbc.sql("UPDATE agency SET tutorial_done_at = ? WHERE id = ?")
                .params(released.get(), agencyId).update();
        idle.settle(agencyId);
        return true;
    }

    private State beforeProduction(long agencyId) {
        // Match first-recruit eligibility for existing bands, transferred artists and cancelled songs.
        boolean recruited = jdbc.sql("""
                        SELECT EXISTS(SELECT 1 FROM artist WHERE owner_agency_id = ?)
                            OR EXISTS(SELECT 1 FROM recruit_candidate WHERE agency_id = ? AND status = 'RECRUITED')
                            OR EXISTS(SELECT 1 FROM production WHERE agency_id = ?)
                        """).params(agencyId, agencyId, agencyId).query(Boolean.class).single();
        return recruited ? State.STUDIO : State.RECRUIT;
    }
}
