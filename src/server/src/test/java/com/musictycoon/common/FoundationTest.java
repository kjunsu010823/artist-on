package com.musictycoon.common;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.sql.Timestamp;
import java.time.Duration;
import java.util.List;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.production.ProductionQuery;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import tools.jackson.databind.JsonNode;

class FoundationTest extends IntegrationTest {
    @Autowired
    GameConfig config;
    @Autowired
    ProductionQuery productions;

    @Test
    void migrationsBuildAllTablesAndTheMusicMaster() {
        long tables = jdbc.sql("""
                        SELECT COUNT(*) FROM information_schema.tables
                        WHERE table_schema = DATABASE() AND table_name <> 'flyway_schema_history'
                        """).query(Long.class).single();
        // 48 game and operations-console tables, ai_usage · ai_feedback (FR-021),
        // ai_install · ai_install_usage · ai_install_issue · ai_install_feedback (ARTIST ON AI, ai-manager.md 15)
        // Daily genre trends and the transactional period-completion ledger.
        // Nine Spring Batch metadata tables, including the three MySQL sequences.
        // Weekly reward settlement ledger and completion periods.
        // Four spotlight tables, five fan competition tables, and two reward/achievement tables.
        // Studio release and show delivery ledger plus listening cursors and weekly totals.
        // Auction presence and round-specific budget reservations.
        assertThat(tables).isEqualTo(83);
        assertThat(jdbc.sql("""
                SELECT table_name FROM information_schema.tables WHERE table_schema=DATABASE()
                """).query(String.class).list()).contains("spotlight_track", "weekly_spotlight", "spotlight_weight",
                "spotlight_ownership", "fan_policy", "encore_ticket", "fan_event", "fan_week", "fan_ranking", "fan_reward_tier", "fan_achievement", "studio_release", "studio_listener", "studio_listening",
                "auction_presence", "auction_budget");
        assertThat(jdbc.sql("SELECT COUNT(*) FROM genre_session").query(Long.class).single()).isEqualTo(8);
    }

    @Test
    void probesAndVersionAreOpenWithoutAToken() {
        // The container health check and the deploy smoke call these without a token (deploy/compose.prod.yaml).
        // Probes may be off outside the prod profile (404), but never refused (401).
        assertThat(get("/actuator/health/readiness", null).status()).isNotEqualTo(401);
        assertThat(get("/actuator/health/liveness", null).status()).isNotEqualTo(401);
        assertThat(get("/actuator/info", null).status()).isNotEqualTo(401);
        assertThat(get("/actuator/env", null).status()).isIn(401, 404);
    }

    @Test
    void hubShowsBothGenresWithTheirSlotOrder() {
        JsonNode created = post("/api/v1/auth/guest", null, null).body();
        createAgency(created.get("userId").asLong(), 0);
        JsonNode items = get("/api/v1/hub/production-genres", created.get("accessToken").asString()).body().get("items");

        assertThat(items.size()).isEqualTo(2);
        assertThat(items.get(0).get("name").asString()).isEqualTo("발라드");
        assertThat(names(items.get(0).get("sessions"))).containsExactly("보컬", "피아노", "스트링", "드럼");
        assertThat(names(items.get(1).get("sessions"))).containsExactly("보컬", "신스패드", "베이스", "드럼");
    }

    @Test
    void gameConfigReadsLiveValues() {
        jdbc.sql("INSERT INTO game_config (`key`, `value`) VALUES ('test.rate', ' 1.25 ')").update();
        assertThat(config.getDecimal("test.rate")).isEqualByComparingTo("1.25");
        assertThat(config.find("test.none")).isEmpty();
        assertThatThrownBy(() -> config.get("test.none")).isInstanceOf(IllegalStateException.class);
    }

    @Test
    void onlyRunningProductionsHoldABooth() {
        long agency = createAgency(createUser(), 0);
        long genre = jdbc.sql("SELECT id FROM genre WHERE code = 'BALLAD'").query(Long.class).single();
        long song = jdbc.sql("SELECT id FROM song WHERE genre_id = ? AND unlock_order = 1").param(genre)
                .query(Long.class).single();
        KeyHolder production = new GeneratedKeyHolder();
        Timestamp ends = Timestamp.from(clock.instant().plus(Duration.ofMinutes(6)));
        jdbc.sql("INSERT INTO production (agency_id, genre_id, target_song_id, cost, ends_at) VALUES (?, ?, ?, 320, ?)")
                .params(agency, genre, song, ends).update(production);

        assertThat(productions.countBoothUse(agency)).isEqualTo(1);
        jdbc.sql("UPDATE production SET status = 'DONE' WHERE id = ?").param(production.getKey().longValue()).update();
        assertThat(productions.countBoothUse(agency)).isZero();
    }

    private static List<String> names(JsonNode array) {
        return array.valueStream().map(JsonNode::asString).toList();
    }
}
