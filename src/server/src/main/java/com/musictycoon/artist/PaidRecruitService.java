package com.musictycoon.artist;

import java.time.Instant;
import java.time.temporal.ChronoUnit;
import java.util.Arrays;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-003. The agency lock serializes both board rotation and contract pricing by roster size. */
@Service
class PaidRecruitService {
    record Member(long artistId, String name, String potentialGrade) {}
    record Item(long id, long artistId, String name, String potentialGrade, int requiredLevel, int cost,
                boolean recruited, List<FirstRecruitService.Skill> skills) {}
    record Board(long boardId, int remainingSeconds, int refreshCost, long balance, int agencyLevel,
                 int ownedCount, int capacity, int maxCapacity, int reserved, List<Member> roster, List<Item> items) {}

    record Agency(long id, int level, OfficeRoster.Limits limits, int reserved, List<Member> roster) {
        void requireSpace() {
            if (roster.size() >= limits.capacity())
                throw conflict("RECRUIT_CAPACITY_FULL", "기획실 정원이 가득 찼어요.");
            if (roster.size() + reserved >= limits.capacity())
                throw conflict("RECRUIT_CAPACITY_FULL", "마지막 자리는 경매 최고 입찰자에게 예약돼 있어요.");
        }
    }

    record Batch(long id, Instant expiresAt) {
        boolean expired(Instant now) {
            return !now.isBefore(expiresAt);
        }
    }

    private final JdbcClient jdbc;
    private final GameConfig config;
    private final GameClock clock;
    private final WalletService wallet;
    private final PaidRecruitPool pool;

    PaidRecruitService(JdbcClient jdbc, GameConfig config, GameClock clock, WalletService wallet, PaidRecruitPool pool) {
        this.jdbc = jdbc;
        this.config = config;
        this.clock = clock;
        this.wallet = wallet;
        this.pool = pool;
    }

    @Transactional
    public Board open(long agencyId) {
        Agency agency = lock(agencyId);
        Batch batch = latest(agencyId);
        if (batch == null || batch.expired(clock.now()))
            batch = pool.replace(agency, batch, clock.now().truncatedTo(ChronoUnit.SECONDS));
        return board(agency, batch);
    }

    @Transactional
    public Board refresh(long agencyId, long boardId, int expectedCost) {
        Agency agency = lock(agencyId);
        Batch batch = active(agencyId);
        if (batch.id() != boardId) throw changed();
        agency.requireSpace();
        int price = config.getInt("artist.recruit.refresh.cost");
        checkPrice(price, expectedCost);
        wallet.spend(agencyId, price, "RECRUIT_REFRESH", new WalletService.Ref("recruit_board", boardId));
        return board(agency, pool.replace(agency, batch, clock.now().truncatedTo(ChronoUnit.SECONDS)));
    }

    @Transactional
    public Board confirm(long agencyId, long candidateId, int expectedCost) {
        Agency agency = lock(agencyId);
        Batch batch = active(agencyId);
        record Contract(long artistId, String name, String grade, int level, int cost, boolean recruited) {}
        Contract offer = jdbc.sql("""
                        SELECT a.id, a.name, a.potential_grade, c.required_level, c.cost, c.status = 'RECRUITED'
                        FROM recruit_candidate c JOIN artist a ON a.id = c.artist_id
                        WHERE c.agency_id = ? AND c.board_id = ? AND c.id = ? AND c.status IN ('OPEN', 'RECRUITED')
                        """).params(agencyId, batch.id(), candidateId)
                .query((r, n) -> new Contract(r.getLong(1), r.getString(2), r.getString(3), r.getInt(4),
                        r.getInt(5), r.getBoolean(6))).optional().orElseThrow(PaidRecruitService::changed);

        // Retrying a successful confirmation must work even after it filled the last spot.
        if (offer.recruited()) {
            checkPrice(offer.cost(), expectedCost);
            return board(agency, batch);
        }
        agency.requireSpace();
        if (agency.level() < offer.level())
            throw conflict("RECRUIT_LEVEL_REQUIRED", "기획사 레벨이 부족해요.");
        if (agency.roster().stream().anyMatch(m -> m.name().equals(offer.name()))) throw changed();

        int price = pool.price(offer.grade(), agency.roster().size());
        checkPrice(price, expectedCost);
        int granted = jdbc.sql("""
                        UPDATE artist SET owner_agency_id = ?
                        WHERE id = ? AND owner_agency_id IS NULL AND status = 'IDLE'
                        """).params(agencyId, offer.artistId()).update();
        if (granted != 1) throw changed();
        int signed = jdbc.sql("""
                        UPDATE recruit_candidate SET status = 'RECRUITED', cost = ?
                        WHERE id = ? AND agency_id = ? AND board_id = ? AND status = 'OPEN'
                        """).params(price, candidateId, agencyId, batch.id()).update();
        if (signed != 1) throw changed();
        wallet.spend(agencyId, price, "RECRUIT_COST", new WalletService.Ref("recruit_candidate", candidateId));
        return board(new Agency(agencyId, agency.level(), agency.limits(), agency.reserved(), roster(agencyId)), batch);
    }

