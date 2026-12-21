package com.musictycoon.market;

import java.sql.Timestamp;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.util.Optional;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** One transaction publishes the period and its completed snapshot. */
@Service
public class MarketAggregation {
    public enum Kind { DAILY, WEEKLY }

    private final WeeklyCompetition competition;
    private final JdbcClient jdbc;
    private final GameClock clock;

    private final FanRanking fans;

    MarketAggregation(JdbcClient jdbc, GameClock clock, FanRanking fans, WeeklyCompetition competition) {
        this.competition=competition;
        this.fans = fans;
        this.jdbc = jdbc;
        this.clock = clock;
    }

    boolean weeklyEnabled() { return competition.enabled(); }

    public LocalDate latestClosed(Kind kind) {
        LocalDate today = clock.today();
        return kind == Kind.DAILY ? today.minusDays(1) :
                today.with(DayOfWeek.MONDAY).minusWeeks(1);
    }

    public Optional<LocalDate> lastCompleted(Kind kind) {
        return jdbc.sql("SELECT period_start FROM market_snapshot WHERE kind = ? ORDER BY period_start DESC LIMIT 1")
                .param(kind.name()).query(LocalDate.class).optional();
    }

    /** Announces completion atomically with the rows, even for a period without releases. */
    @Transactional
    public boolean aggregate(Kind kind, LocalDate period) {
        if (period.isAfter(latestClosed(kind)) ||
                (kind == Kind.WEEKLY && period.getDayOfWeek() != DayOfWeek.MONDAY)) {
            throw new IllegalArgumentException("Only closed calendar periods can be aggregated");
        }
        if (kind==Kind.WEEKLY && !weeklyEnabled()) return false;
        // The unique key serializes competing workers. A rollback also removes this reservation.
        int inserted = jdbc.sql("""
                INSERT IGNORE INTO market_snapshot (kind, period_start, completed_at) VALUES (?, ?, ?)
                """).params(kind.name(), period, Timestamp.from(clock.now())).update();
        if (inserted == 0) return false;
        if (kind == Kind.DAILY) aggregateDaily(period);
        else {
            fans.close(period);
            aggregateWeekly(period);
        }
        return true;
    }

    private Timestamp boundary(LocalDate day) {
        return Timestamp.from(day.atStartOfDay(clock.zone()).toInstant());
    }

    private void aggregateDaily(LocalDate day) {
        jdbc.sql("""
                INSERT INTO trend_daily
                    (trend_date, genre_id, release_count, revenue, share_bps, previous_share_bps)
                WITH counts AS (
                    SELECT genre_id,
                           SUM(CASE WHEN released_at >= ? THEN 1 ELSE 0 END) AS current_count,
                           SUM(CASE WHEN released_at >= ? THEN revenue ELSE 0 END) AS current_revenue,
                           SUM(CASE WHEN released_at < ? THEN 1 ELSE 0 END) AS previous_count
                    FROM `release`
                    WHERE released_at >= ? AND released_at < ?
                    GROUP BY genre_id
                ), totals AS (
                    SELECT SUM(current_count) AS current_total, SUM(previous_count) AS previous_total
                    FROM counts
                )
                SELECT ?, g.id, COALESCE(c.current_count, 0), COALESCE(c.current_revenue, 0),
                       COALESCE(ROUND(10000 * c.current_count / NULLIF(t.current_total, 0)), 0),
                       COALESCE(ROUND(10000 * c.previous_count / NULLIF(t.previous_total, 0)), 0)
                FROM genre g CROSS JOIN totals t LEFT JOIN counts c ON c.genre_id = g.id
                WHERE g.released = TRUE OR c.genre_id IS NOT NULL
                """).params(boundary(day), boundary(day), boundary(day), boundary(day.minusDays(1)),
                boundary(day.plusDays(1)), day).update();
    }

    private void aggregateWeekly(LocalDate week) {
        Timestamp start = boundary(week);
        // Normalize score and revenue within each chart before giving each metric equal weight.
        // Use fixed-point arithmetic (0..10000); ties prefer score, revenue, then the earlier release.
        jdbc.sql("""
                INSERT INTO chart_entry (week_start, genre_id, `rank`, release_id, popularity)
                WITH releases AS (
                    SELECT id, genre_id, score, revenue FROM `release`
                    WHERE released_at >= ? AND released_at < ?
                ), eligible AS (
                    SELECT id, 0 AS chart_genre, score, revenue FROM releases
                    UNION ALL
                    SELECT id, genre_id, score, revenue FROM releases
                ), normalized AS (
                    SELECT id, chart_genre, score, revenue,
                           ROUND(5000 * COALESCE(CAST(GREATEST(score, 0) AS DECIMAL(38, 8)) /
                             NULLIF(MAX(GREATEST(score, 0)) OVER (PARTITION BY chart_genre), 0), 0)
                           + 5000 * COALESCE(CAST(revenue AS DECIMAL(38, 8)) /
                             NULLIF(MAX(revenue) OVER (PARTITION BY chart_genre), 0), 0)) AS popularity
                    FROM eligible
                ), ranked AS (
                    SELECT id, chart_genre, popularity,
                           ROW_NUMBER() OVER (PARTITION BY chart_genre
                               ORDER BY popularity DESC, score DESC, revenue DESC, id ASC) AS position
                    FROM normalized
                )
                SELECT ?, chart_genre, position, id, popularity FROM ranked WHERE position <= 50
                """).params(start, boundary(week.plusWeeks(1)), start).update();
    }
}
