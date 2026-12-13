package com.musictycoon.agency;

import com.musictycoon.production.ProductionQuery;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;

@Service
class JdbcBoothService implements BoothService {
    private final JdbcClient jdbc;
    private final FacilityQuery facilities;
    private final ProductionQuery productions;

    JdbcBoothService(JdbcClient jdbc, FacilityQuery facilities, ProductionQuery productions) {
        this.jdbc = jdbc;
        this.facilities = facilities;
        this.productions = productions;
    }

    @Override
    public boolean hasFree(long agencyId) {
        int capacity = facilities.studio(agencyId).boothCount();
        long occupied = productions.countBoothUse(agencyId);
        if (occupied >= capacity) return false;
        long deliveries = jdbc.sql("""
                        SELECT COUNT(*) FROM gig_assignment a JOIN gig g ON g.id = a.gig_id
                        WHERE a.agency_id = ? AND a.status = 'IN_PROGRESS' AND g.uses_booth = TRUE
                        """).param(agencyId).query(Long.class).single();
        return occupied + deliveries < capacity;
    }
}
