package com.musictycoon.production;

import java.math.BigDecimal;
import java.math.RoundingMode;
import java.time.Duration;
import java.util.Arrays;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import org.springframework.stereotype.Component;

/** Numbers from game_config (economy.md draft) and the formulas of FR-006 that use them. */
@Component
class ProductionRules {
    private final GameConfig config;

    ProductionRules(GameConfig config) {
        this.config = config;
    }

    long cost(int parts) {
        return longs("production.cost")[parts - 1];
    }

    /** Base minutes for the part count times the studio multiplier, rounded to whole seconds. */
    Duration duration(int parts, BigDecimal studioMultiplier) {
        BigDecimal seconds = BigDecimal.valueOf(longs("production.minutes")[parts - 1] * 60)
                .multiply(studioMultiplier).setScale(0, RoundingMode.HALF_UP);
        return Duration.ofSeconds(seconds.longValueExact());
    }

    Duration tutorialDuration() {
        return Duration.ofSeconds(config.getLong("production.tutorial.seconds"));
    }

    /** Each filled part gives the base score plus its player's rank bonus, so adding a newcomer never lowers it. */
    int score(List<Integer> ranks) {
        int base = config.getInt("score.base");
        long[] bonus = longs("score.rank.bonus");
        return ranks.stream().mapToInt(rank -> base + (int) bonus[rank]).sum();
    }

    /** Recent releases of the same genre cut revenue by step each, up to max (D-13). */
    BigDecimal streakPenalty(long recentSameGenre) {
        BigDecimal penalty = config.getDecimal("streak.step").multiply(BigDecimal.valueOf(recentSameGenre));
        return penalty.min(config.getDecimal("streak.max"));
    }

    Duration streakWindow() {
        return Duration.ofMinutes(config.getLong("streak.window.minutes"));
    }

    long revenue(int score, BigDecimal agencyMultiplier, BigDecimal penalty) {
        return BigDecimal.valueOf(score)
                .multiply(BigDecimal.valueOf(config.getLong("revenue.per.point")))
                .multiply(agencyMultiplier)
                .multiply(BigDecimal.ONE.subtract(penalty))
                .setScale(0, RoundingMode.FLOOR)
                .longValueExact();
    }

    int scoreBase() {
        return config.getInt("score.base");
    }

    List<Integer> rankBonus() {
        return Arrays.stream(longs("score.rank.bonus")).mapToObj(v -> (int) v).toList();
    }

    long revenuePerPoint() {
        return config.getLong("revenue.per.point");
    }

    long cancelRefund(long cost) {
        return config.getDecimal("production.cancel.refund").multiply(BigDecimal.valueOf(cost))
                .setScale(0, RoundingMode.FLOOR).longValueExact();
    }

    int releaseArtistExp() {
        return config.getInt("release.artist.exp");
    }

    int coverCount() {
        return config.getInt("release.cover.count");
    }

    private long[] longs(String key) {
        return Arrays.stream(config.get(key).split(",")).map(String::trim).mapToLong(Long::parseLong).toArray();
    }
}
