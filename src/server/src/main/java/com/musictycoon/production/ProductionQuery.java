package com.musictycoon.production;

/** Read-only facts about productions for other features. */
public interface ProductionQuery {
    /** Productions of this agency that hold a recording booth right now (status IN_PROGRESS). Used by BoothService. */
    long countBoothUse(long agencyId);
}
