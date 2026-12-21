package com.musictycoon.market;

import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Component;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;

@Component
class VinylWallet {
    private final JdbcClient jdbc;

    VinylWallet(JdbcClient jdbc) {
        this.jdbc = jdbc;
    }

    long itemId() {
        return jdbc.sql("SELECT id FROM item WHERE code='VINYL'").query(Long.class).single();
    }

    int balance(long agencyId) {
        return jdbc.sql("SELECT quantity FROM item_inventory WHERE agency_id=? AND item_id=?")
                .params(agencyId,itemId()).query(Integer.class).optional().orElse(0);
    }

    /** All inventory changes serialize on the same agency row as mail claims and admin grants. */
    @Transactional(propagation=Propagation.MANDATORY)
    public int spend(long agencyId, int quantity) {
        if (quantity <= 0) throw new IllegalArgumentException("Vinyl cost must be positive");
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(agencyId).query(Long.class).single();
        int changed = jdbc.sql("""
                UPDATE item_inventory SET quantity=quantity-?
                WHERE agency_id=? AND item_id=? AND quantity>=?
                """).params(quantity,agencyId,itemId(),quantity).update();
        if (changed == 0)
            throw new ApiException(HttpStatus.CONFLICT,"INSUFFICIENT_VINYL","바이닐이 부족합니다.");
        return balance(agencyId);
    }
}
