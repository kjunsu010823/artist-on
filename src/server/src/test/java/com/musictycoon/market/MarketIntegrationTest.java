package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.sql.Timestamp;
import java.time.LocalDate;
import java.time.ZoneId;
import java.util.concurrent.CompletableFuture;

import com.musictycoon.market.MarketAggregation.Kind;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.jdbc.support.GeneratedKeyHolder;

@org.springframework.test.context.TestPropertySource(properties="musictycoon.weekly-competition=true")
class MarketIntegrationTest extends IntegrationTest {
    private static final ZoneId SEOUL = ZoneId.of("Asia/Seoul");
    @Autowired MarketAggregation aggregation;

    @Test
    void dailyUsesSeoulBoundaryAndIncludesInactiveGenresAndEmptyDays() {
        LocalDate day = LocalDate.of(2023, 1, 10);
        Player player = newPlayer(1000);
        long ballad = genreId("BALLAD"), rnb = genreId("RNB");
        release(player, ballad, day.minusDays(1), 100, 100);
        release(player, rnb, day.minusDays(1), 100, 100);
        release(player, ballad, day, 80, 100);
        release(player, ballad, day, 70, 200);
        release(player, rnb, day, 60, 300);
        release(player, rnb, day.plusDays(1), 100, 900);

        assertThat(aggregation.aggregate(Kind.DAILY, day)).isTrue();
        assertThat(aggregation.aggregate(Kind.DAILY, day)).isFalse();
        var response = get("/api/v1/market/trends?date=" + day, player.token());
        assertThat(response.status()).isEqualTo(200);
        var items = response.body().get("items");
        assertThat(items.get(0).get("genreId").asLong()).isEqualTo(ballad);
        assertThat(items.get(0).get("releaseCount").asLong()).isEqualTo(2);
        assertThat(items.get(0).get("revenue").asLong()).isEqualTo(300);
        assertThat(items.get(0).get("shareBps").asInt()).isEqualTo(6667);
        assertThat(items.get(0).get("previousShareBps").asInt()).isEqualTo(5000);
        assertThat(items.get(0).get("changeBps").asInt()).isEqualTo(1667);
        assertThat(items.get(1).get("shareBps").asInt()).isEqualTo(3333);

        LocalDate empty = day.plusDays(4);
        assertThat(aggregation.aggregate(Kind.DAILY, empty)).isTrue();
        get("/api/v1/market/trends?date=" + empty, player.token()).body().get("items").forEach(item -> {
            assertThat(item.get("releaseCount").asLong()).isZero();
            assertThat(item.get("shareBps").asInt()).isZero();
        });
        assertThat(get("/api/v1/market/trends?date=" + day.plusDays(8), player.token()).code())
                .isEqualTo("MARKET_NOT_READY");
        assertThat(get("/api/v1/market/trends?date=" + aggregation.latestClosed(Kind.DAILY).plusDays(1),
                player.token()).code()).isEqualTo("MARKET_PERIOD_OPEN");
        assertThat(get("/api/v1/market/trends?date=" + day, null).status()).isEqualTo(401);
    }

    @Test
    void weeklyRanksBothChartsAndLimitsTop50WithDeterministicTiesAndConcurrentRuns() {
        LocalDate week = LocalDate.of(2023, 2, 6);
        Player player = newPlayer(1000);
        long ballad = genreId("BALLAD"), rnb = genreId("RNB");
        long first = release(player, ballad, week, 100, 1000);
        long second = release(player, ballad, week, 100, 1000);
        long other = release(player, rnb, week, 50, 500);
        for (int i = 0; i < 51; i++) release(player, ballad, week.plusDays(6), 10, 10);
        release(player, ballad, week.minusDays(1), 1000, 10000);
        release(player, ballad, week.plusWeeks(1), 1000, 10000);
        var a = CompletableFuture.supplyAsync(() -> aggregation.aggregate(Kind.WEEKLY, week));
        var b = CompletableFuture.supplyAsync(() -> aggregation.aggregate(Kind.WEEKLY, week));
        assertThat(java.util.List.of(a.join(), b.join())).containsExactlyInAnyOrder(true, false);
        String path = "/api/v1/market/charts?weekStart=" + week;
        var all = get(path, player.token()).body().get("items");
        assertThat(all).hasSize(50);
        assertThat(all.get(0).get("releaseId").asLong()).isEqualTo(first);
        assertThat(all.get(1).get("releaseId").asLong()).isEqualTo(second);
        assertThat(all.get(0).get("popularity").asInt()).isEqualTo(10000);
        assertThat(all.get(2).get("releaseId").asLong()).isEqualTo(other);
        assertThat(all.get(2).get("popularity").asInt()).isEqualTo(5000);
        var category = get(path + "&genreId=" + rnb, player.token()).body().get("items");
        assertThat(category).hasSize(1);
        assertThat(category.get(0).get("popularity").asInt()).isEqualTo(10000);
        assertThat(get(path + "&genreId=" + ballad, player.token()).body().get("items")).hasSize(50);
        assertThat(get("/api/v1/market/charts?weekStart=" + week.plusDays(1), player.token()).status())
                .isEqualTo(400);
        assertThat(aggregation.aggregate(Kind.WEEKLY, week.plusWeeks(2))).isTrue();
        assertThat(get("/api/v1/market/charts?weekStart=" + week.plusWeeks(2), player.token()).body().get("items"))
                .isEmpty();
    }

    @Test
    void failedAggregationRollsBackMarkerAndCanRetry() {
        LocalDate day = LocalDate.of(2023, 3, 2);
        long ballad = genreId("BALLAD");
        jdbc.sql("INSERT INTO trend_daily VALUES (?, ?, 0, 0, 0, 0)").params(day, ballad).update();
        assertThatThrownBy(() -> aggregation.aggregate(Kind.DAILY, day))
                .isInstanceOf(org.springframework.dao.DataAccessException.class);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM market_snapshot WHERE kind='DAILY' AND period_start=?")
                .param(day).query(Long.class).single()).isZero();
        jdbc.sql("DELETE FROM trend_daily WHERE trend_date=?").param(day).update();
        assertThat(aggregation.aggregate(Kind.DAILY, day)).isTrue();
        assertThatThrownBy(() -> aggregation.aggregate(Kind.WEEKLY, day)).isInstanceOf(IllegalArgumentException.class);
    }

    private long release(Player player, long genre, LocalDate day, int score, long revenue) {
        long song = jdbc.sql("SELECT id FROM song WHERE genre_id=? ORDER BY unlock_order LIMIT 1")
                .param(genre).query(Long.class).single();
        Timestamp time = Timestamp.from(day.atStartOfDay(SEOUL).toInstant());
        var production = new GeneratedKeyHolder();
        jdbc.sql("""
                INSERT INTO production (agency_id, genre_id, target_song_id, status, cost, started_at, ends_at)
                VALUES (?, ?, ?, 'RELEASED', 0, ?, ?)
                """).params(player.agencyId(), genre, song, time, time).update(production);
        var release = new GeneratedKeyHolder();
        jdbc.sql("""
                INSERT INTO `release` (production_id, agency_id, genre_id, cover_key, filled_sessions,
                  score, revenue, unlock_passed, released_at)
                VALUES (?, ?, ?, 'test', 4, ?, ?, FALSE, ?)
                """).params(production.getKey().longValue(), player.agencyId(), genre, score, revenue, time)
                .update(release);
        return release.getKey().longValue();
    }
}
