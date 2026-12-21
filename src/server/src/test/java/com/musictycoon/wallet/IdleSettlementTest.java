package com.musictycoon.wallet;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.test.context.TestPropertySource;

@TestPropertySource(properties = "game.idle.enroll=true")
class IdleSettlementTest extends IntegrationTest {
    @Autowired IdleSettlement settlement;

    @Test
    void enrollmentWaitsForTutorialAndArtistAndNeverBackfillsOldAccountTime() {
        Player p = newPlayer(0);
        createArtist(p.agencyId(), Map.of());
        settlement.settle(p.agencyId());
        assertThat(enrolled(p)).isFalse();

        Player skipped = newPlayer(0);
        jdbc.sql("UPDATE agency SET tutorial_skipped_at = ? WHERE id = ?")
                .params(Timestamp.from(clock.instant()), skipped.agencyId()).update();
        settlement.settle(skipped.agencyId());
        assertThat(enrolled(skipped)).isFalse();
        long artist = createArtist(skipped.agencyId(), Map.of());
        clock.advance(Duration.ofDays(2));
        login(skipped);

        assertThat(through(skipped)).isEqualTo(clock.instant());
        assertThat(jdbc.sql("SELECT work_ticks FROM agency_settlement WHERE agency_id = ? AND artist_id = ?")
                .params(skipped.agencyId(), artist).query(Integer.class).single()).isEqualTo(25);
        assertThat(balance(skipped.agencyId())).isZero();
        assertThat(history(skipped)).isEmpty();
        assertThat(ledger(skipped)).isEmpty();
    }

