package com.musictycoon.hubpreview;

import java.sql.SQLException;
import javax.sql.DataSource;

import com.musictycoon.agency.hub.HubAccountIdentity;
import com.musictycoon.agency.hub.HubHudService;
import jakarta.servlet.http.HttpServletRequest;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Service;
import org.springframework.web.server.ResponseStatusException;

/** Uses the local preview's read-only account and isolated fixture database. */
@Service
class PreviewHudService implements HubHudService {
    private final DataSource dataSource;
    private final HubAccountIdentity identity;
    private final HttpServletRequest request;

    PreviewHudService(DataSource dataSource, HubAccountIdentity identity, HttpServletRequest request) {
        this.dataSource = dataSource;
        this.identity = identity;
        this.request = request;
    }

    @Override
    public Hud read() throws SQLException {
        long userId = identity.userId(request.getUserPrincipal())
                .orElseThrow(() -> new ResponseStatusException(HttpStatus.UNAUTHORIZED));
        String sql = """
                SELECT a.currency,
                       (SELECT COUNT(*) FROM mail m WHERE m.agency_id = a.id AND m.claimed_at IS NULL
                        AND (m.expires_at IS NULL OR m.expires_at > CURRENT_TIMESTAMP)) AS unclaimed,
                       (SELECT COUNT(*) FROM notification n WHERE n.agency_id = a.id AND n.read_at IS NULL) AS unread
                FROM agency a JOIN user_account u ON u.id = a.user_id
                WHERE a.user_id = ? AND u.status = 'ACTIVE'
                """;
        try (var connection = dataSource.getConnection(); var statement = connection.prepareStatement(sql)) {
            statement.setLong(1, userId);
            try (var rows = statement.executeQuery()) {
                if (!rows.next()) throw new ResponseStatusException(HttpStatus.FORBIDDEN);
                // The read-only fixtures have no progression rules, capacity settings or activity feed.
                // Zero level and capacity keep those optional cards hidden in the preview.
                return new Hud(rows.getLong("currency"), rows.getLong("unclaimed"), rows.getLong("unread"),
                        null, 0, 0, 0, null, 0, 0, null, null, null);
            }
        }
    }
}
