package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** Finding players and everything the game recorded about one of them, for support and investigations. */
@Service
class PlayerDossier {
    record Found(long userId, String provider, String status, Instant createdAt, Instant lastLoginAt, Long agencyId,
                 String agencyName, Integer level, Long currency, long releases, long unlocked, long openRisks, Instant lastSeenAt) {}

    record Page(long total, List<Found> rows) {}

    record Skill(String session, int exp, int rank, int limitRank) {}

    record Artist(long id, String name, String grade, String origin, String status, List<Skill> skills) {}

    record Room(String type, int level) {}

    record Balance(Instant at, long balance, long delta, String reason) {}

    /** @param kind LOGIN, RELEASE, UNLOCK, ENDING, GIG, TRAINING, FACILITY, AUCTION_WON, SANCTION, GRANT, MAIL */
    record Moment(Instant at, String kind, String title, Long amount, String detail) {}

    record Dossier(long userId, Instant lastSeenAt, Instant gameStartedAt, Instant endingAt, int exp, List<Artist> artists,
                   List<Room> rooms, List<Balance> balances, List<Moment> timeline, List<LocalDate> loginDays,
                   List<RiskDetector.Case> risks, long earned, long spent) {}

    private static final Map<String, String> SORTS = Map.of(
            "recent", "u.id DESC", "login", "u.last_login_at DESC", "currency", "a.currency DESC",
            "level", "a.level DESC, a.exp DESC", "risk", "risks DESC, u.id DESC");

    private final JdbcClient jdbc;
    private final Telemetry telemetry;
    private final RiskDetector risks;

    PlayerDossier(JdbcClient jdbc, Telemetry telemetry, RiskDetector risks) {
        this.jdbc = jdbc;
        this.telemetry = telemetry;
        this.risks = risks;
    }

    Page search(String query, String status, String provider, String sort, int page) {
        StringBuilder where = new StringBuilder(" WHERE 1 = 1");
        List<Object> params = new ArrayList<>();
        String q = query == null ? "" : query.strip();
        if (!q.isEmpty()) {
            if (q.length() < 18 && q.chars().allMatch(c -> c >= '0' && c <= '9')) {
                where.append(" AND (u.id = ? OR a.id = ? OR a.name LIKE ?)");
                params.add(Long.parseLong(q));
                params.add(Long.parseLong(q));
            } else {
                where.append(" AND a.name LIKE ?");
            }
            params.add("%" + OpsAudit.like(q) + "%");
        }
        if (status != null && !status.isBlank()) {
            where.append(" AND u.status = ?");
            params.add(status);
        }
        if (provider != null && !provider.isBlank()) {
            where.append(" AND u.provider = ?");
            params.add(provider);
        }
        String from = " FROM user_account u LEFT JOIN agency a ON a.user_id = u.id";
        long total = jdbc.sql("SELECT COUNT(*)" + from + where).params(params).query(Long.class).single();
        params.add(Math.max(0, page) * 30);
        List<Found> rows = jdbc.sql("""
                        SELECT u.id, u.provider, u.status, u.created_at, u.last_login_at, a.id, a.name, a.level, a.currency,
                               (SELECT COUNT(*) FROM `release` r WHERE r.agency_id = a.id),
                               (SELECT COUNT(*) FROM unlocked_song k WHERE k.agency_id = a.id),
                               (SELECT COUNT(*) FROM ops_risk_case c WHERE c.open_user_id = u.id) risks
                        """ + from + where + " ORDER BY " + SORTS.getOrDefault(sort == null ? "" : sort, SORTS.get("recent"))
                        + " LIMIT 30 OFFSET ?").params(params)
                .query((r, n) -> new Found(r.getLong(1), r.getString(2), r.getString(3), instant(r.getTimestamp(4)),
                        instant(r.getTimestamp(5)), r.getObject(6, Long.class), r.getString(7), r.getObject(8, Integer.class),
                        r.getObject(9, Long.class), r.getLong(10), r.getLong(11), r.getLong(12), telemetry.lastSeen(r.getLong(1))))
                .list();
        return new Page(total, rows);
    }

