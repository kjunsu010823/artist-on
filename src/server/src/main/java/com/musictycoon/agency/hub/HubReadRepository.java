package com.musictycoon.agency.hub;

import java.sql.ResultSet;
import java.sql.SQLException;
import java.util.ArrayList;
import java.util.List;
import java.util.Optional;
import javax.sql.DataSource;

import org.springframework.stereotype.Repository;

@Repository
public class HubReadRepository {
    public record Hud(long balance, long unclaimedMail, long notifications) {}
    public record Candidate(long id, String name, long cost, int requiredLevel) {}
    public record Genre(long id, String name, List<String> sessions) {}

    private final DataSource dataSource;

    public HubReadRepository(DataSource dataSource) {
        this.dataSource = dataSource;
    }

    public Optional<Hud> hud(long userId) throws SQLException {
        return read(userId, """
                SELECT a.currency,
                       (SELECT COUNT(*) FROM mail m WHERE m.agency_id = a.id AND m.claimed_at IS NULL) AS unclaimed,
                       (SELECT COUNT(*) FROM notification n WHERE n.agency_id = a.id AND n.read_at IS NULL) AS unread
                FROM agency a JOIN user_account u ON u.id = a.user_id
                WHERE a.user_id = ? AND u.status = 'ACTIVE'
                """, r -> new Hud(r.getLong("currency"), r.getLong("unclaimed"), r.getLong("unread")));
    }

    public Optional<List<Candidate>> candidates(long userId) throws SQLException {
        // Keep the agency row when there are no available candidates. A missing agency must be denied.
        return read(userId, """
                SELECT c.id, artist.name, c.cost, c.required_level
                FROM agency a JOIN user_account u ON u.id = a.user_id
                LEFT JOIN (recruit_candidate c JOIN artist ON artist.id = c.artist_id AND artist.owner_agency_id IS NULL)
                    ON c.agency_id = a.id AND c.status = 'OPEN'
                       AND (c.expires_at IS NULL OR c.expires_at > CURRENT_TIMESTAMP)
                WHERE a.user_id = ? AND u.status = 'ACTIVE'
                ORDER BY c.id
                """, rows -> {
            List<Candidate> items = new ArrayList<>();
            do {
                long id = rows.getLong("id");
                if (!rows.wasNull()) {
                    items.add(new Candidate(id, rows.getString("name"), rows.getLong("cost"),
                            rows.getInt("required_level")));
                }
            } while (rows.next());
            return items;
        });
    }

    public Optional<List<Genre>> productionGenres(long userId) throws SQLException {
        return read(userId, """
                SELECT g.id, g.name, s.name AS session_name
                FROM agency a JOIN user_account u ON u.id = a.user_id
                LEFT JOIN genre g ON g.released = TRUE
                LEFT JOIN genre_session gs ON gs.genre_id = g.id
                LEFT JOIN session s ON s.id = gs.session_id
                WHERE a.user_id = ? AND u.status = 'ACTIVE'
                ORDER BY g.sort_order, g.id, gs.slot_order
                """, rows -> {
            List<Genre> items = new ArrayList<>();
            Genre current = null;
            do {
                long id = rows.getLong("id");
                if (rows.wasNull()) continue;
                if (current == null || current.id() != id) {
                    current = new Genre(id, rows.getString("name"), new ArrayList<>());
                    items.add(current);
                }
                String session = rows.getString("session_name");
                if (session != null) current.sessions().add(session);
            } while (rows.next());
            return items;
        });
    }

    @FunctionalInterface
    private interface ReadRows<T> {
        T from(ResultSet rows) throws SQLException;
    }

    private <T> Optional<T> read(long userId, String sql, ReadRows<T> mapping) throws SQLException {
        try (var connection = dataSource.getConnection(); var statement = connection.prepareStatement(sql)) {
            statement.setLong(1, userId);
            try (var rows = statement.executeQuery()) {
                return rows.next() ? Optional.of(mapping.from(rows)) : Optional.empty();
            }
        }
    }
}
