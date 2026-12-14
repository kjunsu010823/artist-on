package com.musictycoon.production;

import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

@Repository
class JdbcProductionQuery implements ProductionQuery {
    private final JdbcClient jdbc;

    JdbcProductionQuery(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    @Override
    public long countBoothUse(long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM production WHERE agency_id = ? AND status = 'IN_PROGRESS'")
                .param(agencyId)
                .query(Long.class)
                .single();
    }
}
