package com.musictycoon.agency.hub;

import java.sql.SQLException;

/** Both servers resolve the current player from their own authenticated request. */
public interface HubHudService {
    record Hud(long balance, long unclaimedMail, long notifications) {}

    Hud read() throws SQLException;
}
