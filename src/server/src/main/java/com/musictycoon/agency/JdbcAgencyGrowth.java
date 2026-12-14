package com.musictycoon.agency;

import java.math.BigDecimal;

import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
class JdbcAgencyGrowth implements AgencyGrowth {
    private final JdbcClient jdbc;
    private final GameConfig config;

    JdbcAgencyGrowth(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    @Override
    @Transactional
    public void addExp(long agencyId, int exp) {
        if (exp < 0) throw new IllegalArgumentException("Experience gain must be non-negative");
        int current = jdbc.sql("SELECT exp FROM agency WHERE id = ? FOR UPDATE")
                .param(agencyId).query(Integer.class).single();
        int total = Math.addExact(current, exp);
        int level = 0;
        for (String threshold : config.get("agency.level.exp").split(",")) {
            if (total < Integer.parseInt(threshold.trim())) break;
            level++;
        }
        jdbc.sql("UPDATE agency SET exp = ?, level = GREATEST(level, ?) WHERE id = ?")
                .params(total, level, agencyId).update();
    }

    @Override
    public BigDecimal revenueMultiplier(long agencyId) {
        int level = jdbc.sql("SELECT level FROM agency WHERE id = ?")
                .param(agencyId).query(Integer.class).single();
        BigDecimal step = config.getDecimal("agency.revenue.step");
        return BigDecimal.ONE.add(step.multiply(BigDecimal.valueOf(level - 1L)));
    }
}
