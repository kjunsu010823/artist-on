package com.musictycoon.common.config;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.DriverManager;
import java.sql.SQLException;

import com.musictycoon.support.IntegrationTest;
import io.micrometer.core.instrument.MeterRegistry;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.SmartInitializingSingleton;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.boot.test.context.TestConfiguration;
import org.springframework.context.annotation.Bean;
import org.springframework.context.annotation.Import;
import org.springframework.core.io.ClassPathResource;
import org.springframework.jdbc.datasource.init.ScriptUtils;
import org.springframework.test.context.TestPropertySource;
import org.springframework.transaction.support.TransactionTemplate;
import org.testcontainers.mysql.MySQLContainer;

@TestPropertySource(properties = "game.rules.mode=local")
@Import(RuleSnapshotsTest.Install.class)
class RuleSnapshotsTest extends IntegrationTest {
    @TestConfiguration(proxyBeanMethods = false)
    static class Install {
        @Bean
        SmartInitializingSingleton installConfigRevision(MySQLContainer mysql) {
            return () -> {
                // Only the disposable MySQL test container uses this owner connection.
                try (var connection = DriverManager.getConnection(mysql.getJdbcUrl(), "root", mysql.getPassword())) {
                    ScriptUtils.executeSqlScript(connection, new ClassPathResource("db/optional/game-config-cache.sql"));
                } catch (SQLException e) {
                    throw new IllegalStateException(e);
                }
            };
        }
    }

    @Autowired MeterRegistry metrics;
    @Autowired TransactionTemplate transaction;

    @Test
    void hudUsesSnapshotsButSeesCommittedChangesOnTheVeryNextRequest() {
        Player player = newPlayer(500);
        double before = metrics.get("game.rules.local.hit").counter().count();
        assertThat(next(player)).isEqualTo(100);
        assertThat(metrics.get("game.rules.local.hit").counter().count()).isGreaterThan(before);
        String original = revision();
        transaction.executeWithoutResult(status -> {
            change("0,123,300,600,1000");
            assertThat(revision()).isNotEqualTo(original);
            status.setRollbackOnly();
        });
        assertThat(revision()).isEqualTo(original);
        assertThat(next(player)).isEqualTo(100);
        String values = jdbc.sql("SELECT `value` FROM game_config WHERE `key`='agency.level.exp'")
                .query(String.class).single();
        try {
            change("0,125,300,600,1000");
            assertThat(revision()).isNotEqualTo(original);
            assertThat(next(player)).isEqualTo(125);
        } finally {
            change(values);
        }
        assertThat(next(player)).isEqualTo(100);
    }

    private String revision() {
        return jdbc.sql("SELECT revision FROM game_config_revision WHERE singleton = 1").query(String.class).single();
    }

    private void change(String value) {
        jdbc.sql("UPDATE game_config SET `value`=? WHERE `key`='agency.level.exp'").param(value).update();
    }

    private int next(Player player) {
        Reply response = get("/api/v1/hub/hud", player.token());
        assertThat(response.status()).isEqualTo(200);
        return response.body().get("nextLevelExp").asInt();
    }
}
