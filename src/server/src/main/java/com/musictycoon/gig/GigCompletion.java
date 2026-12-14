package com.musictycoon.gig;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.List;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.artist.ArtistGrowth;
import com.musictycoon.artist.ArtistLock;
import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.notification.NotificationService;
import com.musictycoon.wallet.WalletService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** Shared by the timer and interactive reads so offline rewards and occupied slots agree. */
@Service
public class GigCompletion {
    private record Due(long id, long artist, long pay, int agencyExp, int gain, long session,
                       int beforeExp, int limit, String artistName, String sessionName, String gigName) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final GameConfig config;
    private final ArtistGrowth growth;
    private final ArtistLock artists;
    private final AgencyGrowth agencies;
    private final WalletService wallet;
    private final NotificationService notifications;

    GigCompletion(JdbcClient jdbc, GameClock clock, GameConfig config, ArtistGrowth growth, ArtistLock artists,
                  AgencyGrowth agencies, WalletService wallet, NotificationService notifications) {
        this.jdbc = jdbc;
        this.clock = clock;
        this.config = config;
        this.growth = growth;
        this.artists = artists;
        this.agencies = agencies;
        this.wallet = wallet;
        this.notifications = notifications;
    }

    /** Lock before the first read, just like production and training starts. Return the board's time reference. */
    @Transactional
    public Instant completeDue(long agencyId) {
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(agencyId).query(Long.class).single();
        Instant now = clock.now().truncatedTo(ChronoUnit.SECONDS);
        Timestamp cutoff = Timestamp.from(now);
        List<Due> due = jdbc.sql("""
                        SELECT x.id, x.artist_id, x.pay, x.agency_exp, x.exp_gain, g.session_id,
                               sk.exp, sk.limit_rank, a.name, s.name, g.name
                        FROM gig_assignment x JOIN gig g ON g.id = x.gig_id
                        JOIN artist a ON a.id = x.artist_id AND a.owner_agency_id = x.agency_id
                        LEFT JOIN session s ON s.id = g.session_id
                        LEFT JOIN artist_skill sk ON sk.artist_id = a.id AND sk.session_id = s.id
                        WHERE x.agency_id = ? AND x.status = 'IN_PROGRESS' AND x.ends_at <= ?
                        ORDER BY x.ends_at, x.id
                        """).params(agencyId, cutoff)
                .query((r, n) -> new Due(r.getLong(1), r.getLong(2), r.getLong(3), r.getInt(4), r.getInt(5),
                        r.getLong(6), r.getInt(7), r.getInt(8), r.getString(9), r.getString(10), r.getString(11))).list();
        if (due.isEmpty()) return now;

        ArtistRanks ranks = ArtistRanks.load(config);
        for (Due row : due) {
            // Claim first. Any failure, including the ledger write, rolls this transition back as well.
            int changed = jdbc.sql("""
                            UPDATE gig_assignment SET status = 'DONE', paid_at = ?
                            WHERE id = ? AND status = 'IN_PROGRESS' AND paid_at IS NULL AND ends_at <= ?
                            """).params(cutoff, row.id(), cutoff).update();
            if (changed == 0) continue;
            if (row.pay() > 0)
                wallet.earn(agencyId, row.pay(), "GIG_PAY", new WalletService.Ref("gig_assignment", row.id()));
            int afterExp = row.beforeExp();
            if (row.session() != 0) {
                growth.addExp(row.artist(), row.session(), row.gain());
                afterExp = jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                        .params(row.artist(), row.session()).query(Integer.class).single();
            }
            int beforeRank = ranks.rankOf(row.beforeExp()), afterRank = ranks.rankOf(afterExp);
            jdbc.sql("UPDATE gig_assignment SET awarded_exp = ?, before_rank = ?, after_rank = ? WHERE id = ?")
                    .params(afterExp - row.beforeExp(), beforeRank, afterRank, row.id()).update();
            agencies.addExp(agencyId, row.agencyExp());
            artists.free(row.artist());
            notifications.pushGigDone(agencyId, row.artistName(), row.gigName(), row.pay());
            if (afterRank > beforeRank)
                notifications.pushRankUp(agencyId, row.artistName(), row.sessionName(), afterRank < row.limit(), "Gig");
        }
        return now;
    }
}
