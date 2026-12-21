package com.musictycoon.agency;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.DriverManager;
import java.sql.SQLException;
import java.time.Duration;
import java.util.Map;
import java.util.concurrent.CountDownLatch;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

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
import tools.jackson.databind.JsonNode;

@TestPropertySource(properties = {"game.rules.mode=local", "game.hud.goal-cache=true"})
@Import(HudGoalCacheTest.Install.class)
class HudGoalCacheTest extends IntegrationTest {
    @TestConfiguration(proxyBeanMethods = false)
    static class Install {
        @Bean
        SmartInitializingSingleton installRevisions(MySQLContainer mysql) {
            return () -> {
                try (var connection = DriverManager.getConnection(mysql.getJdbcUrl(), "root", mysql.getPassword())) {
                    for (String name : new String[]{"game-config-cache", "hud-goal-cache"})
                        ScriptUtils.executeSqlScript(connection, new ClassPathResource("db/optional/" + name + ".sql"));
                } catch (SQLException e) {
                    throw new IllegalStateException(e);
                }
            };
        }
    }

    @Autowired MeterRegistry metrics;
    @Autowired TransactionTemplate transaction;

    @Test
    void warmedSnapshotsKeepEachOwnersLiveBalanceAndUnreadCountAndRespectSuspension() {
        Player first = band();
        Player second = band();
        JsonNode original = hud(first);
        JsonNode other = hud(second);
        double before = snapshots();
        assertThat(hud(first)).isEqualTo(original);
        assertThat(snapshots()).isEqualTo(before + 1);

        jdbc.sql("UPDATE agency SET currency = 123 WHERE id = ?").param(first.agencyId()).update();
        jdbc.sql("INSERT INTO notification (agency_id, type, message) VALUES (?, 'GIG_DONE', 'Gig')")
                .param(first.agencyId()).update();
        JsonNode fresh = hud(first);
        assertThat(fresh.get("balance").asLong()).isEqualTo(123);
        assertThat(fresh.get("notifications").asLong()).isEqualTo(original.get("notifications").asLong() + 1);
        assertThat(fresh.get("agencyName")).isEqualTo(original.get("agencyName"));
        assertThat(hud(second)).isEqualTo(other);
        assertThat(snapshots()).isEqualTo(before + 3);

        jdbc.sql("UPDATE user_account SET status = 'SUSPENDED' WHERE id = ?").param(first.userId()).update();
        Reply blocked = get("/api/v1/hub/hud", first.token());
        assertThat(blocked.status()).isEqualTo(403);
        assertThat(blocked.code()).isEqualTo("ACCOUNT_RESTRICTED");
        assertThat(snapshots()).isEqualTo(before + 3);
    }

    @Test
    void activeGigBypassesWarmedSnapshotAndConcurrentReadsPayExactlyOnce() throws Exception {
        Player player = band();
        JsonNode original = hud(player);
        double before = snapshots();
        assertThat(hud(player)).isEqualTo(original);
        assertThat(snapshots()).isEqualTo(before + 1);
        long artist = jdbc.sql("SELECT MIN(id) FROM artist WHERE owner_agency_id = ?")
                .param(player.agencyId()).query(Long.class).single();
        long gig = jdbc.sql("SELECT id FROM gig WHERE code = 'PART_TIME'").query(Long.class).single();
        Reply assigned = post("/api/v1/gigs", player.token(), "{\"artistId\":" + artist + ",\"gigId\":" + gig
                + ",\"expectedPay\":80,\"expectedMinutes\":10}");
        assertThat(assigned.status()).as("%s", assigned.body()).isBetween(200, 201);
        JsonNode active = hud(player);
        assertThat(active.get("activities").get(0).get("kind").asString()).isEqualTo("GIG");
        assertThat(active.get("balance")).isEqualTo(original.get("balance"));
        assertThat(snapshots()).isEqualTo(before + 1);

        clock.advance(Duration.ofMinutes(10));
        Player back = relogin(player);
        var start = new CountDownLatch(1);
        try (var callers = Executors.newVirtualThreadPerTaskExecutor()) {
            var first = callers.submit(() -> { start.await(); return hud(back); });
            var second = callers.submit(() -> { start.await(); return hud(back); });
            start.countDown();
            JsonNode paid = first.get(20, TimeUnit.SECONDS);
            assertThat(second.get(20, TimeUnit.SECONDS)).isEqualTo(paid);
            assertThat(paid.get("balance").asLong()).isEqualTo(original.get("balance").asLong() + 80);
            assertThat(paid.get("notifications").asLong()).isEqualTo(original.get("notifications").asLong() + 1);
            assertThat(paid.get("activities").size()).isZero();
        }
        assertThat(jdbc.sql("SELECT COUNT(*) FROM currency_ledger WHERE agency_id = ? AND reason = 'GIG_PAY'")
                .param(player.agencyId()).query(Integer.class).single()).isEqualTo(1);
    }

