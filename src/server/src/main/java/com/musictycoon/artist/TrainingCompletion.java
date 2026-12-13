package com.musictycoon.artist;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.notification.NotificationService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** One settlement path for the scheduler, training board and facility upgrades. */
@Service
public class TrainingCompletion {
    private record Due(long id, long artist, long session, int before, int gain, int limit,
                       String artistName, String sessionName) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final ArtistGrowth growth;
    private final ArtistLock artists;
    private final NotificationService notifications;

    TrainingCompletion(JdbcClient jdbc, GameClock clock, GameConfig config, ArtistGrowth growth,
                       ArtistLock artists, NotificationService notifications) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.growth = growth;
        this.artists = artists;
        this.notifications = notifications;
    }

    /** Lock before the first snapshot read. The caller uses the same second to report remaining time. */
    @Transactional
    public Instant completeDue(long agencyId) {
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(agencyId).query(Long.class).single();
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        List<Due> due = jdbc.sql("""
                        SELECT t.id, t.artist_id, t.session_id, t.before_exp, t.exp_gain, sk.limit_rank, a.name, s.name
                        FROM training t JOIN artist a ON a.id = t.artist_id
                        JOIN session s ON s.id = t.session_id
                        JOIN artist_skill sk ON sk.artist_id = t.artist_id AND sk.session_id = t.session_id
                        WHERE a.owner_agency_id = ? AND t.status = 'IN_PROGRESS' AND t.ends_at <= ?
                        ORDER BY t.ends_at, t.id
                        """).params(agencyId, Timestamp.from(now))
                .query((r, n) -> new Due(r.getLong(1), r.getLong(2), r.getLong(3), r.getInt(4),
                        r.getInt(5), r.getInt(6), r.getString(7), r.getString(8))).list();
        if (due.isEmpty()) return now;

        ArtistRanks ranks = ArtistRanks.load(config);
        for (Due row : due) {
            // The original training gain is frozen at enrollment, even if practice efficiency later changes.
            growth.addExp(row.artist(), row.session(), row.gain());
            int after = jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                    .params(row.artist(), row.session()).query(Integer.class).single();
            int changed = jdbc.sql("""
                            UPDATE training SET after_exp = ?, status = 'COMPLETED'
                            WHERE id = ? AND status = 'IN_PROGRESS'
                            """).params(after, row.id()).update();
            if (changed != 1) throw new IllegalStateException("Training already settled: " + row.id());
            artists.free(row.artist());
            notifications.push(agencyId, "TRAINING_DONE", "Training");
            int rank = ranks.rankOf(after);
            if (rank > ranks.rankOf(row.before()))
                notifications.pushRankUp(agencyId, row.artistName(), row.sessionName(), rank < row.limit(), "Training");
        }
        return now;
    }
}
