package com.musictycoon.ops;

import java.sql.Date;
import java.sql.Timestamp;
import java.time.Instant;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.TreeMap;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

/** Read-only numbers about the game: money, players, auctions and content. Days are Korean calendar days. */
@Service
class Analytics {
    // ---- economy ----
    record Flow(String reason, long issued, long spent, long count) {}

    record DayFlow(LocalDate date, long issued, long spent, long supply, Map<String, Long> byReason) {}

    record Bucket(String label, long count) {}

    record Holder(long userId, long agencyId, String name, int level, long currency, long issued30d) {}

    record Mismatch(long agencyId, String name, long currency, long ledger) {}

    record Economy(long supply, long agencies, long median, long average, double gini, double top10Share, List<Flow> flows,
                   List<DayFlow> days, List<Bucket> balances, List<Holder> richest, List<Mismatch> mismatches,
                   List<Double> lorenz) {}

    /** What the ledger saw in one minute: how often each reason came up, and the money in and out. */
    record Minute(Instant at, long issued, long spent, Map<String, Long> byReason) {}

    // ---- players ----
    record Activity(LocalDate date, long dau, long wau, long mau, long newUsers) {}

    record Cohort(LocalDate date, long size, List<Long> returned) {}

    record Step(String id, String label, long count) {}

    /** Who makes up the last seven days: joined, stayed from the week before, or came back; and who was lost since then. */
    record Growth(LocalDate date, long joined, long stayed, long returned, long left) {}

    /** Played often, then stopped. @param lastScreen where the last session ended */
    record Leaver(long userId, Long agencyId, String agency, int level, long currency, LocalDate lastLogin, long loginDays,
                  long releases, String lastScreen) {}

    record Players(List<Growth> growth, List<Leaver> leavers, List<Activity> days, List<Cohort> cohorts, List<Step> funnel, long[][] loginHours, List<Bucket> levels,
                   List<Bucket> firstUnlockMinutes, long guests, long google) {}

    // ---- auction ----
    record Lot(long id, String artist, String grade, String session, long startPrice, long price, String status, String leader,
               long bids) {}

    record Bid(long id, String agency, String artist, long amount, String status, Instant at) {}

    record PriceStep(long lotId, String agency, long amount, Instant at) {}

    record Round(long id, Instant opensAt, Instant closesAt, String status, int extendCount, long bidders, long bids,
                 List<Lot> lots) {}

    record Grade(String grade, long offered, long sold, long averageStart, long averagePrice, long topPrice) {}

    record Auctions(List<Round> rounds, List<Grade> grades, List<Bid> bids) {}

    // ---- content ----
    record Song(long id, String genre, String title, int order, int requiredScore, long requiredRevenue, long unlocked,
                long attempts, long passed) {}

    record GenreDay(LocalDate date, String genre, long count) {}

    record Work(String kind, long count, long paid) {}

    record Room(String type, int level, long count) {}

    record Content(List<Song> songs, List<GenreDay> releases, long[] scores, List<Bucket> parts, List<Work> gigs,
                   List<Room> rooms, List<Bucket> grades, long agencies, long endings) {}

    private static final long[] BALANCE_EDGES = {100, 300, 600, 1000, 2000, 4000, 8000, 16_000, 32_000};

    private final JdbcClient jdbc;
    private final GameClock clock;