    @Test
    void smallBandUsesLiveUpgradeAndRecruitConditionsEvenWithACachedCandidate() {
        Player player = band();
        jdbc.sql("UPDATE artist SET status = 'DISCARDED' WHERE owner_agency_id = ? ORDER BY id DESC LIMIT 1")
                .param(player.agencyId()).update();
        jdbc.sql("UPDATE agency SET level = 2, exp = 100 WHERE id = ?").param(player.agencyId()).update();
        JsonNode original = hud(player);
        assertThat(original.get("goal").get("code").asString()).isEqualTo("UPGRADE_OFFICE");
        double before = snapshots();
        jdbc.sql("UPDATE agency SET currency = 0 WHERE id = ?").param(player.agencyId()).update();
        assertThat(hud(player).get("goal").get("code").asString()).isEqualTo("EARN");
        assertThat(snapshots()).isEqualTo(before + 1);
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'OFFICE', 2) ON DUPLICATE KEY UPDATE level = 2")
                .param(player.agencyId()).update();
        jdbc.sql("UPDATE agency SET currency = 600 WHERE id = ?").param(player.agencyId()).update();
        assertThat(hud(player).get("goal").get("code").asString()).isEqualTo("RECRUIT");
        assertThat(snapshots()).isEqualTo(before + 1);
        assertThat(hud(player).get("artistCapacity").asInt()).isEqualTo(4);
        assertThat(snapshots()).isEqualTo(before + 2);
    }

    @Test
    void snapshotSeesOnlyCommittedMoneyAndDoesNotWaitForAnUncommittedWrite() throws Exception {
        Player player = band();
        JsonNode previous = hud(player);
        double before = snapshots();
        var written = new CountDownLatch(1);
        var commit = new CountDownLatch(1);
        try (var threads = Executors.newVirtualThreadPerTaskExecutor()) {
            var writer = threads.submit(() -> transaction.executeWithoutResult(status -> {
                jdbc.sql("UPDATE agency SET currency = 123 WHERE id = ?").param(player.agencyId()).update();
                written.countDown();
                try {
                    assertThat(commit.await(20, TimeUnit.SECONDS)).isTrue();
                } catch (InterruptedException e) {
                    Thread.currentThread().interrupt();
                    throw new IllegalStateException(e);
                }
            }));
            try {
                assertThat(written.await(10, TimeUnit.SECONDS)).isTrue();
                assertThat(threads.submit(() -> hud(player)).get(10, TimeUnit.SECONDS)).isEqualTo(previous);
            } finally {
                commit.countDown();
            }
            writer.get(10, TimeUnit.SECONDS);
        }
        assertThat(hud(player).get("balance").asLong()).isEqualTo(123);
        assertThat(snapshots()).isEqualTo(before + 2);
    }

    private double snapshots() {
        return metrics.get("game.hud.snapshot").counter().count();
    }

    @Test
    void onlyCommittedSkillChangesInvalidateTheBandAndMoneyAlwaysComesFromTheCurrentRead() {
        Player player = band();
        long pianist = jdbc.sql("SELECT MAX(id) FROM artist WHERE owner_agency_id = ?")
                .param(player.agencyId()).query(Long.class).single();
        double misses = count("miss");
        JsonNode original = hud(player);
        assertThat(original.get("goal").get("code").asString()).isEqualTo("TRAIN");
        assertThat(count("miss")).isEqualTo(misses + 1);
        double hits = count("hit");
        transaction.executeWithoutResult(status -> {
            train(pianist);
            status.setRollbackOnly();
        });
        assertThat(hud(player)).isEqualTo(original);
        assertThat(count("hit")).isEqualTo(hits + 1);

        train(pianist);
        assertThat(hud(player).get("goal").get("code").asString()).isEqualTo("CHALLENGE");
        assertThat(count("miss")).isEqualTo(misses + 2);
        jdbc.sql("UPDATE agency SET currency = 319 WHERE id = ?").param(player.agencyId()).update();
        JsonNode poor = hud(player);
        assertThat(poor.get("balance").asLong()).isEqualTo(319);
        assertThat(poor.get("goal").get("code").asString()).isEqualTo("EARN");
        assertThat(count("hit")).isEqualTo(hits + 2);
    }

    @Test
    void catalogueAndPricingChangesApplyOnTheNextRequest() {
        Player player = band();
        long pianist = jdbc.sql("SELECT MAX(id) FROM artist WHERE owner_agency_id = ?")
                .param(player.agencyId()).query(Long.class).single();
        train(pianist);
        JsonNode original = hud(player).get("goal");
        assertThat(original.get("genreName").asString()).isEqualTo("발라드");
        assertThat(original.get("cost").asLong()).isEqualTo(320);
        long ballad = genreId("BALLAD");
        try {
            jdbc.sql("UPDATE genre SET name = '테스트 발라드' WHERE id = ?").param(ballad).update();
            assertThat(hud(player).get("goal").get("genreName").asString()).isEqualTo("테스트 발라드");
            jdbc.sql("UPDATE game_config SET `value`='100,180,250,400' WHERE `key`='production.cost'").update();
            assertThat(hud(player).get("goal").get("cost").asLong()).isEqualTo(400);
        } finally {
            jdbc.sql("UPDATE genre SET name = ? WHERE id = ?").params(original.get("genreName").asString(), ballad).update();
            jdbc.sql("UPDATE game_config SET `value`='100,180,250,320' WHERE `key`='production.cost'").update();
        }
        assertThat(hud(player).get("goal")).isEqualTo(original);
        jdbc.sql("""
                INSERT INTO unlocked_song (agency_id, song_id, release_id)
                SELECT r.agency_id, p.target_song_id, r.id FROM `release` r
                JOIN production p ON p.id = r.production_id WHERE r.agency_id = ?
                """).param(player.agencyId()).update();
        assertThat(hud(player).get("goal").get("genreName").asString()).isEqualTo("R&B");
    }

    @Test
    void transfersInvalidateBothOwnersButLeaveAnUnrelatedBandAlone() {
        Player first = band();
        Player second = band();
        Player third = band();
        long member = jdbc.sql("SELECT MAX(id) FROM artist WHERE owner_agency_id = ?")
                .param(first.agencyId()).query(Long.class).single();
        JsonNode expected = hud(first);
        hud(second);
        hud(third);
        String a = revision(first);
        String b = revision(second);
        String c = revision(third);
        jdbc.sql("UPDATE artist SET owner_agency_id = ? WHERE id = ?").params(second.agencyId(), member).update();
        assertThat(revision(first)).isNotEqualTo(a);
        assertThat(revision(second)).isNotEqualTo(b);
        assertThat(revision(third)).isEqualTo(c);
        jdbc.sql("UPDATE artist SET owner_agency_id = ? WHERE id = ?").params(first.agencyId(), member).update();
        double misses = count("miss");
        double hits = count("hit");
        assertThat(hud(first)).isEqualTo(expected);
        hud(second);
        hud(third);
        assertThat(count("miss")).isEqualTo(misses + 2);
        assertThat(count("hit")).isEqualTo(hits + 1);
    }

    private String revision(Player owner) {
        return jdbc.sql("SELECT revision FROM hud_goal_revision WHERE agency_id = ?")
                .param(owner.agencyId()).query(String.class).single();
    }

    private Player band() {
        Player player = newPlayer(1000);
        for (int i = 0; i < 4; i++) createArtist(player.agencyId(), Map.of("VOCAL", 120));
        jdbc.sql("""
                INSERT INTO production (agency_id, genre_id, target_song_id, status, cost, ends_at)
                SELECT ?, genre_id, id, 'RELEASED', 0, CURRENT_TIMESTAMP + INTERVAL 1 SECOND
                FROM song WHERE genre_id = ? AND unlock_order = 1
                """).params(player.agencyId(), genreId("BALLAD")).update();
        jdbc.sql("""
                INSERT INTO `release` (production_id, agency_id, genre_id, cover_key, filled_sessions, score,
                                       revenue, unlock_passed)
                SELECT id, agency_id, genre_id, 'cover/test', 4, 100, 1000, TRUE
                FROM production WHERE agency_id = ?
                """).param(player.agencyId()).update();
        return player;
    }

    private void train(long artist) {
        jdbc.sql("UPDATE artist_skill SET exp = 120 WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId("PIANO")).update();
    }

    private JsonNode hud(Player player) {
        Reply response = get("/api/v1/hub/hud", player.token());
        assertThat(response.status()).isEqualTo(200);
        return response.body();
    }

    private double count(String event) {
        return metrics.get("game.hud.goal." + event).counter().count();
    }
}
