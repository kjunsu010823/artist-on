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
    void migrationsBuildAll32TablesAndTheMusicMaster() {
        long tables = jdbc.sql("""
                        SELECT COUNT(*) FROM information_schema.tables
                        WHERE table_schema = DATABASE() AND table_name <> 'flyway_schema_history'
                        """).query(Long.class).single();
        assertThat(tables).isEqualTo(32);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM genre_session").query(Long.class).single()).isEqualTo(8);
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
        KeyHolder song = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO song (genre_id, unlock_order, title, required_score, required_revenue, full_mix_key)
                        VALUES (?, ?, '테스트 곡', 66, 650, 'mix/test.ogg')
                        """)
                .params(genre, 1).update(song);
        KeyHolder production = new GeneratedKeyHolder();
        Timestamp ends = Timestamp.from(clock.instant().plus(Duration.ofMinutes(6)));
        jdbc.sql("INSERT INTO production (agency_id, genre_id, target_song_id, cost, ends_at) VALUES (?, ?, ?, 320, ?)")
                .params(agency, genre, song.getKey().longValue(), ends).update(production);

        assertThat(productions.countBoothUse(agency)).isEqualTo(1);
        jdbc.sql("UPDATE production SET status = 'DONE' WHERE id = ?").param(production.getKey().longValue()).update();
        assertThat(productions.countBoothUse(agency)).isZero();
    }

    private static List<String> names(JsonNode array) {
        return array.valueStream().map(JsonNode::asString).toList();
    }
}
