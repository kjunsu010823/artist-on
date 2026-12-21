package com.musictycoon.production;

import java.time.Instant;
import java.util.Optional;

/** Read-only facts about productions for other features. */
public interface ProductionQuery {
    /** The song being recorded or waiting for its release. unlockOrder is 0 when that song is already unlocked. */
    record Active(String genreName, int unlockOrder, int parts, Instant startedAt, Instant endsAt, boolean done) {}

    /**
     * The next song to unlock. bestScore is the highest score the current members can reach with four parts, whatever
     * they are doing now. neededScore also covers the revenue target at the present agency level; it can exceed
     * maxScore, which means only a higher agency level helps.
     */
    record Challenge(String genreName, int unlockOrder, int bestScore, int neededScore, int maxScore, long cost) {}

    /** Productions of this agency that hold a recording booth right now (status IN_PROGRESS). Used by BoothService. */
    long countBoothUse(long agencyId);

    Optional<Active> active(long agencyId);

    /** Evaluate only when the HUD needs a score, in the same transaction as the candidate lookup. */
    @FunctionalInterface
    interface Candidate {
        Challenge evaluate(int agencyLevel);
    }

    /** Empty once every song of the released genres is unlocked. */
    Optional<Candidate> nextCandidate(long agencyId);
}
