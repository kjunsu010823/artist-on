package com.musictycoon.market;

import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.util.List;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.market.MarketAggregation.Kind;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/market")
class MarketController {
    record Trend(long genreId, String genreName, long releaseCount, BigDecimal revenue,
                 int shareBps, int previousShareBps, int changeBps) {}
    record Daily(LocalDate date, List<Trend> items) {}
    record Entry(int rank, long releaseId, long agencyId, String agencyName, long genreId,
                 String genreName, String songTitle, String coverKey, int score, long revenue, int popularity) {}
    record Weekly(LocalDate weekStart, long genreId, List<Entry> items) {}

    private final WeeklyCompetition competition;
    private final JdbcClient jdbc;
    private final GameClock clock;
    private final MarketAggregation aggregation;

    MarketController(JdbcClient jdbc, GameClock clock, MarketAggregation aggregation, WeeklyCompetition competition) {
        this.competition=competition;
        this.jdbc = jdbc;
        this.clock = clock;
        this.aggregation = aggregation;
    }

    @GetMapping("/trends")
    @Transactional(readOnly = true)
    Daily trends(@RequestParam(required = false) LocalDate date) {
        LocalDate day = date == null ? aggregation.latestClosed(Kind.DAILY) : date;
        requireSnapshot(Kind.DAILY, day);
        var items = jdbc.sql("""
                SELECT t.genre_id, g.name, t.release_count, t.revenue, t.share_bps, t.previous_share_bps
                FROM trend_daily t JOIN genre g ON g.id = t.genre_id
                WHERE t.trend_date = ? ORDER BY t.share_bps DESC, t.release_count DESC, t.genre_id
                """).param(day).query((rs, n) -> new Trend(rs.getLong(1), rs.getString(2), rs.getLong(3),
                rs.getBigDecimal(4), rs.getInt(5), rs.getInt(6), rs.getInt(5) - rs.getInt(6))).list();
        return new Daily(day, items);
    }

    @GetMapping("/charts")
    @Transactional(readOnly = true)
    Weekly charts(@RequestParam(required = false) LocalDate weekStart,
                  @RequestParam(defaultValue = "0") long genreId) {
        competition.requireEnabled();
        LocalDate week = weekStart == null ? aggregation.latestClosed(Kind.WEEKLY) : weekStart;
        if (week.getDayOfWeek() != DayOfWeek.MONDAY || genreId < 0) {
            throw new ApiException(HttpStatus.BAD_REQUEST, "INVALID_CHART_QUERY", "월요일 시작일과 장르 ID를 확인해 주세요.");
        }
        if (genreId != 0 && jdbc.sql("SELECT id FROM genre WHERE id = ?").param(genreId).query(Long.class).optional().isEmpty()) {
            throw new ApiException(HttpStatus.NOT_FOUND, "GENRE_UNAVAILABLE", "존재하지 않는 장르입니다.");
        }
        requireSnapshot(Kind.WEEKLY, week);
        var items = jdbc.sql("""
                SELECT c.`rank`, r.id, a.id, a.name, r.genre_id, g.name, s.title, r.cover_key,
                       r.score, r.revenue, c.popularity
                FROM chart_entry c JOIN `release` r ON r.id = c.release_id
                JOIN agency a ON a.id = r.agency_id JOIN genre g ON g.id = r.genre_id
                JOIN production p ON p.id = r.production_id JOIN song s ON s.id = p.target_song_id
                WHERE c.week_start = ? AND c.genre_id = ? ORDER BY c.`rank`
                """).params(Timestamp.from(week.atStartOfDay(clock.zone()).toInstant()), genreId)
                .query((rs, n) -> new Entry(rs.getInt(1), rs.getLong(2), rs.getLong(3), rs.getString(4),
                        rs.getLong(5), rs.getString(6), rs.getString(7), rs.getString(8),
                        rs.getInt(9), rs.getLong(10), rs.getInt(11))).list();
        return new Weekly(week, genreId, items);
    }

    private void requireSnapshot(Kind kind, LocalDate period) {
        if (period.isAfter(aggregation.latestClosed(kind))) {
            throw new ApiException(HttpStatus.BAD_REQUEST, "MARKET_PERIOD_OPEN", "집계가 종료되지 않은 기간입니다.");
        }
        boolean exists = jdbc.sql("SELECT 1 FROM market_snapshot WHERE kind = ? AND period_start = ?")
                .params(kind.name(), period).query(Integer.class).optional().isPresent();
        if (!exists) throw new ApiException(HttpStatus.NOT_FOUND, "MARKET_NOT_READY", "집계 결과가 준비되지 않았습니다.");
    }
}
