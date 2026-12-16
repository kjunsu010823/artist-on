package com.musictycoon.artist;

import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;

/** Keep one place free per leading bid until it is either outbid or converted to a member.
 * Writers check this under the agency lock. No second reservation table to reconcile at close. */
public final class OfficeRoster {
    private OfficeRoster() {}

    record Limits(int capacity, int maxCapacity) {}

    static Limits limits(GameConfig config, int level) {
        String[] sizes = config.get("facility.office.capacity").split(",");
        return new Limits(Integer.parseInt(sizes[level - 1].trim()), Integer.parseInt(sizes[sizes.length - 1].trim()));
    }

    public static int capacity(GameConfig config, int level) {
        return limits(config, level).capacity();
    }

    public static int reserved(JdbcClient jdbc, long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM bid WHERE agency_id = ? AND status = 'TOP'")
                .param(agencyId).query(Integer.class).single();
    }
}