    @Test
    void loginAndResumeCarryPartialTimeAndFractionalBillsAcrossRequests() {
        Player p = ready();
        Instant start = clock.instant();
        clock.advance(Duration.ofSeconds(29));
        login(p);
        assertThat(through(p)).isEqualTo(start);
        assertThat(history(p)).isEmpty();
        clock.advance(Duration.ofSeconds(1));
        login(p);
        assertThat(balance(p.agencyId())).isEqualTo(245);
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34));

        clock.advance(Duration.ofSeconds(30));
        assertThat(hud(p)).isEqualTo(489);
        assertThat(hud(p)).isEqualTo(489);
        assertThat(through(p)).isEqualTo(clock.instant());
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34), new Period(1, 0, 279, 35));
        assertThat(ledger(p)).containsExactly("IDLE_WORK:279", "IDLE_BILL:-34", "IDLE_WORK:279", "IDLE_BILL:-35");
    }

    @Test
    void simultaneousLoginsPayEachAgencyOnceEvenWhenTwoDevicesUseTheSameKey() throws Exception {
        Player p = ready();
        Player other = ready();
        clock.advance(Duration.ofMinutes(1));
        var players = List.of(p, other, p);
        var gate = new CyclicBarrier(players.size());
        try (var pool = Executors.newFixedThreadPool(players.size())) {
            var requests = players.stream().map(player -> pool.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                login(player);
                return null;
            })).toList();
            for (var request : requests) request.get(20, TimeUnit.SECONDS);
        }
        for (Player player : List.of(p, other)) {
            assertThat(balance(player.agencyId())).isEqualTo(489);
            assertThat(history(player)).containsExactly(new Period(2, 0, 558, 69));
            assertThat(ledger(player)).containsExactly("IDLE_WORK:558", "IDLE_BILL:-69");
        }
    }

    @Test
    void pendingIncomeFundsTrainingAndDuplicateAssignmentRollsBack() {
        Player p = ready();
        long artist = artistId(p);
        String request = """
                {"artistId":%d,"sessionId":%d,"expectedCost":50}
                """.formatted(artist, sessionId("VOCAL"));
        clock.advance(Duration.ofSeconds(30));
        Reply accepted = post("/api/v1/trainings", p.token(), request);
        assertThat(accepted.status()).isEqualTo(200);
        assertThat(accepted.body().get("balance").asLong()).isEqualTo(195);
        assertThat(accepted.body().get("active").get(0).get("artistId").asLong()).isEqualTo(artist);
        Instant enrolledAt = clock.instant();
        clock.advance(Duration.ofSeconds(30));
        assertThat(post("/api/v1/trainings", p.token(), request).code()).isEqualTo("ARTIST_BUSY");
        assertThat(through(p)).isEqualTo(enrolledAt);
        assertThat(balance(p.agencyId())).isEqualTo(195);
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34));
        assertThat(ledger(p)).containsExactly("IDLE_WORK:279", "IDLE_BILL:-34", "TRAINING_COST:-50");
        assertThat(jdbc.sql("SELECT COUNT(*) FROM training WHERE artist_id = ? AND status = 'IN_PROGRESS'")
                .param(artist).query(Integer.class).single()).isEqualTo(1);
    }

    @Test
    void unpaidAssignmentClosesThePreviousWorkingPeriodBeforeChangingStatus() {
        Player p = ready();
        long gig = jdbc.sql("SELECT id FROM gig WHERE code = 'PART_TIME'").query(Long.class).single();
        clock.advance(Duration.ofSeconds(30));
        Reply assigned = post("/api/v1/gigs", p.token(), """
                {"artistId":%d,"gigId":%d,"expectedPay":80,"expectedMinutes":10}
                """.formatted(artistId(p), gig));
        assertThat(assigned.status()).isEqualTo(200);
        assertThat(assigned.body().get("balance").asLong()).isEqualTo(245);
        clock.advance(Duration.ofSeconds(30));
        // The artist is occupied. Only the bill accrues while the gig is in progress.
        assertThat(hud(p)).isEqualTo(210);
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34), new Period(1, 0, 0, 35));
        assertThat(ledger(p)).containsExactly("IDLE_WORK:279", "IDLE_BILL:-34", "IDLE_BILL:-35");
    }

    @Test
    void mismatchedLedgerStopsFurtherPayoutsWithoutAdvancingTime() {
        Player p = ready();
        clock.advance(Duration.ofSeconds(30));
        settlement.settle(p.agencyId());
        Instant last = clock.instant();
        jdbc.sql("UPDATE agency SET currency = currency + 1000 WHERE id = ?").param(p.agencyId()).update();
        clock.advance(Duration.ofSeconds(30));
        assertThatThrownBy(() -> settlement.settle(p.agencyId())).isInstanceOf(IllegalStateException.class);
        assertThat(through(p)).isEqualTo(last);
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34));
        assertThat(ledger(p)).containsExactly("IDLE_WORK:279", "IDLE_BILL:-34");
    }

    @Test
    void unaffordableUpgradeRollsBackFacilityIncomeLedgerAndCheckpointTogether() {
        Player p = ready();
        jdbc.sql("UPDATE agency SET level = 2 WHERE id = ?").param(p.agencyId()).update();
        Instant start = clock.instant();
        clock.advance(Duration.ofSeconds(30));
        Reply denied = post("/api/v1/facilities/upgrade", p.token(), """
                {"type":"OFFICE","expectedLevel":1,"expectedCost":600}
                """);
        assertThat(denied.code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(jdbc.sql("SELECT COUNT(*) FROM facility WHERE agency_id = ?")
                .param(p.agencyId()).query(Integer.class).single()).isZero();
        assertThat(through(p)).isEqualTo(start);
        assertThat(history(p)).isEmpty();
        assertThat(ledger(p)).isEmpty();
        assertThat(balance(p.agencyId())).isZero();
        assertThat(hud(p)).isEqualTo(245);
        assertThat(history(p)).containsExactly(new Period(1, 0, 279, 34));
    }

    @Test
    void thirtyDayCapConsumesExcessTimeSoAnotherLoginCannotRecoverIt() {
        Player p = ready();
        clock.advance(Duration.ofDays(31));
        login(p);
        assertThat(through(p)).isEqualTo(clock.instant());
        List<Period> first = history(p);
        assertThat(first).hasSize(1);
        Period period = first.getFirst();
        assertThat(period.applied()).isEqualTo(30 * 2880);
        assertThat(period.skipped()).isEqualTo(2880);
        assertThat(period.earned()).isPositive();
        long net = period.earned() - period.paid();
        assertThat(balance(p.agencyId())).isEqualTo(net);
        login(p);
        assertThat(balance(p.agencyId())).isEqualTo(net);
        assertThat(history(p)).isEqualTo(first);
    }

    @Test
    void delayedCompletionStillResumesIncomeAfterTheScheduledEnd() {
        Player p = ready();
        long gig = jdbc.sql("SELECT id FROM gig WHERE code = 'PART_TIME'").query(Long.class).single();
        assertThat(post("/api/v1/gigs", p.token(), """
                {"artistId":%d,"gigId":%d,"expectedPay":80,"expectedMinutes":10}
                """.formatted(artistId(p), gig)).status()).isEqualTo(200);
        clock.advance(Duration.ofSeconds(630));
        // No scheduler ran. 20 busy ticks with no cash, then one work tick plus the original one-time gig.
        assertThat(hud(p)).isEqualTo(279 - 35 + 80);
        assertThat(history(p)).containsExactly(new Period(21, 0, 279, 35));
        assertThat(hud(p)).isEqualTo(324);
    }

    @Test
    void readOnlyQuoteDoesNotAdvanceTheClockOrWriteTheLedger() {
        Player p = ready();
        Instant start = through(p);
        clock.advance(Duration.ofSeconds(95));
        assertThat(settlement.preview(p.agencyId(), 0)).isEqualTo(837 - 104);
        assertThat(through(p)).isEqualTo(start);
        assertThat(ledger(p)).isEmpty();
        assertThat(hud(p)).isEqualTo(837 - 104);
        assertThat(through(p)).isEqualTo(start.plusSeconds(90));
    }

    @Test
    void aPositiveBalanceWithoutAnyLedgerCannotSeedAnIdleContract() {
        Player p = newPlayer(400);
        createArtist(p.agencyId(), Map.of());
        jdbc.sql("UPDATE agency SET tutorial_done_at = CURRENT_TIMESTAMP WHERE id=?").param(p.agencyId()).update();
        assertThatThrownBy(() -> settlement.settle(p.agencyId())).isInstanceOf(IdleSettlement.InvalidContract.class);
        assertThat(enrolled(p)).isFalse();
    }

    @Test
    void concurrentFirstVisitsForDifferentAgenciesDoNotGapLockTheCheckpointTable() throws Exception {
        var players = new java.util.ArrayList<Player>();
        for (int i = 0; i < 12; i++) {
            Player p = fundedPlayer(600);
            createArtist(p.agencyId(), Map.of());
            jdbc.sql("UPDATE agency SET tutorial_done_at = CURRENT_TIMESTAMP WHERE id=?").param(p.agencyId()).update();
            players.add(p);
        }
        var gate = new CyclicBarrier(players.size());
        try (var pool = Executors.newVirtualThreadPerTaskExecutor()) {
            var requests = players.stream().map(player -> pool.submit(() -> {
                gate.await(10, TimeUnit.SECONDS);
                settlement.settle(player.agencyId());
                return null;
            })).toList();
            for (var request : requests) request.get(20, TimeUnit.SECONDS);
        }
        for (Player p : players) {
            assertThat(enrolled(p)).isTrue();
            assertThat(history(p)).isEmpty();
            assertThat(balance(p.agencyId())).isEqualTo(600);
        }
    }

    private Player ready() {
        Player p = newPlayer(0);
        createArtist(p.agencyId(), Map.of());
        jdbc.sql("UPDATE agency SET tutorial_done_at = ? WHERE id = ?")
                .params(Timestamp.from(clock.instant()), p.agencyId()).update();
        settlement.settle(p.agencyId());
        assertThat(through(p)).isEqualTo(clock.instant());
        return p;
    }

    private void login(Player p) {
        Reply reply = post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"" + p.guestKey() + "\"}");
        assertThat(reply.status()).isEqualTo(200);
        assertThat(reply.body().get("userId").asLong()).isEqualTo(p.userId());
    }

    private long hud(Player p) {
        Reply reply = get("/api/v1/hub/hud", p.token());
        assertThat(reply.status()).isEqualTo(200);
        return reply.body().get("balance").asLong();
    }

    private boolean enrolled(Player p) {
        return jdbc.sql("SELECT EXISTS(SELECT 1 FROM agency_settlement WHERE agency_id = ?)")
                .param(p.agencyId()).query(Boolean.class).single();
    }

    private long artistId(Player p) {
        return jdbc.sql("SELECT id FROM artist WHERE owner_agency_id = ?")
                .param(p.agencyId()).query(Long.class).single();
    }

    private Instant through(Player p) {
        return jdbc.sql("SELECT settled_through FROM agency_settlement WHERE agency_id = ?")
                .param(p.agencyId()).query((rs, n) -> rs.getTimestamp(1).toInstant()).single();
    }

    private record Period(int applied, long skipped, long earned, long paid) {}

    private List<Period> history(Player p) {
        return jdbc.sql("""
                        SELECT applied_ticks, skipped_ticks, earned, paid FROM settlement_history
                        WHERE agency_id = ? ORDER BY through_epoch
                        """).param(p.agencyId()).query((rs, n) ->
                        new Period(rs.getInt(1), rs.getLong(2), rs.getLong(3), rs.getLong(4))).list();
    }

    private List<String> ledger(Player p) {
        return jdbc.sql("SELECT reason, delta FROM currency_ledger WHERE agency_id = ? ORDER BY id")
                .param(p.agencyId()).query((rs, n) -> rs.getString(1) + ":" + rs.getLong(2)).list();
    }
}
