package com.musictycoon.agency;

import java.math.BigDecimal;
import java.util.Locale;

import com.musictycoon.common.config.GameConfig;
import org.springframework.stereotype.Component;

/** FR-002. The board and the features using a room share the same per-level effects. */
@Component
class FacilityRules {
    enum Type { OFFICE, PRACTICE, STUDIO }

    record Effect(int capacity, BigDecimal multiplier) {}
    record Card(Type type, int level, int maxLevel, int requiredLevel, long cost, boolean trainingBlocked,
                Effect current, Effect next) {}

    private record Effects(String[] capacities, String[] multipliers) {
        Effects {
            if (capacities.length == 0 || (multipliers != null && multipliers.length != capacities.length))
                throw new IllegalStateException("Inconsistent facility effects");
        }

        Effect at(int level) {
            if (level < 1 || level > capacities.length)
                throw new IllegalStateException("Missing settings for facility level " + level);
            int i = level - 1;
            return new Effect(Integer.parseInt(capacities[i].trim()),
                    multipliers == null ? BigDecimal.ONE : new BigDecimal(multipliers[i].trim()));
        }
    }

    private final GameConfig config;

    FacilityRules(GameConfig config) {
        this.config = config;
    }

    Card card(Type type, int level, boolean training) {
        Effects effects = effects(type);
        String prefix = "facility." + type.name().toLowerCase(Locale.ROOT);
        String[] costs = values(prefix + ".cost");
        String[] requirements = values(prefix + ".requiredLevel");
        int max = effects.capacities().length;
        if (costs.length != max || requirements.length != max)
            throw new IllegalStateException("Inconsistent upgrade settings for " + type);

        // The upgrade price and prerequisite belong to the destination level.
        boolean upgrade = level < max;
        int required = upgrade ? Integer.parseInt(requirements[level].trim()) : 0;
        long cost = upgrade ? Long.parseLong(costs[level].trim()) : 0;
        return new Card(type, level, max, required, cost, type == Type.PRACTICE && training,
                effects.at(level), upgrade ? effects.at(level + 1) : null);
    }

    Effect current(Type type, int level) {
        Effects effects = effects(type);
        return effects.at(Math.clamp(level, 1, effects.capacities().length));
    }

    private Effects effects(Type type) {
        return switch (type) {
            case OFFICE -> new Effects(values("facility.office.capacity"), null);
            case PRACTICE -> new Effects(values("facility.practice.seats"), values("facility.practice.efficiency"));
            case STUDIO -> new Effects(values("facility.studio.booths"), values("facility.studio.time"));
        };
    }

    private String[] values(String key) {
        return config.get(key).split(",", -1);
    }
}
