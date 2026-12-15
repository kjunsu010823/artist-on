package com.musictycoon.artist;

import java.time.Instant;
import java.util.HashMap;
import java.util.Map;

import org.springframework.jdbc.core.simple.JdbcClient;

/** Timers are display hints only. Zero seconds does not release a member awaiting a song release. */
public final class ArtistSchedule {
    private ArtistSchedule() {}

    public static Map<Long, Integer> remaining(JdbcClient jdbc, long agencyId, Instant now) {
        Map<Long, Integer> seconds = new HashMap<>();
        jdbc.sql("""
                SELECT a.id, COALESCE(t.ends_at, g.ends_at, p.ends_at) AS ends_at
                FROM artist a
                LEFT JOIN training t ON t.active_artist_id = a.id
                LEFT JOIN gig_assignment g ON g.active_artist_id = a.id
                LEFT JOIN production p ON p.agency_id = a.owner_agency_id AND p.active_slot = 1
                    AND a.status = 'PRODUCING'
                WHERE a.owner_agency_id = ? AND a.status IN ('TRAINING', 'ON_GIG', 'PRODUCING')
                """).param(agencyId).query(row -> {
                    var end = row.getTimestamp("ends_at");
                    if (end != null) {
                        long left = end.toInstant().getEpochSecond() - now.getEpochSecond();
                        seconds.put(row.getLong("id"), Math.toIntExact(Math.max(0L, left)));
                    }
                });
        return seconds;
    }
}
