package com.musictycoon.admin;

import java.sql.Date;
import java.sql.Timestamp;
import java.time.LocalDate;
import java.time.ZonedDateTime;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.common.time.GameClock;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * Daily numbers for the dashboard (SCR-103), by Korean calendar day: DAU from login_history, new accounts, releases,
 * currency issued (positive ledger rows) and spent (negative rows), and won auction lots with their prices.
 */
@RestController
@RequestMapping("/admin/api/stats")
class AdminStatsController {
    record Stats(long totalUsers, long totalAgencies, List<Day> days) {}

    record Day(LocalDate date, long dau, long newUsers, long releases, long currencyIssued, long currencySpent,
               long auctionsWon, long auctionAveragePrice, long auctionTopPrice) {}

    private final JdbcClient jdbc;
    private final GameClock clock;

    AdminStatsController(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    @GetMapping
    ResponseEntity<Stats> stats(@RequestParam(defaultValue = "7") int days) {
        int span = Math.max(1, Math.min(days, 90));
        LocalDate today = clock.today();
        LocalDate first = today.minusDays(span - 1L);
        Timestamp from = Timestamp.from(ZonedDateTime.of(first.atStartOfDay(), clock.zone()).toInstant());
        String offset = clock.zone().getRules().getOffset(clock.now()).getId().replace("Z", "+00:00");
        String day = "DATE(CONVERT_TZ(%s, '+00:00', '" + offset + "'))";

        Map<LocalDate, long[]> rows = new HashMap<>();
        for (LocalDate d = first; !d.isAfter(today); d = d.plusDays(1)) rows.put(d, new long[8]);
        collect(rows, "SELECT login_date, COUNT(*) FROM login_history WHERE login_date >= ? GROUP BY login_date",
                Date.valueOf(first), 0);
        collect(rows, "SELECT " + day.formatted("created_at") + " d, COUNT(*) FROM user_account WHERE created_at >= ? GROUP BY d",
                from, 1);
        collect(rows, "SELECT " + day.formatted("released_at") + " d, COUNT(*) FROM `release` WHERE released_at >= ? GROUP BY d",
                from, 2);
        collect(rows, "SELECT " + day.formatted("created_at") + " d, COALESCE(SUM(GREATEST(delta, 0)), 0), "
                + "COALESCE(SUM(GREATEST(-delta, 0)), 0) FROM currency_ledger WHERE created_at >= ? GROUP BY d", from, 3);
        collect(rows, "SELECT " + day.formatted("r.closes_at") + " d, COUNT(*), COALESCE(ROUND(AVG(b.amount)), 0), "
                + "COALESCE(MAX(b.amount), 0) FROM bid b JOIN auction_round r ON r.id = b.round_id "
                + "WHERE b.status = 'WON' AND r.closes_at >= ? GROUP BY d", from, 5);

        List<Day> list = new ArrayList<>();
        for (LocalDate d = first; !d.isAfter(today); d = d.plusDays(1)) {
            long[] v = rows.get(d);
            list.add(new Day(d, v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7]));
        }
        long users = jdbc.sql("SELECT COUNT(*) FROM user_account").query(Long.class).single();
        long agencies = jdbc.sql("SELECT COUNT(*) FROM agency").query(Long.class).single();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Stats(users, agencies, list));
    }

    /** Puts each query column after the date into the day's slots starting at {@code start}. */
    private void collect(Map<LocalDate, long[]> rows, String sql, Object param, int start) {
        jdbc.sql(sql).param(param).query(rs -> {
            Date date = rs.getDate(1);
            long[] slot = date == null ? null : rows.get(date.toLocalDate());
            if (slot == null) return;
            int columns = rs.getMetaData().getColumnCount();
            for (int c = 2; c <= columns; c++) slot[start + c - 2] = rs.getLong(c);
        });
    }
}
