package com.musictycoon.agency;

import java.util.Optional;
import java.util.function.Supplier;

import com.musictycoon.agency.FacilityRules.Card;
import com.musictycoon.agency.FacilityRules.Type;
import com.musictycoon.agency.hub.HubHudService.Code;
import com.musictycoon.agency.hub.HubHudService.Goal;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.production.ProductionQuery;
import com.musictycoon.production.ProductionQuery.Active;
import com.musictycoon.production.ProductionQuery.Challenge;
import org.springframework.stereotype.Component;

/** The single next step on the Hub card (docs/03-screens/ui-redesign-detail.md 2.1). The first match wins. */
@Component
class HubGoals {
    private static final int BAND = 4;

    /** taken: members plus the places held for leading auction bids. levelExp: total experience where each level starts. */
    record Agency(long id, int rawLevel, int exp, int[] levelExp, long balance, int artists, int taken, int capacity,
                  int officeLevel, boolean guideRunning, boolean hasReleased) {
        int level() { return Math.clamp(rawLevel, 1, levelExp.length); }
    }

    private final ProductionQuery productions;
    private final FacilityRules facilities;
    private final GameConfig config;
    private final HudChallenges challenges;

    HubGoals(ProductionQuery productions, FacilityRules facilities, GameConfig config, HudChallenges challenges) {
        this.challenges = challenges;
        this.productions = productions;
        this.facilities = facilities;
        this.config = config;
    }

    Goal next(Agency a, Optional<Active> active, long userId, HudChallenges.Key key) {
        if (a.guideRunning() && !a.hasReleased()) return null;
        // A small full office may also need a score when the office has no upgrade left.
        // Keep that uncommon branch lazy. Never cache an incomplete score for this state.
        if (active.isEmpty() && challenges.enabled() && key.catalogue() != null
                && (a.artists() >= BAND || a.taken() < a.capacity() || !a.hasReleased()
                    || facilities.card(Type.OFFICE, a.officeLevel(), false).next() != null)) {
            var facts = challenges.find(userId, key, () -> {
                var next = productions.nextCandidate(a.id());
                var score = a.artists() >= BAND && a.hasReleased()
                        ? next.map(c -> c.evaluate(a.rawLevel())) : Optional.<Challenge>empty();
                return new HudChallenges.Facts(next.isPresent(), score);
            });
            return cached(a, facts);
        }
        var next = productions.nextCandidate(a.id());
        if (next.isEmpty()) return null;
        return choose(a, active, () -> next.get().evaluate(a.rawLevel()));
    }

    Goal cached(Agency a, HudChallenges.Facts facts) {
        if ((a.guideRunning() && !a.hasReleased()) || !facts.hasCandidate()) return null;
        return choose(a, Optional.empty(), facts.score()::orElseThrow);
    }

    private Goal choose(Agency a, Optional<Active> active, Supplier<Challenge> score) {
        if (a.artists() == 0 && active.isEmpty()) return new Goal(Code.FIRST_RECRUIT, 0, BAND, 0, null, 0);
        if (active.isPresent()) {
            Active song = active.get();
            return new Goal(song.done() ? Code.RELEASE : Code.RECORDING, song.parts(), BAND, 0, song.genreName(),
                    song.unlockOrder());
        }
        if (!a.hasReleased()) return new Goal(Code.FIRST_SONG, 0, 0, 0, null, 0);

        if (a.artists() < BAND) {
            if (a.taken() < a.capacity()) return pay(a, new Goal(Code.RECRUIT, a.artists(), BAND, recruitCost(a), null, 0));
            Card office = facilities.card(Type.OFFICE, a.officeLevel(), false);
            if (office.next() != null)
                return a.level() < office.requiredLevel()
                        ? new Goal(Code.AGENCY_LEVEL, a.exp(), a.levelExp()[office.requiredLevel() - 1], 0, null, 0)
                        : pay(a, new Goal(Code.UPGRADE_OFFICE, a.capacity(), office.next().capacity(), office.cost(), null, 0));
        }

        return challenge(a, score.get());
    }

    private Goal challenge(Agency a, Challenge song) {
        if (song.bestScore() < song.neededScore()) {
            // No amount of training reaches the revenue target yet: the agency has to grow first.
            if (song.neededScore() > song.maxScore() && a.level() < a.levelExp().length)
                return new Goal(Code.AGENCY_LEVEL, a.exp(), a.levelExp()[a.level()], 0, song.genreName(), song.unlockOrder());
            return new Goal(Code.TRAIN, song.bestScore(), Math.min(song.neededScore(), song.maxScore()), 0,
                    song.genreName(), song.unlockOrder());
        }
        return pay(a, new Goal(Code.CHALLENGE, song.bestScore(), song.neededScore(), song.cost(), song.genreName(),
                song.unlockOrder()));
    }

    private static Goal pay(Agency a, Goal goal) {
        return a.balance() >= goal.cost() ? goal
                : new Goal(Code.EARN, a.balance(), goal.cost(), goal.cost(), goal.genreName(), goal.unlockOrder());
    }

    /** The cheapest offer on the recruitment board. Prices follow the roster size, as in PaidRecruitPool.price. */
    private long recruitCost(Agency a) {
        String[] costs = config.get("artist.recruit.c.cost").split(",");
        return Long.parseLong(costs[Math.clamp(a.artists() - 1, 0, costs.length - 1)].trim());
    }
}
