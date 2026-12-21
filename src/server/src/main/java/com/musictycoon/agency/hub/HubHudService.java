package com.musictycoon.agency.hub;

import java.sql.SQLException;
import java.util.List;

/** Both servers resolve the current player from their own authenticated request. */
public interface HubHudService {
    /** Null fields are left out of the JSON: nextLevelExp at the top level, goal while the first guide runs and after the last unlock. */
    record Hud(long balance, long unclaimedMail, long notifications,
               String agencyName, int agencyLevel, int agencyExp, int levelStartExp, Integer nextLevelExp,
               int artistCount, int artistCapacity, List<Activity> activities, Goal goal, Idle idle) {}

    /** UI projection only. Spend checks always use a fresh server settlement. */
    record Idle(int goldPerMinute, int secondsToTick, int workTicks, int restTicks, int supportTicks,
                int dailyBill, int billCarry, boolean working) {}

    enum Kind { PRODUCTION, GIG, TRAINING }

    /** artistName is null for a production. title: genre, gig or session name. */
    record Activity(Kind kind, String artistName, String title, long totalSeconds, long remainingSeconds, boolean done) {}

    enum Code { FIRST_RECRUIT, RELEASE, RECORDING, FIRST_SONG, EARN, RECRUIT, AGENCY_LEVEL, UPGRADE_OFFICE, TRAIN, CHALLENGE }

    /** One next step. Unused numbers are 0 and genreName is null when no song is named. */
    record Goal(Code code, long have, long need, long cost, String genreName, int unlockOrder) {}

    Hud read() throws SQLException;
}
