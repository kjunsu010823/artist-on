package com.musictycoon.artist;

import com.musictycoon.common.config.GameConfig;
import org.springframework.jdbc.core.simple.JdbcClient;

/** Keep one place free per leading bid until it is either outbid or converted to a member.
 * Writers check this under the agency lock. No second reservation table to reconcile at close. */
public final class OfficeRoster {
    private OfficeRoster() {}

    public static int capacity(GameConfig config, int level) {
        String[] sizes = config.get("facility.office.capacity").split(",");
        return Integer.parseInt(sizes[level - 1].trim());
    }

    public static int pending(JdbcClient jdbc,long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM mail WHERE agency_id=? AND type='AUCTION_WON' AND claimed_at IS NULL")
                .param(agencyId).query(Integer.class).single();
    }

    public static int reserved(JdbcClient jdbc, long agencyId) {
        return jdbc.sql("SELECT COUNT(*) FROM bid WHERE agency_id = ? AND status = 'TOP'")
                .param(agencyId).query(Integer.class).single()+pending(jdbc,agencyId);
    }
}
