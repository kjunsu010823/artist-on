package com.musictycoon.artist;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

@Service
class JdbcArtistLock implements ArtistLock {
    private final JdbcClient jdbc;

    JdbcArtistLock(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    @Override
    public boolean occupy(long artistId, WorkStatus status) {
        // Unsigned candidates and auction lots also have IDLE status.
        return jdbc.sql("""
                        UPDATE artist SET status = ?
                        WHERE id = ? AND owner_agency_id IS NOT NULL AND status = 'IDLE'
                        """).params(status.name(), artistId).update() == 1;
    }

    @Override
    public void free(long artistId) {
        jdbc.sql("""
                        UPDATE artist SET status = 'IDLE'
                        WHERE id = ? AND status IN ('TRAINING', 'PRODUCING', 'ON_GIG')
                        """).param(artistId).update();
    }
}
