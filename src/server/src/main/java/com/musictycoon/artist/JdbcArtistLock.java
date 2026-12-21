package com.musictycoon.artist;

import com.musictycoon.wallet.IdleSettlement;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
@Transactional
class JdbcArtistLock implements ArtistLock {
    private final IdleSettlement idle;
    private final JdbcClient jdbc;

    JdbcArtistLock(IdleSettlement idle, JdbcClient jdbc) {
        this.idle = idle;
        this.jdbc = jdbc;
    }

    @Override
    public boolean occupy(long artistId, WorkStatus status) {
        idle.beforeAssignment(artistId);
        // Unsigned candidates and auction lots also have IDLE status.
        return jdbc.sql("""
                        UPDATE artist SET status = ?
                        WHERE id = ? AND owner_agency_id IS NOT NULL AND status = 'IDLE'
                        """).params(status.name(), artistId).update() == 1;
    }

    @Override
    public void free(long artistId) {
        idle.beforeAssignment(artistId);
        jdbc.sql("""
                        UPDATE artist SET status = 'IDLE'
                        WHERE id = ? AND status IN ('TRAINING', 'PRODUCING', 'ON_GIG')
                        """).param(artistId).update();
    }
}
