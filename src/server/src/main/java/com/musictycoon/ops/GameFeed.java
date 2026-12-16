package com.musictycoon.ops;

import java.sql.Timestamp;
import java.time.Instant;
import java.util.ArrayDeque;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.Deque;
import java.util.LinkedHashSet;
import java.util.List;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;

/**
 * Turns new rows into a live feed of what players do. It follows the ids of the tables the game already writes, so
 * no game feature has to publish events. An insert can commit after a higher id, so each poll looks back a little and
 * skips what it has already sent.
 */
@Component
class GameFeed {
    /**
     * @param kind SIGN_UP, AGENCY, MONEY (with the ledger reason), RELEASE, UNLOCK, ENDING, BID, SANCTION
     * @param text what it is about: a ledger reason, a song title, an artist name or a sanction kind
     */
    record Event(String key, String kind, Instant at, Long userId, String agency, String text, Long amount, Integer score) {}

    private static final int LOOK_BACK = 50;
    private static final int KEPT = 300;

    private final JdbcClient jdbc;
    private final Deque<Event> events = new ArrayDeque<>();
    private final LinkedHashSet<String> seen = new LinkedHashSet<>();
    private long user = -1;
    private long agency;
    private long ledger;
    private long release;
    private long bid;
    private long sanction;

    GameFeed(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    /** New events since the last poll, oldest first. The first poll loads recent history and returns nothing. */
    synchronized List<Event> poll() {
        boolean first = user < 0;
        if (first) {
            user = max("user_account");
            agency = max("agency");
            ledger = max("currency_ledger");
            release = max("`release`");
            bid = max("bid");
            sanction = max("account_sanction");
        }
        List<Event> found = new ArrayList<>();
        user = follow(found, user, """
                SELECT u.id, u.created_at, u.id, NULL, u.provider, NULL, NULL FROM user_account u
                WHERE u.id > ? ORDER BY u.id LIMIT 300
                """, "SIGN_UP");
        agency = follow(found, agency, """
                SELECT a.id, a.created_at, a.user_id, a.name, a.name, NULL, NULL FROM agency a
                WHERE a.id > ? ORDER BY a.id LIMIT 300
                """, "AGENCY");
        ledger = follow(found, ledger, """
                SELECT l.id, l.created_at, a.user_id, a.name, l.reason, l.delta, NULL
                FROM currency_ledger l JOIN agency a ON a.id = l.agency_id
                WHERE l.id > ? AND l.reason NOT IN ('RELEASE_REVENUE', 'BID_HOLD', 'START_FUNDS') ORDER BY l.id LIMIT 300
                """, "MONEY");
        release = follow(found, release, """
                SELECT r.id, r.released_at, a.user_id, a.name, s.title, r.revenue, r.score
                FROM `release` r JOIN agency a ON a.id = r.agency_id JOIN production p ON p.id = r.production_id
                JOIN song s ON s.id = p.target_song_id WHERE r.id > ? ORDER BY r.id LIMIT 300
                """, "RELEASE");
        // An unlocked song has no id of its own; it belongs to exactly one release.
        follow(found, release, """
                SELECT r.id, r.released_at, a.user_id, a.name, s.title, NULL, NULL
                FROM unlocked_song k JOIN `release` r ON r.id = k.release_id JOIN agency a ON a.id = k.agency_id
                JOIN song s ON s.id = k.song_id WHERE r.id > ? ORDER BY r.id LIMIT 300
                """, "UNLOCK");
        bid = follow(found, bid, """
                SELECT b.id, b.created_at, a.user_id, a.name, t.name, b.amount, NULL
                FROM bid b JOIN agency a ON a.id = b.agency_id JOIN auction_lot l ON l.id = b.lot_id
                JOIN artist t ON t.id = l.artist_id WHERE b.id > ? ORDER BY b.id LIMIT 300
                """, "BID");
        sanction = follow(found, sanction, """
                SELECT s.id, s.created_at, s.user_id, a.name, s.kind, NULL, NULL
                FROM account_sanction s LEFT JOIN agency a ON a.user_id = s.user_id
                WHERE s.id > ? ORDER BY s.id LIMIT 300
                """, "SANCTION");
        found.sort(Comparator.comparing(Event::at));
        for (Event e : found) {
            if (events.size() >= KEPT) events.removeFirst();
            events.addLast(e);
        }
        while (seen.size() > 20_000) seen.remove(seen.iterator().next());
        return first ? List.of() : found;
    }

    private long follow(List<Event> out, long from, String sql, String kind) {
        long[] last = {from};
        jdbc.sql(sql).param(Math.max(0, from - LOOK_BACK)).query(rs -> {
            long id = rs.getLong(1);
            last[0] = Math.max(last[0], id);
            String key = kind + ":" + id;
            if (!seen.add(key)) return;
            Timestamp at = rs.getTimestamp(2);
            long userId = rs.getLong(3);
            out.add(new Event(key, kind, at == null ? Instant.now() : at.toInstant(), rs.wasNull() ? null : userId,
                    rs.getString(4), rs.getString(5), rs.getObject(6, Long.class), rs.getObject(7, Integer.class)));
        });
        return last[0];
    }

    private long max(String table) {
        return jdbc.sql("SELECT COALESCE(MAX(id), 0) FROM " + table).query(Long.class).single();
    }

    synchronized List<Event> recent() {
        return List.copyOf(events);
    }
}