    Analytics(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    private String day(String column) {
        return "DATE(" + local(column) + ")";
    }

    private String local(String column) {
        String offset = clock.zone().getRules().getOffset(clock.now()).getId().replace("Z", "+00:00");
        return "CONVERT_TZ(" + column + ", '+00:00', '" + offset + "')";
    }

    private Timestamp startOf(LocalDate date) {
        return Timestamp.from(date.atStartOfDay(clock.zone()).toInstant());
    }

    Economy economy(int days) {
        LocalDate today = clock.today();
        LocalDate first = today.minusDays(days - 1L);
        Timestamp from = startOf(first);
        List<Flow> flows = jdbc.sql("""
                        SELECT reason, COALESCE(SUM(GREATEST(delta, 0)), 0), COALESCE(SUM(GREATEST(-delta, 0)), 0), COUNT(*)
                        FROM currency_ledger WHERE created_at >= ? GROUP BY reason
                        ORDER BY SUM(ABS(delta)) DESC
                        """).param(from)
                .query((r, n) -> new Flow(r.getString(1), r.getLong(2), r.getLong(3), r.getLong(4))).list();

        Map<LocalDate, Map<String, Long>> daily = new TreeMap<>();
        for (LocalDate d = first; !d.isAfter(today); d = d.plusDays(1)) daily.put(d, new LinkedHashMap<>());
        jdbc.sql("SELECT " + day("created_at") + " d, reason, SUM(delta) FROM currency_ledger WHERE created_at >= ? GROUP BY d, reason")
                .param(from).query(r -> {
                    Map<String, Long> row = daily.get(r.getDate(1).toLocalDate());
                    if (row != null) row.put(r.getString(2), r.getLong(3));
                });
        long[] balances = jdbc.sql("SELECT currency FROM agency ORDER BY currency").query(Long.class).list()
                .stream().mapToLong(Long::longValue).toArray();
        long supply = Arrays.stream(balances).sum();

        // Today's supply is known; earlier days follow by taking each day's net change back off.
        List<DayFlow> list = new ArrayList<>();
        long running = supply;
        for (LocalDate d = today; !d.isBefore(first); d = d.minusDays(1)) {
            Map<String, Long> row = daily.get(d);
            long issued = row.values().stream().filter(v -> v > 0).mapToLong(Long::longValue).sum();
            long spent = -row.values().stream().filter(v -> v < 0).mapToLong(Long::longValue).sum();
            list.add(0, new DayFlow(d, issued, spent, running, row));
            running -= issued - spent;
        }

        long[] buckets = new long[BALANCE_EDGES.length + 1];
        for (long b : balances) {
            int i = 0;
            while (i < BALANCE_EDGES.length && b >= BALANCE_EDGES[i]) i++;
            buckets[i]++;
        }
        List<Bucket> histogram = new ArrayList<>();
        for (int i = 0; i < buckets.length; i++) {
            String label = i == 0 ? "~" + BALANCE_EDGES[0] : i == BALANCE_EDGES.length ? BALANCE_EDGES[i - 1] + "~"
                    : BALANCE_EDGES[i - 1] + "~" + BALANCE_EDGES[i];
            histogram.add(new Bucket(label, buckets[i]));
        }
        List<Holder> richest = jdbc.sql("""
                        SELECT a.user_id, a.id, a.name, a.level, a.currency,
                               (SELECT COALESCE(SUM(l.delta), 0) FROM currency_ledger l
                                WHERE l.agency_id = a.id AND l.delta > 0 AND l.created_at >= ?)
                        FROM agency a ORDER BY a.currency DESC LIMIT 10
                        """).param(startOf(today.minusDays(29)))
                .query((r, n) -> new Holder(r.getLong(1), r.getLong(2), r.getString(3), r.getInt(4), r.getLong(5), r.getLong(6))).list();
        List<Mismatch> mismatches = jdbc.sql(Metrics.MISMATCH + " LIMIT 20")
                .query((r, n) -> new Mismatch(r.getLong(1), r.getString(2), r.getLong(3), r.getLong(4))).list();
        long median = balances.length == 0 ? 0 : balances[balances.length / 2];
        return new Economy(supply, balances.length, median, balances.length == 0 ? 0 : supply / balances.length,
                gini(balances), topShare(balances), flows, list, histogram, richest, mismatches, lorenz(balances));
    }

    List<Minute> activity(int minutes) {
        long last = clock.now().getEpochSecond() / 60;
        Map<Long, Minute> rows = new TreeMap<>();
        for (long m = last - minutes + 1; m <= last; m++)
            rows.put(m, new Minute(Instant.ofEpochSecond(m * 60), 0, 0, new LinkedHashMap<>()));
        jdbc.sql("""
                        SELECT FLOOR(UNIX_TIMESTAMP(created_at) / 60) m, reason, COUNT(*), SUM(GREATEST(delta, 0)), SUM(GREATEST(-delta, 0))
                        FROM currency_ledger WHERE created_at >= ? GROUP BY m, reason
                        """).param(Timestamp.from(Instant.ofEpochSecond((last - minutes + 1) * 60))).query(r -> {
            Minute row = rows.get(r.getLong(1));
            if (row == null) return;
            row.byReason.put(r.getString(2), r.getLong(3));
            rows.put(r.getLong(1), new Minute(row.at, row.issued + r.getLong(4), row.spent + r.getLong(5), row.byReason));
        });
        return List.copyOf(rows.values());
    }

    /** Share of all money held by the poorest 0%, 5%, … 100% of agencies. Input is sorted ascending. */
    static List<Double> lorenz(long[] sorted) {
        double total = Arrays.stream(sorted).sum();
        List<Double> points = new ArrayList<>();
        double held = 0;
        int taken = 0;
        for (int p = 0; p <= 100; p += 5) {
            int upTo = (int) Math.round(sorted.length * p / 100.0);
            while (taken < upTo) held += sorted[taken++];
            points.add(total == 0 ? p : Telemetry.round(100 * held / total));
        }
        return points;
    }

    /** 0 when everybody holds the same, near 1 when one agency holds everything. Input is sorted ascending. */
    static double gini(long[] sorted) {
        double total = 0;
        double weighted = 0;
        for (int i = 0; i < sorted.length; i++) {
            total += sorted[i];
            weighted += (i + 1.0) * sorted[i];
        }
        if (sorted.length == 0 || total == 0) return 0;
        double n = sorted.length;
        return Telemetry.round((2 * weighted) / (n * total) - (n + 1) / n);
    }

    private static double topShare(long[] sorted) {
        long total = Arrays.stream(sorted).sum();
        if (total == 0) return 0;
        int top = Math.max(1, sorted.length / 10);
        long held = Arrays.stream(sorted, sorted.length - top, sorted.length).sum();
        return Telemetry.round(100.0 * held / total);
    }

    Players players(int days) {
        LocalDate today = clock.today();
        LocalDate first = today.minusDays(days - 1L);
        // WAU and MAU of the first day look back 30 days further.
        Map<LocalDate, java.util.Set<Long>> logins = new HashMap<>();
        jdbc.sql("SELECT login_date, user_id FROM login_history WHERE login_date >= ?").param(Date.valueOf(first.minusDays(29)))
                .query(r -> {
                    logins.computeIfAbsent(r.getDate(1).toLocalDate(), k -> new java.util.HashSet<>()).add(r.getLong(2));
                });
        Map<LocalDate, Long> joined = new HashMap<>();
        jdbc.sql("SELECT " + day("created_at") + " d, COUNT(*) FROM user_account WHERE created_at >= ? GROUP BY d").param(startOf(first))
                .query(r -> {
                    joined.put(r.getDate(1).toLocalDate(), r.getLong(2));
                });
        List<Activity> activity = new ArrayList<>();
        for (LocalDate d = first; !d.isAfter(today); d = d.plusDays(1))
            activity.add(new Activity(d, distinct(logins, d, 1), distinct(logins, d, 7), distinct(logins, d, 30),
                    joined.getOrDefault(d, 0L)));

        int cohortDays = Math.min(days, 21);
        LocalDate cohortFirst = today.minusDays(cohortDays - 1L);
        Map<LocalDate, long[]> returned = new TreeMap<>();
        jdbc.sql("SELECT " + day("u.created_at") + " c, DATEDIFF(h.login_date, " + day("u.created_at") + ") n, COUNT(DISTINCT u.id) "
                        + "FROM user_account u JOIN login_history h ON h.user_id = u.id WHERE u.created_at >= ? GROUP BY c, n")
                .param(startOf(cohortFirst)).query(r -> {
                    int n = r.getInt(2);
                    if (n >= 0 && n <= 14) returned.computeIfAbsent(r.getDate(1).toLocalDate(), k -> new long[15])[n] = r.getLong(3);
                });
        List<Cohort> cohorts = new ArrayList<>();
        for (LocalDate d = cohortFirst; !d.isAfter(today); d = d.plusDays(1)) {
            long size = joined.getOrDefault(d, 0L);
            if (size == 0) continue;
            long[] row = returned.getOrDefault(d, new long[15]);
            List<Long> values = new ArrayList<>();
            for (int n = 0; n <= 14 && !d.plusDays(n).isAfter(today); n++) values.add(row[n]);
            cohorts.add(new Cohort(d, size, values));
        }

        Timestamp from = startOf(first);
        List<Step> funnel = List.of(
                step("SIGN_UP", "가입", "SELECT COUNT(*) FROM user_account u WHERE u.created_at >= ?", from),
                step("AGENCY", "기획사 설립", FUNNEL, from),
                step("ARTIST", "첫 영입", FUNNEL + " AND EXISTS (SELECT 1 FROM artist x WHERE x.owner_agency_id = a.id)", from),
                step("PRODUCTION", "첫 녹음", FUNNEL + " AND EXISTS (SELECT 1 FROM production x WHERE x.agency_id = a.id)", from),
                step("RELEASE", "첫 발매", FUNNEL + " AND EXISTS (SELECT 1 FROM `release` x WHERE x.agency_id = a.id)", from),
                step("RELEASE_5", "5곡 발매", FUNNEL + " AND (SELECT COUNT(*) FROM `release` x WHERE x.agency_id = a.id) >= 5", from),
                step("UNLOCK", "첫 해금", FUNNEL + " AND EXISTS (SELECT 1 FROM unlocked_song x WHERE x.agency_id = a.id)", from),
                step("ENDING", "트루 엔딩", FUNNEL + " AND a.true_ending_at IS NOT NULL", from));

        long[][] hours = new long[7][24];
        jdbc.sql("SELECT WEEKDAY(" + local("first_login_at") + ") w, HOUR(" + local("first_login_at") + ") h, COUNT(*) "
                        + "FROM login_history WHERE login_date >= ? GROUP BY w, h").param(Date.valueOf(first)).query(r -> {
            hours[r.getInt(1)][r.getInt(2)] = r.getLong(3);
        });
        List<Bucket> levels = jdbc.sql("SELECT level, COUNT(*) FROM agency GROUP BY level ORDER BY level")
                .query((r, n) -> new Bucket("Lv." + r.getInt(1), r.getLong(2))).list();
        long[] unlock = new long[7];
        jdbc.sql("""
                        SELECT TIMESTAMPDIFF(MINUTE, a.game_started_at, MIN(k.unlocked_at)) FROM agency a
                        JOIN unlocked_song k ON k.agency_id = a.id WHERE a.game_started_at >= ? GROUP BY a.id, a.game_started_at
                        """).param(from).query(r -> {
            long m = r.getLong(1);
            unlock[m < 60 ? 0 : m < 90 ? 1 : m < 120 ? 2 : m < 180 ? 3 : m < 360 ? 4 : m < 1440 ? 5 : 6]++;
        });
        String[] labels = {"60분 미만", "60~90분", "90~120분", "2~3시간", "3~6시간", "6~24시간", "하루 이상"};
        List<Bucket> firstUnlock = new ArrayList<>();
        for (int i = 0; i < unlock.length; i++) firstUnlock.add(new Bucket(labels[i], unlock[i]));
        return new Players(growth(logins, joinedOn(first), first, today), leavers(today), activity, cohorts, funnel, hours, levels, firstUnlock,
                count("SELECT COUNT(*) FROM user_account WHERE provider = 'GUEST'"),
                count("SELECT COUNT(*) FROM user_account WHERE provider = 'GOOGLE'"));
    }

    private Map<Long, LocalDate> joinedOn(LocalDate first) {
        Map<Long, LocalDate> joined = new HashMap<>();
        jdbc.sql("SELECT id, " + day("created_at") + " FROM user_account WHERE created_at >= ?").param(startOf(first.minusDays(6)))
                .query(r -> {
                    joined.put(r.getLong(1), r.getDate(2).toLocalDate());
                });
        return joined;
    }

    static List<Growth> growth(Map<LocalDate, java.util.Set<Long>> logins, Map<Long, LocalDate> joined, LocalDate first,
                               LocalDate today) {
        List<Growth> list = new ArrayList<>();
        for (LocalDate d = first; !d.isAfter(today); d = d.plusDays(1)) {
            java.util.Set<Long> now = between(logins, d, 7);
            java.util.Set<Long> before = between(logins, d.minusDays(7), 7);
            long fresh = 0;
            long stayed = 0;
            for (long user : now) {
                LocalDate since = joined.get(user);
                if (since != null && !since.isBefore(d.minusDays(6))) fresh++;
                else if (before.contains(user)) stayed++;
            }
            list.add(new Growth(d, fresh, stayed, now.size() - fresh - stayed, before.stream().filter(u -> !now.contains(u)).count()));
        }
        return list;
    }

    private static java.util.Set<Long> between(Map<LocalDate, java.util.Set<Long>> logins, LocalDate end, int days) {
        java.util.Set<Long> users = new java.util.HashSet<>();
        for (int i = 0; i < days; i++) users.addAll(logins.getOrDefault(end.minusDays(i), java.util.Set.of()));
        return users;
    }

    /** At least three days of play in the last three weeks, but none in the last three days. */
    private List<Leaver> leavers(LocalDate today) {
        return jdbc.sql("""
                        SELECT x.user_id, a.id, a.name, COALESCE(a.level, 0), COALESCE(a.currency, 0), x.last_day, x.days,
                               (SELECT COUNT(*) FROM `release` r WHERE r.agency_id = a.id),
                               (SELECT s.screen FROM play_session s WHERE s.user_id = x.user_id ORDER BY s.started_at DESC LIMIT 1)
                        FROM (SELECT user_id, MAX(login_date) last_day, COUNT(*) days FROM login_history WHERE login_date >= ?
                              GROUP BY user_id HAVING COUNT(*) >= 3 AND MAX(login_date) <= ?) x
                        JOIN user_account u ON u.id = x.user_id AND u.status = 'ACTIVE' LEFT JOIN agency a ON a.user_id = x.user_id
                        ORDER BY x.days DESC, a.level DESC, x.user_id LIMIT 100
                        """).params(Date.valueOf(today.minusDays(20)), Date.valueOf(today.minusDays(3)))
                .query((r, n) -> new Leaver(r.getLong(1), r.getObject(2, Long.class), r.getString(3), r.getInt(4), r.getLong(5),
                        r.getDate(6).toLocalDate(), r.getLong(7), r.getLong(8),
                        r.getString(9) == null ? null : Screens.label(r.getString(9)))).list();
    }

    private static final String FUNNEL =
            "SELECT COUNT(*) FROM agency a JOIN user_account u ON u.id = a.user_id WHERE u.created_at >= ?";

    private Step step(String id, String label, String sql, Timestamp from) {
        return new Step(id, label, count(sql, from));
    }

    private static long distinct(Map<LocalDate, java.util.Set<Long>> logins, LocalDate end, int days) {
        if (days == 1) return logins.getOrDefault(end, java.util.Set.of()).size();
        return between(logins, end, days).size();
    }

    Auctions auctions(int days) {
        Timestamp from = Timestamp.from(clock.now().minus(java.time.Duration.ofDays(days)));
        Map<Long, List<Lot>> lots = new HashMap<>();
        jdbc.sql("""
                        SELECT l.round_id, l.id, t.name, t.potential_grade, s.name, l.start_price, l.current_price, l.status, a.name,
                               (SELECT COUNT(*) FROM bid x WHERE x.lot_id = l.id)
                        FROM auction_lot l JOIN auction_round r ON r.id = l.round_id JOIN artist t ON t.id = l.artist_id
                        JOIN session s ON s.id = l.main_session_id
                        LEFT JOIN bid b ON b.id = l.top_bid_id LEFT JOIN agency a ON a.id = b.agency_id
                        WHERE r.opens_at >= ? ORDER BY l.id
                        """).param(from).query(r -> {
            lots.computeIfAbsent(r.getLong(1), k -> new ArrayList<>()).add(new Lot(r.getLong(2), r.getString(3), r.getString(4),
                    r.getString(5), r.getLong(6), r.getLong(7), r.getString(8), r.getString(9), r.getLong(10)));
        });
        List<Round> rounds = jdbc.sql("""
                        SELECT r.id, r.opens_at, r.closes_at, r.status, r.extend_count, COUNT(DISTINCT b.agency_id), COUNT(b.id)
                        FROM auction_round r LEFT JOIN bid b ON b.round_id = r.id WHERE r.opens_at >= ?
                        GROUP BY r.id ORDER BY r.opens_at DESC LIMIT 120
                        """).param(from)
                .query((r, n) -> new Round(r.getLong(1), r.getTimestamp(2).toInstant(), r.getTimestamp(3).toInstant(), r.getString(4),
                        r.getInt(5), r.getLong(6), r.getLong(7), lots.getOrDefault(r.getLong(1), List.of()))).list();
        List<Grade> grades = jdbc.sql("""
                        SELECT t.potential_grade, COUNT(*), SUM(l.status = 'SOLD'), ROUND(AVG(l.start_price)),
                               COALESCE(ROUND(AVG(IF(l.status = 'SOLD', l.current_price, NULL))), 0),
                               COALESCE(MAX(IF(l.status = 'SOLD', l.current_price, NULL)), 0)
                        FROM auction_lot l JOIN auction_round r ON r.id = l.round_id JOIN artist t ON t.id = l.artist_id
                        WHERE r.opens_at >= ? AND l.status <> 'OPEN' GROUP BY t.potential_grade
                        ORDER BY FIELD(t.potential_grade, 'S', 'A', 'B', 'C')
                        """).param(from)
                .query((r, n) -> new Grade(r.getString(1), r.getLong(2), r.getLong(3), r.getLong(4), r.getLong(5), r.getLong(6))).list();
        List<Bid> bids = jdbc.sql("""
                        SELECT b.id, a.name, t.name, b.amount, b.status, COALESCE(b.raised_at, b.created_at) FROM bid b
                        JOIN agency a ON a.id = b.agency_id JOIN auction_lot l ON l.id = b.lot_id JOIN artist t ON t.id = l.artist_id
                        ORDER BY b.id DESC LIMIT 40
                        """)
                .query((r, n) -> new Bid(r.getLong(1), r.getString(2), r.getString(3), r.getLong(4), r.getString(5),
                        r.getTimestamp(6).toInstant())).list();
        return new Auctions(rounds, grades, bids);
    }

    /**
     * Every price a round has seen. A raise overwrites the bid row, but each raise also holds money, so the ledger
     * still has the steps: the sum of a bid's holds so far is its price at that moment.
     */
    List<PriceStep> priceSteps(long roundId) {
        return jdbc.sql("""
                        SELECT b.lot_id, a.name, SUM(-l.delta) OVER (PARTITION BY b.id ORDER BY l.id), l.created_at
                        FROM bid b JOIN agency a ON a.id = b.agency_id
                        JOIN currency_ledger l ON l.agency_id = b.agency_id
                             AND l.reason = 'BID_HOLD' AND l.ref_type = 'bid' AND l.ref_id = b.id
                        WHERE b.round_id = ? ORDER BY l.id
                        """).param(roundId)
                .query((r, n) -> new PriceStep(r.getLong(1), r.getString(2), r.getLong(3), r.getTimestamp(4).toInstant())).list();
    }

    Content content(int days) {
        Timestamp from = startOf(clock.today().minusDays(days - 1L));
        List<Song> songs = jdbc.sql("""
                        SELECT s.id, g.name, s.title, s.unlock_order, s.required_score, s.required_revenue,
                               (SELECT COUNT(*) FROM unlocked_song k WHERE k.song_id = s.id),
                               (SELECT COUNT(*) FROM production p JOIN `release` r ON r.production_id = p.id WHERE p.target_song_id = s.id
                                  AND r.filled_sessions = 4 AND r.released_at >= :from),
                               (SELECT COUNT(*) FROM production p JOIN `release` r ON r.production_id = p.id
                                WHERE p.target_song_id = s.id AND r.unlock_passed = TRUE AND r.released_at >= :from)
                        FROM song s JOIN genre g ON g.id = s.genre_id ORDER BY g.sort_order, s.unlock_order
                        """).param("from", from)
                .query((r, n) -> new Song(r.getLong(1), r.getString(2), r.getString(3), r.getInt(4), r.getInt(5), r.getLong(6),
                        r.getLong(7), r.getLong(8), r.getLong(9))).list();
        List<GenreDay> releases = jdbc.sql("SELECT " + day("r.released_at") + " d, g.name, COUNT(*) FROM `release` r "
                        + "JOIN genre g ON g.id = r.genre_id WHERE r.released_at >= ? GROUP BY d, g.name ORDER BY d").param(from)
                .query((r, n) -> new GenreDay(r.getDate(1).toLocalDate(), r.getString(2), r.getLong(3))).list();
        long[] scores = new long[10];
        jdbc.sql("SELECT LEAST(9, FLOOR(score / 10)) s, COUNT(*) FROM `release` WHERE released_at >= ? GROUP BY s").param(from)
                .query(r -> {
                    scores[r.getInt(1)] = r.getLong(2);
                });
        List<Bucket> parts = jdbc.sql("SELECT filled_sessions, COUNT(*) FROM `release` WHERE released_at >= ? GROUP BY filled_sessions ORDER BY filled_sessions")
                .param(from).query((r, n) -> new Bucket(r.getInt(1) + "파트", r.getLong(2))).list();
        List<Work> gigs = jdbc.sql("""
                        SELECT g.kind, COUNT(*), SUM(x.pay) FROM gig_assignment x JOIN gig g ON g.id = x.gig_id
                        WHERE x.started_at >= ? GROUP BY g.kind ORDER BY COUNT(*) DESC
                        """).param(from).query((r, n) -> new Work(r.getString(1), r.getLong(2), r.getLong(3))).list();
        List<Room> rooms = jdbc.sql("SELECT type, level, COUNT(*) FROM facility GROUP BY type, level ORDER BY type, level")
                .query((r, n) -> new Room(r.getString(1), r.getInt(2), r.getLong(3))).list();
        List<Bucket> grades = jdbc.sql("""
                        SELECT potential_grade, COUNT(*) FROM artist WHERE owner_agency_id IS NOT NULL AND status <> 'DISCARDED'
                        GROUP BY potential_grade ORDER BY FIELD(potential_grade, 'S', 'A', 'B', 'C')
                        """).query((r, n) -> new Bucket(r.getString(1), r.getLong(2))).list();
        return new Content(songs, releases, scores, parts, gigs, rooms, grades, count("SELECT COUNT(*) FROM agency"),
                count("SELECT COUNT(*) FROM agency WHERE true_ending_at IS NOT NULL"));
    }

    private long count(String sql, Object... params) {
        return jdbc.sql(sql).params(List.of(params)).query(Long.class).single();
    }
}
