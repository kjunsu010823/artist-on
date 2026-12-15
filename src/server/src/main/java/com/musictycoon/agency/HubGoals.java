package com.musictycoon.agency;

import java.util.Optional;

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
    record Agency(long id, int level, int exp, int[] levelExp, long balance, int artists, int taken, int capacity,
                  int officeLevel, boolean guideRunning) {}

    private final ProductionQuery productions;
    private final FacilityRules facilities;
    private final GameConfig config;

    HubGoals(ProductionQuery productions, FacilityRules facilities, GameConfig config) {
        this.productions = productions;
        this.facilities = facilities;
        this.config = config;
    }

    Goal next(Agency a, Optional<Active> active) {
        if (a.guideRunning() && !productions.hasReleased(a.id())) return null;
        Optional<Challenge> next = productions.nextChallenge(a.id());
        if (next.isEmpty()) return null;
        if (a.artists() == 0 && active.isEmpty()) return new Goal(Code.FIRST_RECRUIT, 0, BAND, 0, null, 0);
        if (active.isPresent()) {
            Active song = active.get();
            return new Goal(song.done() ? Code.RELEASE : Code.RECORDING, song.parts(), BAND, 0, song.genreName(),
                    song.unlockOrder());
        }
        if (!productions.hasReleased(a.id())) return new Goal(Code.FIRST_SONG, 0, 0, 0, null, 0);

        if (a.artists() < BAND) {
            if (a.taken() < a.capacity()) return pay(a, new Goal(Code.RECRUIT, a.artists(), BAND, recruitCost(a), null, 0));
            Card office = facilities.card(Type.OFFICE, a.officeLevel(), false);
            if (office.next() != null)
                return a.level() < office.requiredLevel()
                        ? new Goal(Code.AGENCY_LEVEL, a.exp(), a.levelExp()[office.requiredLevel() - 1], 0, null, 0)
                        : pay(a, new Goal(Code.UPGRADE_OFFICE, a.capacity(), office.next().capacity(), office.cost(), null, 0));
        }

        Challenge song = next.get();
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
