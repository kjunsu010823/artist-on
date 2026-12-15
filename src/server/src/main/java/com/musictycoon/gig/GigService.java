package com.musictycoon.gig;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;

import com.musictycoon.agency.BoothService;
import com.musictycoon.agency.FacilityQuery;
import com.musictycoon.artist.ArtistLock;
import com.musictycoon.artist.ArtistRanks;
import com.musictycoon.artist.ArtistSchedule;
import com.musictycoon.artist.TrainingCompletion;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.production.ProductionQuery;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-016. Offers are repeatable by different artists. Only deliveries need a studio booth. */
@Service
class GigService {
    record Board(long balance, int boothCapacity, int occupiedBooths, int agencyExp, List<Gig> gigs,
                 List<Artist> artists, List<Active> active, List<Result> recent) {}
    record Gig(long id, String kind, String name, long sessionId, String sessionName, int requiredRank,
               int minutes, long pay, int expGain, boolean usesBooth) {}
    record Artist(long id, String name, String status, String potentialGrade, int remainingSeconds, List<Skill> skills) {}
    record Skill(long id, String name, int rank, int exp, int nextRankExp) {}
    record Active(long id, long artistId, long gigId, String artistName, String gigName,
                  int remainingSeconds, long pay, boolean usesBooth, int agencyExp) {}
    record Result(long id, String artistName, String gigName, long pay, int expGain, int beforeRank, int afterRank,
                  int agencyExp) {}

    private final JdbcClient jdbc;
    private final GameConfig config;
    private final WalletService wallet;
    private final ArtistLock artists;
    private final FacilityQuery facilities;
    private final ProductionQuery productions;
    private final BoothService booths;
    private final TrainingCompletion training;
    private final GigCompletion completion;

    GigService(JdbcClient jdbc, GameConfig config, WalletService wallet, ArtistLock artists, FacilityQuery facilities,
               ProductionQuery productions, BoothService booths, TrainingCompletion training, GigCompletion completion) {
        this.jdbc = jdbc;
        this.config = config;
        this.wallet = wallet;
        this.artists = artists;
        this.facilities = facilities;
        this.productions = productions;
        this.booths = booths;
        this.training = training;
        this.completion = completion;
    }

    @Transactional
    public Board board(long agencyId) {
        Instant now = settle(agencyId);
        return read(agencyId, now, offers(), ArtistRanks.load(config), config.getInt("gig.agency.exp"));
    }

    @Transactional
    public Board start(long agencyId, long artistId, long gigId, long expectedPay, int expectedMinutes) {
        Instant now = settle(agencyId);
        List<Gig> offers = offers();
        Gig gig = offers.stream().filter(g -> g.id() == gigId).findFirst()
                .orElseThrow(() -> new ApiException(HttpStatus.BAD_REQUEST, "GIG_INVALID", "일감을 다시 선택해 주세요."));
        if (gig.pay() != expectedPay || gig.minutes() != expectedMinutes)
            throw conflict("GIG_CHANGED", "일감의 보수나 시간이 바뀌었어요. 다시 확인해 주세요.");

        ArtistRanks ranks = ArtistRanks.load(config);
        Artist artist = roster(agencyId, ranks, now).stream().filter(a -> a.id() == artistId).findFirst()
                .orElseThrow(() -> new ApiException(HttpStatus.BAD_REQUEST, "ARTIST_NOT_OWNED",
                        "우리 기획사 아티스트에게만 일감을 맡길 수 있어요."));
        if (!artists.occupy(artistId, ArtistLock.WorkStatus.ON_GIG))
            throw conflict("ARTIST_BUSY", "다른 일을 하고 있는 아티스트예요.");
        if (gig.sessionId() != 0 && artist.skills().stream()
                .noneMatch(s -> s.id() == gig.sessionId() && s.rank() >= gig.requiredRank()))
            throw conflict("GIG_RANK_REQUIRED", gig.sessionName() + " 랭크가 부족해요.");
        if (gig.usesBooth() && !booths.hasFree(agencyId))
            throw conflict("BOOTH_BUSY", "녹음 부스가 모두 사용 중이에요. 제작이나 납품이 끝나면 다시 시도해 주세요.");

        int agencyExp = config.getInt("gig.agency.exp");
        jdbc.sql("""
                        INSERT INTO gig_assignment (agency_id, artist_id, gig_id, pay, exp_gain, agency_exp, started_at, ends_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?)
                        """).params(agencyId, artistId, gigId, gig.pay(), gig.expGain(), agencyExp,
                        Timestamp.from(now), Timestamp.from(now.plus(gig.minutes(), ChronoUnit.MINUTES))).update();
        return read(agencyId, now, offers, ranks, agencyExp);
    }