    Dossier dossier(long userId) {
        record Head(long agencyId, Instant startedAt, Instant endingAt, int exp) {}
        Head head = jdbc.sql("SELECT id, game_started_at, true_ending_at, exp FROM agency WHERE user_id = ?").param(userId)
                .query((r, n) -> new Head(r.getLong(1), instant(r.getTimestamp(2)), instant(r.getTimestamp(3)), r.getInt(4)))
                .optional().orElse(new Head(0, null, null, 0));
        long id = head.agencyId();
        String ranks = jdbc.sql("SELECT `value` FROM game_config WHERE `key` = 'artist.rank.exp'").query(String.class).single();
        int[] steps = java.util.Arrays.stream(ranks.split(",")).map(String::trim).mapToInt(Integer::parseInt).toArray();

        Map<Long, Artist> artists = new LinkedHashMap<>();
        jdbc.sql("""
                        SELECT t.id, t.name, t.potential_grade, t.origin, t.status, s.name, k.exp, k.limit_rank
                        FROM artist t JOIN artist_skill k ON k.artist_id = t.id JOIN session s ON s.id = k.session_id
                        WHERE t.owner_agency_id = ? AND t.status <> 'DISCARDED' ORDER BY t.id, s.id
                        """).param(id).query(r -> {
            Artist artist = artists.get(r.getLong(1));
            if (artist == null) {
                artist = new Artist(r.getLong(1), r.getString(2), r.getString(3), r.getString(4), r.getString(5), new ArrayList<>());
                artists.put(artist.id(), artist);
            }
            int exp = r.getInt(7);
            int rank = 0;
            for (int i = 0; i < steps.length; i++) if (exp >= steps[i]) rank = i;
            artist.skills().add(new Skill(r.getString(6), exp, Math.min(rank, r.getInt(8)), r.getInt(8)));
        });
        List<Room> rooms = jdbc.sql("SELECT type, level FROM facility WHERE agency_id = ? ORDER BY type").param(id)
                .query((r, n) -> new Room(r.getString(1), r.getInt(2))).list();
        List<Balance> balances = new ArrayList<>(jdbc.sql("""
                        SELECT created_at, balance_after, delta, reason FROM currency_ledger WHERE agency_id = ? ORDER BY id DESC LIMIT 300
                        """).param(id)
                .query((r, n) -> new Balance(instant(r.getTimestamp(1)), r.getLong(2), r.getLong(3), r.getString(4))).list());
        java.util.Collections.reverse(balances);
        long[] money = jdbc.sql("""
                        SELECT COALESCE(SUM(GREATEST(delta, 0)), 0), COALESCE(SUM(GREATEST(-delta, 0)), 0) FROM currency_ledger WHERE agency_id = ?
                        """).param(id).query((r, n) -> new long[] {r.getLong(1), r.getLong(2)}).single();
        List<LocalDate> logins = jdbc.sql("SELECT login_date FROM login_history WHERE user_id = ? ORDER BY login_date DESC LIMIT 120")
                .param(userId).query((r, n) -> r.getDate(1).toLocalDate()).list();
        return new Dossier(userId, telemetry.lastSeen(userId), head.startedAt(), head.endingAt(), head.exp(),
                List.copyOf(artists.values()), rooms, balances, timeline(userId, id), logins, risks.cases("ALL", userId, 50),
                money[0], money[1]);
    }

    private List<Moment> timeline(long userId, long agencyId) {
        return jdbc.sql("""
                        SELECT at, kind, title, amount, detail FROM (
                            (SELECT r.released_at at, 'RELEASE' kind, s.title title, r.revenue amount,
                                    CONCAT('평점 ', r.score, ' · ', r.filled_sessions, '파트') detail
                             FROM `release` r JOIN production p ON p.id = r.production_id JOIN song s ON s.id = p.target_song_id
                             WHERE r.agency_id = :agency ORDER BY r.id DESC LIMIT 60)
                            UNION ALL
                            (SELECT k.unlocked_at, 'UNLOCK', s.title, NULL, NULL FROM unlocked_song k JOIN song s ON s.id = k.song_id
                             WHERE k.agency_id = :agency)
                            UNION ALL
                            (SELECT a.true_ending_at, 'ENDING', '트루 엔딩', NULL, NULL FROM agency a
                             WHERE a.id = :agency AND a.true_ending_at IS NOT NULL)
                            UNION ALL
                            (SELECT x.started_at, 'GIG', CONCAT(t.name, ' · ', g.name), x.pay,
                                    IF(x.status = 'DONE', '완료', '진행 중') FROM gig_assignment x
                             JOIN gig g ON g.id = x.gig_id JOIN artist t ON t.id = x.artist_id
                             WHERE x.agency_id = :agency ORDER BY x.id DESC LIMIT 40)
                            UNION ALL
                            (SELECT x.started_at, 'TRAINING', CONCAT(t.name, ' · ', s.name), -x.cost, CONCAT('+', x.exp_gain, ' exp')
                             FROM training x JOIN artist t ON t.id = x.artist_id JOIN session s ON s.id = x.session_id
                             WHERE t.owner_agency_id = :agency ORDER BY x.id DESC LIMIT 40)
                            UNION ALL
                            (SELECT l.created_at, 'FACILITY', f.type, l.delta, NULL FROM currency_ledger l
                             JOIN facility f ON f.id = l.ref_id WHERE l.agency_id = :agency AND l.reason = 'FACILITY_UPGRADE')
                            UNION ALL
                            (SELECT r.closes_at, 'AUCTION_WON', t.name, -b.amount, t.potential_grade FROM bid b
                             JOIN auction_round r ON r.id = b.round_id JOIN auction_lot l ON l.id = b.lot_id JOIN artist t ON t.id = l.artist_id
                             WHERE b.agency_id = :agency AND b.status = 'WON')
                            UNION ALL
                            (SELECT s.created_at, 'SANCTION', s.kind, NULL, s.reason FROM account_sanction s WHERE s.user_id = :user)
                            UNION ALL
                            (SELECT g.created_at, 'GRANT', g.action, g.currency_delta, g.reason FROM admin_audit_log g
                             WHERE g.target_agency_id = :agency)
                            UNION ALL
                            (SELECT m.claimed_at, 'MAIL', m.title, m.currency_amount, NULL FROM mail m
                             WHERE m.agency_id = :agency AND m.claimed_at IS NOT NULL ORDER BY m.id DESC LIMIT 40)
                        ) moments WHERE at IS NOT NULL ORDER BY at DESC LIMIT 150
                        """).param("agency", agencyId).param("user", userId)
                .query((r, n) -> new Moment(instant(r.getTimestamp(1)), r.getString(2), r.getString(3), r.getObject(4, Long.class),
                        r.getString(5))).list();
    }

    private static Instant instant(Timestamp value) {
        return Alerts.instant(value);
    }
}
