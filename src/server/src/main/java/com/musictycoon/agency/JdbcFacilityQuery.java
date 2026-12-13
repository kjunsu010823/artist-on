package com.musictycoon.agency;

import java.math.BigDecimal;

import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

@Repository
class JdbcFacilityQuery implements FacilityQuery {
    private final JdbcClient jdbc;
    private final GameConfig config;

    JdbcFacilityQuery(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    @Override
    public Studio studio(long agencyId) {
        int level = jdbc.sql("SELECT level FROM facility WHERE agency_id = ? AND type = 'STUDIO'")
                .param(agencyId).query(Integer.class).optional().orElse(1);
        return new Studio(Integer.parseInt(atLevel("facility.studio.booths", level)),
                new BigDecimal(atLevel("facility.studio.time", level)));
    }

    private String atLevel(String key, int level) {
        String[] values = config.get(key).split(",");
        return values[Math.clamp(level, 1, values.length) - 1].trim();
    }
}
