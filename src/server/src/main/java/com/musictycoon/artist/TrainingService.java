package com.musictycoon.artist;

import java.math.RoundingMode;
import java.sql.Timestamp;
import java.time.Instant;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;

import com.musictycoon.agency.PracticeQuery;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-004. Neither the ceiling rank nor the predicted capped award is exposed before training. */
@Service
class TrainingService {
    record Board(int practiceLevel, int seatCapacity, long balance, long cost, int durationSeconds, int expGain,
                 List<Artist> artists, List<Active> active, List<Result> recent) {}
    record Artist(long id, String name, String status, String potentialGrade, int remainingSeconds, List<Skill> skills) {}
    record Skill(long id, String name, int exp, int rank, int nextRankExp, boolean capped) {}
    record Active(long id, long artistId, String artistName, String sessionName, int remainingSeconds, int expGain) {}
    record Result(long id, String artistName, String sessionName, int beforeExp, int afterExp,
                  int beforeRank, int afterRank, Boolean nextRankPossible) {}

    private record Plan(int level, int seats, long cost, int seconds, int gain, ArtistRanks ranks) {}

    private final JdbcClient jdbc;
    private final GameConfig config;
    private final PracticeQuery practice;
    private final WalletService wallet;
    private final ArtistLock artists;
    private final TrainingCompletion completion;
    private final GigCompletion gigs;

    TrainingService(JdbcClient jdbc, GameConfig config, PracticeQuery practice, WalletService wallet,
                    ArtistLock artists, TrainingCompletion completion, GigCompletion gigs) {
        this.jdbc = jdbc;
        this.config = config;
        this.practice = practice;
        this.wallet = wallet;
        this.artists = artists;
        this.completion = completion;
        this.gigs = gigs;
    }

    @Transactional
    public Board board(long agencyId) {
        Instant now = completion.completeDue(agencyId);
        gigs.completeDue(agencyId);
        return read(agencyId, plan(agencyId), now);
    }

    @Transactional
    public Board start(long agencyId, long artistId, long sessionId, long expectedCost) {
        // Locks the agency before checking seats, prices or the roster, including two-device enrollment.
        Instant now = completion.completeDue(agencyId);
        gigs.completeDue(agencyId);
        Plan plan = plan(agencyId);
        if (plan.cost() != expectedCost)
            throw conflict("TRAINING_PRICE_CHANGED", "훈련 비용이 바뀌었어요. 다시 확인해 주세요.");

        Artist artist = roster(agencyId, plan.ranks(), now).stream().filter(a -> a.id() == artistId).findFirst()
                .orElseThrow(() -> new ApiException(HttpStatus.BAD_REQUEST, "ARTIST_NOT_OWNED", "우리 기획사 아티스트만 훈련할 수 있어요."));
        Skill skill = artist.skills().stream().filter(s -> s.id() == sessionId).findFirst()
                .orElseThrow(() -> new ApiException(HttpStatus.BAD_REQUEST, "TRAINING_SESSION_INVALID", "훈련할 세션을 다시 선택해 주세요."));
        if (skill.capped())
            throw conflict("TRAINING_CAPPED", "이 세션은 더 이상 경험치가 오르지 않아요.");
        if (!artists.occupy(artistId, ArtistLock.WorkStatus.TRAINING))
            throw conflict("ARTIST_BUSY", "다른 일을 하고 있는 아티스트예요.");
        if (active(agencyId, now).size() >= plan.seats())
            throw conflict("TRAINING_FULL", "연습실 좌석이 가득 찼어요.");

        var key = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO training (artist_id, session_id, before_exp, exp_gain, cost, started_at, ends_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?)
                        """)
                .params(artistId, sessionId, skill.exp(), plan.gain(), plan.cost(),
                        Timestamp.from(now), Timestamp.from(now.plusSeconds(plan.seconds())))
                .update(key);
        wallet.spend(agencyId, plan.cost(), "TRAINING_COST", new WalletService.Ref("training", key.getKey().longValue()));
        return read(agencyId, plan, now);
    }

    private Plan plan(long agencyId) {
        var room = practice.practice(agencyId);
        int gain = config.getDecimal("training.exp").multiply(room.efficiency())
                .setScale(0, RoundingMode.DOWN).intValueExact();
        return new Plan(room.level(), room.seats(), config.getLong("training.cost"),
                config.getInt("training.seconds"), gain, ArtistRanks.load(config));
    }

    private Board read(long agencyId, Plan plan, Instant now) {
        return new Board(plan.level(), plan.seats(), wallet.balance(agencyId), plan.cost(), plan.seconds(), plan.gain(),
                roster(agencyId, plan.ranks(), now), active(agencyId, now), recent(agencyId, plan.ranks()));
    }

    private List<Artist> roster(long agencyId, ArtistRanks ranks, Instant now) {
        var remaining = ArtistSchedule.remaining(jdbc, agencyId, now);
        var members = new LinkedHashMap<Long, Artist>();
        jdbc.sql("""
                        SELECT a.id, a.name, a.status, sk.session_id, s.name, sk.exp, sk.limit_rank, a.potential_grade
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
                    int next = nextThreshold(ranks, rank);
                    int limit = nextThreshold(ranks, r.getInt(7));
                    boolean capped = exp >= (limit == 0 ? Integer.MAX_VALUE : limit - 1);
                    artist.skills().add(new Skill(r.getLong(4), r.getString(5), exp, rank, next, capped));
                });
        return List.copyOf(members.values());
    }

    private static int nextThreshold(ArtistRanks ranks, int rank) {
        return switch (rank) {
            case 0 -> ranks.practical();
            case 1 -> ranks.skilled();
            case 2 -> ranks.expert();
            default -> 0;
        };
    }

    private List<Active> active(long agencyId, Instant now) {
        return jdbc.sql("""
                        SELECT t.id, a.id, a.name, s.name, t.ends_at, t.exp_gain
                        FROM artist a JOIN training t ON t.active_artist_id = a.id JOIN session s ON s.id = t.session_id
                        WHERE a.owner_agency_id = ? ORDER BY t.ends_at, t.id
                        """).param(agencyId)
                .query((r, n) -> new Active(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4),
                        Math.toIntExact(r.getTimestamp(5).toInstant().getEpochSecond() - now.getEpochSecond()), r.getInt(6)))
                .list();
    }

    private List<Result> recent(long agencyId, ArtistRanks ranks) {
        return jdbc.sql("""
                        SELECT t.id, a.name, s.name, t.before_exp, t.after_exp, sk.limit_rank
                        FROM training t JOIN artist a ON a.id = t.artist_id JOIN session s ON s.id = t.session_id
                        JOIN artist_skill sk ON sk.artist_id = t.artist_id AND sk.session_id = t.session_id
                        WHERE a.owner_agency_id = ? AND a.status <> 'DISCARDED' AND t.status = 'COMPLETED'
                        ORDER BY t.ends_at DESC, t.id DESC LIMIT 4
                        """).param(agencyId).query((r, n) -> {
                    int before = r.getInt(4), after = r.getInt(5);
                    int from = ranks.rankOf(before), to = ranks.rankOf(after);
                    return new Result(r.getLong(1), r.getString(2), r.getString(3), before, after,
                            from, to, to > from ? to < r.getInt(6) : null);
                }).list();
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
