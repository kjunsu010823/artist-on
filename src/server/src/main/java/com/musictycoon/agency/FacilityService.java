package com.musictycoon.agency;

import java.util.Arrays;
import java.util.EnumMap;
import java.util.List;

import com.musictycoon.agency.FacilityRules.Card;
import com.musictycoon.agency.FacilityRules.Type;
import com.musictycoon.artist.TrainingCompletion;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.wallet.WalletService;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
class FacilityService {
    record Board(int agencyLevel, long balance, List<Card> facilities) {}

    private final JdbcClient jdbc;
    private final FacilityRules rules;
    private final WalletService wallet;
    private final TrainingCompletion training;
    private final GigCompletion gigs;

    FacilityService(JdbcClient jdbc, FacilityRules rules, WalletService wallet, TrainingCompletion training, GigCompletion gigs) {
        this.jdbc = jdbc;
        this.rules = rules;
        this.wallet = wallet;
        this.training = training;
        this.gigs = gigs;
    }

    @Transactional
    public Board board(long agencyId) {
        int agencyLevel = lockAndSettle(agencyId);
        return snapshot(agencyId, agencyLevel);
    }

    @Transactional
    public Board upgrade(long agencyId, Type type, int expectedLevel, long expectedCost) {
        int agencyLevel = lockAndSettle(agencyId);
        int level = jdbc.sql("SELECT level FROM facility WHERE agency_id = ? AND type = ? FOR UPDATE")
                .params(agencyId, type.name()).query(Integer.class).optional().orElse(1);
        if (level != expectedLevel)
            throw conflict("FACILITY_LEVEL_CHANGED", "시설 단계가 바뀌었어요. 다시 확인해 주세요.");

        Card card = rules.card(type, level, type == Type.PRACTICE && hasTraining(agencyId));
        if (card.next() == null)
            throw conflict("FACILITY_MAX_LEVEL", "이미 최고 단계예요.");
        if (card.cost() != expectedCost)
            throw conflict("FACILITY_PRICE_CHANGED", "개선 비용이 바뀌었어요. 다시 확인해 주세요.");
        if (card.trainingBlocked())
            throw conflict("TRAINING_IN_PROGRESS", "모든 훈련이 끝나면 연습실을 개선할 수 있어요.");
        if (agencyLevel < card.requiredLevel())
            throw conflict("FACILITY_LEVEL_REQUIRED", "기획사 Lv." + card.requiredLevel() + "부터 개선할 수 있어요.");

        // Legacy agencies without a facility row use level 1 until their first upgrade.
        jdbc.sql("""
                        INSERT INTO facility (agency_id, type, level) VALUES (?, ?, ?)
                        ON DUPLICATE KEY UPDATE level = level + 1
                        """).params(agencyId, type.name(), level + 1).update();
        long id = jdbc.sql("SELECT id FROM facility WHERE agency_id = ? AND type = ?")
                .params(agencyId, type.name()).query(Long.class).single();
        wallet.spend(agencyId, card.cost(), "FACILITY_UPGRADE", new WalletService.Ref("facility", id));
        return snapshot(agencyId, agencyLevel);
    }

    private int lockAndSettle(long agencyId) {
        // Settlement locks this agency first. A gig payout may also unlock a new facility level.
        training.completeDue(agencyId);
        gigs.completeDue(agencyId);
        return jdbc.sql("SELECT level FROM agency WHERE id = ?").param(agencyId).query(Integer.class).single();
    }

    private Board snapshot(long agencyId, int agencyLevel) {
        var levels = new EnumMap<Type, Integer>(Type.class);
        jdbc.sql("SELECT type, level FROM facility WHERE agency_id = ?").param(agencyId)
                .query(rs -> {
                    levels.put(Type.valueOf(rs.getString(1)), rs.getInt(2));
                });
        boolean occupied = hasTraining(agencyId);
        List<Card> cards = Arrays.stream(Type.values())
                .map(type -> rules.card(type, levels.getOrDefault(type, 1), occupied)).toList();
        return new Board(agencyLevel, wallet.balance(agencyId), cards);
    }

    private boolean hasTraining(long agencyId) {
        return jdbc.sql("""
                        SELECT EXISTS(SELECT 1 FROM training t JOIN artist a ON a.id = t.artist_id
                                      WHERE a.owner_agency_id = ? AND t.status = 'IN_PROGRESS')
                        """).param(agencyId).query(Boolean.class).single();
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