    private Instant settle(long agencyId) {
        // The agency lock covers both settlements and the subsequent rank, artist and booth checks.
        training.completeDue(agencyId);
        return completion.completeDue(agencyId);
    }

    private Board read(long agencyId, Instant now, List<Gig> offers, ArtistRanks ranks, int agencyExp) {
        List<Active> active = active(agencyId, now);
        long occupied = productions.countBoothUse(agencyId) + active.stream().filter(Active::usesBooth).count();
        return new Board(wallet.balance(agencyId), facilities.studio(agencyId).boothCount(), Math.toIntExact(occupied),
                agencyExp, offers, roster(agencyId, ranks, now), active, recent(agencyId));
    }

    private List<Gig> offers() {
        return jdbc.sql("""
                        SELECT g.id, g.kind, g.name, g.session_id, COALESCE(s.name, ''), g.required_rank,
                               g.minutes, g.pay, g.exp_gain, g.uses_booth
                        FROM gig g LEFT JOIN session s ON s.id = g.session_id
                        ORDER BY g.session_id, g.required_rank, g.id
                        """).query((r, n) -> new Gig(r.getLong(1), r.getString(2), r.getString(3), r.getLong(4),
                        r.getString(5), r.getInt(6), r.getInt(7), r.getLong(8), r.getInt(9), r.getBoolean(10))).list();
    }

    private List<Artist> roster(long agencyId, ArtistRanks ranks, Instant now) {
        var remaining = ArtistSchedule.remaining(jdbc, agencyId, now);
        var members = new LinkedHashMap<Long, Artist>();
        jdbc.sql("""
                        SELECT a.id, a.name, a.status, s.id, s.name, sk.exp, a.potential_grade
                        FROM artist a JOIN artist_skill sk ON sk.artist_id = a.id JOIN session s ON s.id = sk.session_id
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED'
                        ORDER BY a.id, s.id
                        """).param(agencyId).query(r -> {
                    long id = r.getLong(1);
                    Artist artist = members.get(id);
                    if (artist == null) {
                        artist = new Artist(id, r.getString(2), r.getString(3), r.getString("potential_grade"),
                                remaining.getOrDefault(id, 0), new ArrayList<>());
                        members.put(id, artist);
                    }
                    int exp = r.getInt(6), rank = ranks.rankOf(exp);
                    artist.skills().add(new Skill(r.getLong(4), r.getString(5), rank, exp, ranks.nextThreshold(rank)));
                });
        return List.copyOf(members.values());
    }

    private List<Active> active(long agencyId, Instant now) {
        return jdbc.sql("""
                        SELECT x.id, a.id, g.id, a.name, g.name, x.ends_at, x.pay, g.uses_booth, x.agency_exp
                        FROM gig_assignment x JOIN artist a ON a.id = x.artist_id JOIN gig g ON g.id = x.gig_id
                        WHERE x.agency_id = ? AND x.status = 'IN_PROGRESS' ORDER BY x.ends_at, x.id
                        """).param(agencyId)
                .query((r, n) -> new Active(r.getLong(1), r.getLong(2), r.getLong(3), r.getString(4), r.getString(5),
                        Math.toIntExact(now.until(r.getTimestamp(6).toInstant(), ChronoUnit.SECONDS)),
                        r.getLong(7), r.getBoolean(8), r.getInt(9))).list();
    }

    private List<Result> recent(long agencyId) {
        return jdbc.sql("""
                        SELECT x.id, a.name, g.name, x.pay, x.awarded_exp, x.before_rank, x.after_rank, x.agency_exp
                        FROM gig_assignment x JOIN artist a ON a.id = x.artist_id JOIN gig g ON g.id = x.gig_id
                        WHERE x.agency_id = ? AND x.status = 'DONE' AND x.paid_at IS NOT NULL
                        ORDER BY x.ends_at DESC, x.id DESC LIMIT 6
                        """).param(agencyId)
                .query((r, n) -> new Result(r.getLong(1), r.getString(2), r.getString(3), r.getLong(4),
                        r.getInt(5), r.getInt(6), r.getInt(7), r.getInt(8))).list();
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
