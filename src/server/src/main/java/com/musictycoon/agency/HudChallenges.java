package com.musictycoon.agency;

import java.time.Duration;
import java.util.Optional;
import java.util.function.Supplier;

import com.github.benmanes.caffeine.cache.Cache;
import com.github.benmanes.caffeine.cache.Caffeine;
import com.musictycoon.production.ProductionQuery.Challenge;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.boot.context.event.ApplicationReadyEvent;
import org.springframework.context.event.EventListener;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/** Only the recommendation inputs, never the chosen action, available cash, or a payout. */
@Component
final class HudChallenges {
    record Key(long agency, int level, int artists, int reserved, int office, boolean released,
               String rules, String catalogue, String roster) {}
    record Facts(boolean hasCandidate, Optional<Challenge> score) {}
    record Entry(Key key, Facts facts) {}

    private final Cache<Long, Entry> scores;
    private final JdbcClient jdbc;
    private final Counter hits;
    private final Counter misses;

    HudChallenges(@Value("${game.hud.goal-cache:false}") boolean enabled,
                  @Value("${game.rules.mode:off}") String mode, JdbcClient jdbc, MeterRegistry registry) {
        if (enabled && !"local".equals(mode))
            throw new IllegalArgumentException("game.hud.goal-cache requires game.rules.mode=local");
        scores = enabled ? Caffeine.newBuilder().maximumSize(16384)
                .expireAfterAccess(Duration.ofMinutes(5)).build() : null;
        this.jdbc = jdbc;
        hits = registry.counter("game.hud.goal.hit");
        misses = registry.counter("game.hud.goal.miss");
    }

    @EventListener(ApplicationReadyEvent.class)
    void checkSchema() {
        if (!enabled()) return;
        int installed = jdbc.sql("""
                SELECT COUNT(*) FROM information_schema.triggers
                WHERE trigger_schema = DATABASE() AND action_timing = 'AFTER'
                  AND event_object_table IN ('song','genre','genre_session','artist','artist_skill','unlocked_song')
                  AND trigger_name = CONCAT('hud_goal_', event_object_table, '_', LOWER(event_manipulation))
                """).query(Integer.class).single();
        if (installed != 18)
            throw new IllegalStateException("Install db/optional/hud-goal-cache.sql before enabling HUD scores");
        jdbc.sql("SELECT revision FROM hud_goal_revision WHERE agency_id = 0").query(String.class).single();
    }

    boolean enabled() {
        return scores != null;
    }

    // The verified account is just a lookup hint. Validate the full key against one fresh SQL row.
    Entry hint(long userId) {
        return enabled() ? scores.getIfPresent(userId) : null;
    }

    Facts hit(Entry entry) {
        hits.increment();
        return entry.facts();
    }

    Facts find(long userId, Key key, Supplier<Facts> query) {
        if (!enabled() || key.rules() == null || key.catalogue() == null) return query.get();
        Entry entry = hint(userId);
        if (entry != null && entry.key().equals(key)) return hit(entry);
        misses.increment();
        Facts facts = query.get();
        // Uncommitted versions cannot match future reads after a rollback.
        scores.put(userId, new Entry(key, facts));
        return facts;
    }
}