    /** Take a current read before any InnoDB snapshot, including configuration or roster queries. */
    private Agency lock(long agencyId) {
        record Levels(int agency, int office) {}
        Levels levels = jdbc.sql("""
                        SELECT a.level, COALESCE(f.level, 1) FROM agency a
                        LEFT JOIN facility f ON f.agency_id = a.id AND f.type = 'OFFICE'
                        WHERE a.id = ? FOR UPDATE
                        """).param(agencyId).query((r, n) -> new Levels(r.getInt(1), r.getInt(2))).single();
        List<Member> roster = roster(agencyId);
        if (roster.isEmpty() && !jdbc.sql("""
                        SELECT EXISTS(SELECT 1 FROM recruit_candidate WHERE agency_id = ? AND status = 'RECRUITED')
                        """).param(agencyId).query(Boolean.class).single())
            throw conflict("FIRST_RECRUIT_REQUIRED", "하람을 먼저 무료로 영입해 주세요.");
        return new Agency(agencyId, levels.agency(), OfficeRoster.limits(config, levels.office()),
                OfficeRoster.reserved(jdbc, agencyId), roster);
    }

    private List<Member> roster(long agencyId) {
        return jdbc.sql("""
                        SELECT id, name, potential_grade FROM artist
                        WHERE owner_agency_id = ? AND status <> 'DISCARDED' ORDER BY id
                        """).param(agencyId)
                .query((r, n) -> new Member(r.getLong(1), r.getString(2), r.getString(3))).list();
    }

    private Batch latest(long agencyId) {
        return jdbc.sql("""
                        SELECT board_id, MIN(expires_at) FROM recruit_candidate
                        WHERE agency_id = ? AND board_id IS NOT NULL
                        GROUP BY board_id ORDER BY board_id DESC LIMIT 1
                        """).param(agencyId)
                .query((r, n) -> new Batch(r.getLong(1), r.getTimestamp(2).toInstant())).optional().orElse(null);
    }

    private Batch active(long agencyId) {
        Batch batch = latest(agencyId);
        if (batch == null || batch.expired(clock.now())) throw changed();
        return batch;
    }

    private Board board(Agency agency, Batch batch) {
        List<Item> items = pool.items(agency, batch);
        long seconds = batch.expiresAt().getEpochSecond() - clock.now().getEpochSecond();
        return new Board(batch.id(), Math.toIntExact(Math.max(0, seconds)), config.getInt("artist.recruit.refresh.cost"),
                wallet.balance(agency.id()), agency.level(), agency.roster().size(), agency.limits().capacity(),
                agency.limits().maxCapacity(), agency.reserved(), agency.roster(), items);
    }

    static int[] values(String csv) {
        return Arrays.stream(csv.split(",")).map(String::trim).mapToInt(Integer::parseInt).toArray();
    }

    private static void checkPrice(int price, int expected) {
        if (price != expected)
            throw conflict("RECRUIT_PRICE_CHANGED", "금액이 바뀌었어요. 새 금액을 확인해 주세요.");
    }

    private static ApiException changed() {
        return conflict("RECRUIT_BOARD_CHANGED", "후보 목록이 바뀌었어요. 다시 확인해 주세요.");
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
