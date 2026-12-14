package com.musictycoon.agency;

import com.musictycoon.agency.FacilityRules.Effect;
import com.musictycoon.agency.FacilityRules.Type;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Repository;

@Repository
class JdbcFacilityQuery implements FacilityQuery, PracticeQuery {
    private final JdbcClient jdbc;
    private final FacilityRules rules;

    JdbcFacilityQuery(JdbcClient jdbc, FacilityRules rules) {
        this.jdbc = jdbc;
        this.rules = rules;
    }

    @Override
    public Studio studio(long agencyId) {
        Effect effect = rules.current(Type.STUDIO, level(agencyId, Type.STUDIO));
        return new Studio(effect.capacity(), effect.multiplier());
    }

    @Override
    public Practice practice(long agencyId) {
        int level = level(agencyId, Type.PRACTICE);
        Effect effect = rules.current(Type.PRACTICE, level);
        return new Practice(level, effect.capacity(), effect.multiplier());
    }

    private int level(long agencyId, Type type) {
        return jdbc.sql("SELECT level FROM facility WHERE agency_id = ? AND type = ?")
                .params(agencyId, type.name()).query(Integer.class).optional().orElse(1);
    }
}
