package com.musictycoon.gig;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Supplier;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

class GigTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/gigs";
    private static final String STUDIO = "/api/v1/productions";

    private record Offer(String code, int minutes, int pay) {}
    private static final Offer PART_TIME = new Offer("PART_TIME", 10, 80);
    private static final Offer EVENT = new Offer("EVENT_VOCAL", 20, 260);
    private static final Offer DELIVERY = new Offer("DELIVERY_VOCAL", 15, 150);
    private static final Offer PREMIUM = new Offer("PREMIUM_VOCAL", 25, 480);

    @Autowired GigCompletionJob job;

    @Test
    void rosterIncludesPublicPotentialAndOnlyPublicRankThresholds() {
        Player p = newPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 120, "PIANO", 1200));
        jdbc.sql("UPDATE artist SET potential_grade = 'B' WHERE id = ?").param(artist).update();
        jdbc.sql("UPDATE artist_skill SET limit_rank = 1 WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId("VOCAL")).update();
        JsonNode member = board(p).get("artists").get(0);
        assertThat(member.get("potentialGrade").asString()).isEqualTo("B");
        assertThat(member.get("remainingSeconds").asInt()).isZero();
        assertThat(member.toString()).doesNotContain("limitRank", "limit_rank", "capped", "nextRankPossible");
        assertThat(member.get("skills").valueStream().map(skill -> skill.get("nextRankExp").asInt()))
                .containsExactlyInAnyOrder(480, 0, 120, 120, 120, 120);
    }

    @Test
    void trainingAndGigBoardsAgreeOnTimersAndReleaseOnlyFinishedWork() {
        Player p = newPlayer(600);
        long trainee = createArtist(p.agencyId(), Map.of());
        long worker = createArtist(p.agencyId(), Map.of());
        ok(post("/api/v1/trainings", p.token(),
                "{\"artistId\":%d,\"sessionId\":%d,\"expectedCost\":50}".formatted(trainee, sessionId("VOCAL"))));
        ok(start(p, worker, PART_TIME));
        clock.advance(Duration.ofSeconds(299));
        for (String route : List.of(ROOT, "/api/v1/trainings")) {
            JsonNode members = ok(get(route, p.token())).get("artists");
            assertThat(members.get(0).get("remainingSeconds").asInt()).isEqualTo(1);
            assertThat(members.get(1).get("remainingSeconds").asInt()).isEqualTo(301);
        }
        clock.advance(Duration.ofSeconds(1));
        JsonNode members = board(p).get("artists");
        assertThat(members.get(0).get("status").asString()).isEqualTo("IDLE");
        assertThat(members.get(1).get("status").asString()).isEqualTo("ON_GIG");
    }

    @Test
    void catalogIncludesEntryWorkAndThreeOffersPerDistinctSession() {
        JsonNode gigs = board(newPlayer(0)).get("gigs");
        assertOffer(gigs, PART_TIME, "PART_TIME", 0, 0, 0);
        for (String code : List.of("VOCAL", "PIANO", "STRINGS", "DRUM", "SYNTH_PAD", "BASS")) {
            long session = sessionId(code);
            assertOffer(gigs, new Offer("EVENT_" + code, 20, 260), "EVENT", session, 1, 30);
            assertOffer(gigs, new Offer("DELIVERY_" + code, 15, 150), "DELIVERY", session, 0, 30);
            assertOffer(gigs, new Offer("PREMIUM_" + code, 25, 480), "DELIVERY", session, 2, 60);
        }
    }

    @Test
    void requiresLoginOwnArtistAndUnchangedTermsBeforeOccupyingAnyResource() {
        assertThat(get(ROOT, null).status()).isEqualTo(401);
        String token = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(get(ROOT, token).code()).isEqualTo("NO_AGENCY");
        Player p = newPlayer(0);
        long foreign = createArtist(createAgency(createUser(), 0), Map.of());
        long discarded = createArtist(p.agencyId(), Map.of());
        jdbc.sql("UPDATE artist SET status = 'DISCARDED' WHERE id = ?").param(discarded).update();
        assertThat(board(p).get("artists").size()).isZero();
        assertThat(start(p, foreign, PART_TIME).code()).isEqualTo("ARTIST_NOT_OWNED");
        assertThat(start(p, discarded, PART_TIME).code()).isEqualTo("ARTIST_NOT_OWNED");

        long artist = createArtist(p.agencyId(), Map.of());
        assertThat(post(ROOT, p.token(), "{}").code()).isEqualTo("INVALID_REQUEST");
        assertThat(assign(p, artist, Long.MAX_VALUE, PART_TIME).code()).isEqualTo("GIG_INVALID");
        assertThat(start(p, artist, new Offer("DELIVERY_VOCAL", 15, 900)).code()).isEqualTo("GIG_CHANGED");
        assertThat(start(p, artist, new Offer("DELIVERY_VOCAL", 1, 150)).code()).isEqualTo("GIG_CHANGED");
        JsonNode board = board(p);
        assertThat(board.get("artists").get(0).get("status").asString()).isEqualTo("IDLE");
        assertThat(board.get("active").size()).isZero();
        assertThat(board.get("occupiedBooths").asInt()).isZero();
        assertThat(payments(p)).isEmpty();
    }

    @Test
    void partTimeWorkFromZeroBalancePaysAtDeadlineAndLevelsOnlyTheAgency() {
        Player p = newPlayer(0);
        jdbc.sql("UPDATE agency SET exp = 90 WHERE id = ?").param(p.agencyId()).update();
        long artist = createArtist(p.agencyId(), Map.of());
        JsonNode assigned = ok(start(p, artist, PART_TIME));
        assertThat(assigned.get("agencyExp").asInt()).isEqualTo(10);
        assertThat(assigned.get("occupiedBooths").asInt()).isZero();
        assertThat(assigned.get("artists").get(0).get("status").asString()).isEqualTo("ON_GIG");
        assertThat(assigned.get("artists").get(0).get("potentialGrade").asString()).isEqualTo("A");
        assertThat(assigned.get("artists").get(0).get("remainingSeconds").asInt()).isEqualTo(600);
        JsonNode active = assigned.get("active").get(0);
        assertThat(active.get("agencyExp").asInt()).isEqualTo(10);
        assertThat(active.get("remainingSeconds").asInt()).isEqualTo(600);
        assertThat(active.get("artistId").asLong()).isEqualTo(artist);
        assertThat(active.get("pay").asLong()).isEqualTo(80);
        clock.advance(Duration.ofSeconds(599));
        Player back = relogin(p);
        JsonNode waiting = board(back);
        assertThat(waiting.get("active").get(0).get("remainingSeconds").asInt()).isEqualTo(1);
        assertThat(waiting.get("balance").asLong()).isZero();
        assertThat(payments(p)).isEmpty();
        assertThat(notices(p)).isEmpty();

        clock.advance(Duration.ofSeconds(1));
        JsonNode done = board(back);
        assertThat(done.get("active").size()).isZero();
        assertThat(done.get("balance").asLong()).isEqualTo(80);
        assertThat(done.get("artists").get(0).get("status").asString()).isEqualTo("IDLE");
        assertThat(done.get("recent").get(0).get("expGain").asInt()).isZero();
        assertThat(done.get("recent").get(0).get("agencyExp").asInt()).isEqualTo(10);
        assertThat(done.get("artists").get(0).get("skills").valueStream().map(s -> s.get("exp").asInt()))
                .containsOnly(0);
        assertThat(payments(p)).containsExactly(active.get("id").asLong());
        assertThat(agencyExp(p)).isEqualTo(100);
        assertThat(jdbc.sql("SELECT level FROM agency WHERE id = ?").param(p.agencyId())
                .query(Integer.class).single()).isEqualTo(2);
        assertThat(notices(p)).containsExactly("GIG_DONE");
        ok(start(back, artist, PART_TIME));
    }

    @Test
    void eligibilityAndPromotionUseOnlyTheRequestedSessionAndUnlockPremiumDelivery() {
        Player p = newPlayer(0);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 450, "PIANO", 119));
        assertThat(start(p, artist, new Offer("EVENT_PIANO", 20, 260)).code()).isEqualTo("GIG_RANK_REQUIRED");
        assertThat(start(p, artist, PREMIUM).code()).isEqualTo("GIG_RANK_REQUIRED");
        JsonNode event = ok(start(p, artist, EVENT));
        assertThat(event.get("occupiedBooths").asInt()).isZero();
        clock.advance(Duration.ofMinutes(20));
        // Starting immediately must settle the event and use the new rank, without a board refresh.
        JsonNode next = ok(start(p, artist, PREMIUM));
        assertThat(next.get("occupiedBooths").asInt()).isEqualTo(1);
        assertThat(next.get("balance").asLong()).isEqualTo(260);
        assertThat(next.get("active").get(0).get("remainingSeconds").asInt()).isEqualTo(1500);
        JsonNode result = next.get("recent").get(0);
        assertThat(result.get("beforeRank").asInt()).isEqualTo(1);
        assertThat(result.get("afterRank").asInt()).isEqualTo(2);
        assertThat(notices(p)).containsExactly("GIG_DONE", "RANK_UP");

        clock.advance(Duration.ofMinutes(25));
        JsonNode done = board(p);
        assertThat(done.get("balance").asLong()).isEqualTo(740);
        assertThat(done.get("recent").get(0).get("expGain").asInt()).isEqualTo(60);
        assertThat(skill(artist, "VOCAL")).isEqualTo(540);
        assertThat(skill(artist, "PIANO")).isEqualTo(119);
        assertThat(agencyExp(p)).isEqualTo(20);
    }

    @Test
    void deliveryAtHiddenCapShowsOnlyActualGainAndStillPaysInFull() {
        Player p = newPlayer(0);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 470));
        jdbc.sql("UPDATE artist_skill SET limit_rank = 1 WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId("VOCAL")).update();
        JsonNode running = ok(start(p, artist, DELIVERY));
        assertThat(running.toString()).doesNotContain("limitRank", "limit_rank");
        clock.advance(Duration.ofMinutes(15));
        JsonNode done = board(p);
        assertThat(done.get("recent").get(0).get("expGain").asInt()).isEqualTo(9);
        assertThat(skill(artist, "VOCAL")).isEqualTo(479);
        assertThat(done.get("balance").asLong()).isEqualTo(150);
        assertThat(notices(p)).containsExactly("GIG_DONE");
    }

    @Test
    void trainingAndGigsExcludeEachOtherAndCanHandOffImmediatelyAtTheDeadline() {
        Player p = newPlayer(50);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 40));
        ok(train(p, artist));
        assertThat(start(p, artist, PART_TIME).code()).isEqualTo("ARTIST_BUSY");
        clock.advance(Duration.ofMinutes(5));
        ok(start(p, artist, EVENT));
        assertThat(train(p, artist).code()).isEqualTo("ARTIST_BUSY");
        assertThat(produce(p, artist).code()).isEqualTo("ARTIST_BUSY");
        clock.advance(Duration.ofMinutes(20));
        JsonNode training = ok(train(p, artist));
        assertThat(training.get("balance").asLong()).isEqualTo(210);
        assertThat(skill(artist, "VOCAL")).isEqualTo(150);
        assertThat(payments(p)).hasSize(1);
    }

    @Test
    void deliveryBlocksProductionUntilTheInstantItsArtistAndBoothAreReleased() {
        Player p = newPlayer(0);
        long singer = createArtist(p.agencyId(), Map.of("VOCAL", 90));
        long other = createArtist(p.agencyId(), Map.of());
        JsonNode running = ok(start(p, singer, DELIVERY));
        assertThat(running.get("boothCapacity").asInt()).isEqualTo(1);
        assertThat(running.get("occupiedBooths").asInt()).isEqualTo(1);
        assertThat(produce(p, other).code()).isEqualTo("BOOTH_BUSY");
        assertThat(start(p, other, DELIVERY).code()).isEqualTo("BOOTH_BUSY");
        ok(start(p, other, PART_TIME));

        clock.advance(Duration.ofMinutes(15));
        assertThat(produce(p, singer).status()).isEqualTo(201);
        assertThat(jdbc.sql("SELECT rank_snapshot FROM production_slot WHERE artist_id = ?")
                .param(singer).query(Integer.class).single()).isEqualTo(1);
        assertThat(balance(p.agencyId())).isEqualTo(230);
        assertThat(agencyExp(p)).isEqualTo(20);
        assertThat(board(p).get("active").size()).isZero();
    }

    @Test
    void finishedProductionFreesTheBoothForDeliveryButRetainsItsArtistUntilRelease() {
        Player p = newPlayer(0);
        long singer = createArtist(p.agencyId(), Map.of());
        long other = createArtist(p.agencyId(), Map.of());
        Reply production = produce(p, singer);
        assertThat(production.status()).isEqualTo(201);
        JsonNode roster = board(p).get("artists");
        assertThat(roster.get(0).get("remainingSeconds").asInt()).isEqualTo(10);
        assertThat(roster.get(1).get("remainingSeconds").asInt()).isZero();
        assertThat(start(p, singer, PART_TIME).code()).isEqualTo("ARTIST_BUSY");
        assertThat(start(p, other, DELIVERY).code()).isEqualTo("BOOTH_BUSY");
        clock.advance(Duration.ofSeconds(10));
        JsonNode delivery = ok(start(p, other, DELIVERY));
        assertThat(delivery.get("occupiedBooths").asInt()).isEqualTo(1);
        assertThat(delivery.get("artists").get(0).get("remainingSeconds").asInt()).isZero();
        assertThat(delivery.get("artists").get(0).get("status").asString()).isEqualTo("PRODUCING");
        assertThat(start(p, singer, PART_TIME).code()).isEqualTo("ARTIST_BUSY");
        assertThat(jdbc.sql("SELECT status FROM production WHERE agency_id = ?")
                .param(p.agencyId()).query(String.class).single()).isEqualTo("DONE");
        ok(post(STUDIO + "/" + production.body().get("productionId").asLong() + "/release", p.token(), null));
        assertThat(start(p, other, PART_TIME).code()).isEqualTo("ARTIST_BUSY");
        JsonNode parallel = ok(start(p, singer, PART_TIME));
        assertThat(parallel.get("active").size()).isEqualTo(2);
        assertThat(parallel.get("occupiedBooths").asInt()).isEqualTo(1);
    }

    @Test
    void secondBoothAllowsParallelDeliveryAndProductionWithoutShorteningTheGig() {
        Player p = newPlayer(0);
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'STUDIO', 3)").param(p.agencyId()).update();
        long first = createArtist(p.agencyId(), Map.of());
        long second = createArtist(p.agencyId(), Map.of());
        long third = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        ok(start(p, first, DELIVERY));
        assertThat(produce(p, second).status()).isEqualTo(201);
        assertThat(start(p, third, DELIVERY).code()).isEqualTo("BOOTH_BUSY");
        JsonNode full = ok(start(p, third, EVENT));
        assertThat(full.get("boothCapacity").asInt()).isEqualTo(2);
        assertThat(full.get("occupiedBooths").asInt()).isEqualTo(2);
        assertThat(full.get("active").valueStream().map(row -> row.get("remainingSeconds").asInt()))
                .containsExactlyInAnyOrder(900, 1200);
        Player other = newPlayer(0);
        ok(start(other, createArtist(other.agencyId(), Map.of()), DELIVERY));
    }

    @Test
    void twoArtistsCanAcceptTheSameDeliveryAndEachIsPaidOnce() {
        Player p = newPlayer(0);
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'STUDIO', 3)").param(p.agencyId()).update();
        long first = createArtist(p.agencyId(), Map.of());
        long second = createArtist(p.agencyId(), Map.of());
        ok(start(p, first, DELIVERY));
        JsonNode running = ok(start(p, second, DELIVERY));
        assertThat(running.get("occupiedBooths").asInt()).isEqualTo(2);
        JsonNode active = running.get("active");
        assertThat(active.valueStream().map(a -> a.get("artistId").asLong())).containsExactlyInAnyOrder(first, second);
        assertThat(active.valueStream().map(a -> a.get("gigId").asLong())).containsOnly(gigId(DELIVERY));
        clock.advance(Duration.ofMinutes(15));
        JsonNode done = board(p);
        assertThat(done.get("occupiedBooths").asInt()).isZero();
        assertThat(done.get("balance").asLong()).isEqualTo(300);
        assertThat(skill(first, "VOCAL")).isEqualTo(30);
        assertThat(skill(second, "VOCAL")).isEqualTo(30);
        assertThat(payments(p)).containsExactlyInAnyOrderElementsOf(active.valueStream().map(a -> a.get("id").asLong()).toList());
    }

    @Test
    void simultaneousRequestsCannotDoubleBookAnArtistOrTheLastSharedBooth() throws Exception {
        Player p = newPlayer(0);
        long worker = createArtist(p.agencyId(), Map.of());
        long singer = createArtist(p.agencyId(), Map.of());
        long delivery = createArtist(p.agencyId(), Map.of());
        List<Reply> same = race(() -> start(p, worker, PART_TIME), () -> start(p, worker, PART_TIME));
        assertThat(same).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(same).extracting(Reply::code).contains("ARTIST_BUSY");
        List<Reply> last = race(() -> produce(p, singer), () -> start(p, delivery, DELIVERY));
        assertThat(last).filteredOn(r -> r.status() == 409 && "BOOTH_BUSY".equals(r.code())).hasSize(1);
        assertThat(last).filteredOn(r -> r.status() == 200 || r.status() == 201).hasSize(1);
        JsonNode after = board(p);
        assertThat(after.get("occupiedBooths").asInt()).isEqualTo(1);
        assertThat(after.get("artists").valueStream().filter(a -> a.get("status").asString().equals("IDLE"))).hasSize(1);
    }

    @Test
    void scheduledAndConcurrentReadsSettleExactlyOnceIncludingPromotionAndLedger() throws Exception {
        Player p = newPlayer(5);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 90));
        long id = ok(start(p, artist, DELIVERY)).get("active").get(0).get("id").asLong();
        clock.advance(Duration.ofMinutes(15));
        List<Reply> readers = race(() -> {
            job.run();
            return get(ROOT, p.token());
        }, () -> get(ROOT, p.token()));
        assertThat(ok(readers.getFirst())).isEqualTo(ok(readers.getLast()));
        job.run();
        JsonNode done = board(relogin(p));
        assertThat(done.get("recent").size()).isEqualTo(1);
        assertThat(done.get("recent").get(0).get("id").asLong()).isEqualTo(id);
        assertThat(done.get("balance").asLong()).isEqualTo(155);
        assertThat(skill(artist, "VOCAL")).isEqualTo(120);
        assertThat(agencyExp(p)).isEqualTo(10);
        assertThat(notices(p)).containsExactly("GIG_DONE", "RANK_UP");
        assertThat(payments(p)).containsExactly(id);
        assertThat(jdbc.sql("""
                        SELECT COUNT(*) FROM gig_assignment a JOIN currency_ledger l ON l.ref_id = a.id
                        WHERE a.id = ? AND a.status = 'DONE' AND a.paid_at = a.ends_at
                        AND l.ref_type = 'gig_assignment' AND l.delta = 150 AND l.balance_after = 155
                        """).param(id).query(Long.class).single()).isEqualTo(1);
    }

    @ParameterizedTest
    @ValueSource(strings = {"/api/v1/hub/hud", "/api/v1/summary"})
    void firstReadAfterReconnectSettlesBeforeTheSchedulerAndDoesNotReplay(String endpoint) {
        Player p = newPlayer(0);
        long worker = createArtist(p.agencyId(), Map.of());
        long id = ok(start(p, worker, PART_TIME)).get("active").get(0).get("id").asLong();
        String summary = "/api/v1/summary?since=" + clock.instant();
        clock.advance(Duration.ofMinutes(10));
        Player back = relogin(p);
        assertThat(payments(p)).isEmpty();
        JsonNode first = ok(get(endpoint.equals("/api/v1/summary") ? summary : endpoint, back.token()));
        if (endpoint.equals("/api/v1/summary")) {
            assertThat(first.get("show").asBoolean()).isTrue();
            assertThat(first.get("items").valueStream().map(i -> i.get("linkTarget").asString())).containsExactly("Gig");
        } else {
            assertThat(first.get("balance").asLong()).isEqualTo(80);
            assertThat(first.get("notifications").asLong()).isEqualTo(1);
        }
        assertThat(payments(p)).containsExactly(id);
        assertThat(notices(p)).containsExactly("GIG_DONE");

        job.run();
        Player again = relogin(back);
        assertThat(ok(get("/api/v1/hub/hud", again.token())).get("balance").asLong()).isEqualTo(80);
        assertThat(ok(get(summary, again.token())).get("items").size()).isEqualTo(1);
        assertThat(agencyExp(p)).isEqualTo(10);
        assertThat(payments(p)).containsExactly(id);
        assertThat(notices(p)).containsExactly("GIG_DONE");
    }

    @Test
    void offlineSettlementsUseTheAgreedRewardsAndAppearInTheAwaySummary() {
        Player p = newPlayer(0);
        long worker = createArtist(p.agencyId(), Map.of());
        long singer = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        var since = clock.instant();
        ok(start(p, worker, PART_TIME));
        ok(start(p, singer, EVENT));
        // Simulate a balance update while the player is offline. Restore this shared catalog entry afterwards.
        jdbc.sql("UPDATE gig SET pay = 500, exp_gain = 60 WHERE code = 'EVENT_VOCAL'").update();
        try {
            clock.advance(Duration.ofHours(2));
            job.run();
            job.run();
        } finally {
            jdbc.sql("UPDATE gig SET pay = 260, exp_gain = 30 WHERE code = 'EVENT_VOCAL'").update();
        }
        assertThat(balance(p.agencyId())).isEqualTo(340);
        assertThat(skill(singer, "VOCAL")).isEqualTo(150);
        assertThat(agencyExp(p)).isEqualTo(20);
        assertThat(payments(p)).hasSize(2);
        Player back = relogin(p);
        JsonNode items = ok(get("/api/v1/summary?since=" + since, back.token())).get("items");
        // Independent auction results may also be produced when the shared clock advances.
        var gigItems = items.valueStream().filter(i -> "Gig".equals(i.get("linkTarget").asString())).toList();
        assertThat(gigItems).hasSize(2);
        assertThat(gigItems.stream().map(i -> i.get("detail").asString()))
                .anyMatch(text -> text.endsWith("알바 · 보수 +80"))
                .anyMatch(text -> text.endsWith("보컬 행사 대타 · 보수 +260"));
        JsonNode done = board(back);
        assertThat(done.get("active").size()).isZero();
        assertThat(done.get("recent").valueStream().map(r -> r.get("pay").asLong())).containsExactlyInAnyOrder(80L, 260L);
        assertThat(done.get("balance").asLong()).isEqualTo(340);
    }

    private void assertOffer(JsonNode catalog, Offer offer, String kind, long session, int rank, int exp) {
        long id = gigId(offer);
        JsonNode row = catalog.valueStream().filter(g -> g.get("id").asLong() == id).findFirst().orElseThrow();
        assertThat(row.get("kind").asString()).isEqualTo(kind);
        assertThat(row.get("sessionId").asLong()).isEqualTo(session);
        assertThat(row.get("requiredRank").asInt()).isEqualTo(rank);
        assertThat(row.get("minutes").asInt()).isEqualTo(offer.minutes());
        assertThat(row.get("pay").asLong()).isEqualTo(offer.pay());
        assertThat(row.get("expGain").asInt()).isEqualTo(exp);
        assertThat(row.get("usesBooth").asBoolean()).isEqualTo(kind.equals("DELIVERY"));
    }

    private long gigId(Offer offer) {
        return jdbc.sql("SELECT id FROM gig WHERE code = ?").param(offer.code()).query(Long.class).single();
    }

    private JsonNode board(Player p) {
        return ok(get(ROOT, p.token()));
    }

    private Reply start(Player p, long artist, Offer offer) {
        return assign(p, artist, gigId(offer), offer);
    }

    private Reply assign(Player p, long artist, long gig, Offer terms) {
        return post(ROOT, p.token(), """
                {"artistId":%d,"gigId":%d,"expectedPay":%d,"expectedMinutes":%d}
                """.formatted(artist, gig, terms.pay(), terms.minutes()));
    }

    private Reply produce(Player p, long artist) {
        return post(STUDIO, p.token(), """
                {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d}]}
                """.formatted(genreId("BALLAD"), sessionId("VOCAL"), artist));
    }

    private Reply train(Player p, long artist) {
        return post("/api/v1/trainings", p.token(), """
                {"artistId":%d,"sessionId":%d,"expectedCost":50}
                """.formatted(artist, sessionId("VOCAL")));
    }

    private int agencyExp(Player p) {
        return jdbc.sql("SELECT exp FROM agency WHERE id = ?").param(p.agencyId()).query(Integer.class).single();
    }

    private int skill(long artist, String session) {
        return jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                .params(artist, sessionId(session)).query(Integer.class).single();
    }

    private List<Long> payments(Player p) {
        return jdbc.sql("""
                        SELECT ref_id FROM currency_ledger WHERE agency_id = ?
                        AND reason = 'GIG_PAY' AND ref_type = 'gig_assignment'
                        """).param(p.agencyId()).query(Long.class).list();
    }

    private List<String> notices(Player p) {
        return jdbc.sql("SELECT type FROM notification WHERE agency_id = ? AND link_target = 'Gig' ORDER BY id")
                .param(p.agencyId()).query(String.class).list();
    }

    private static JsonNode ok(Reply reply) {
        assertThat(reply.status()).as("Response %s", reply.body()).isEqualTo(200);
        return reply.body();
    }

    private static List<Reply> race(Supplier<Reply> first, Supplier<Reply> second) throws Exception {
        var gate = new CyclicBarrier(2);
        try (var executor = Executors.newFixedThreadPool(2)) {
            var a = executor.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return first.get();
            });
            var b = executor.submit(() -> {
                gate.await(5, TimeUnit.SECONDS);
                return second.get();
            });
            return List.of(a.get(20, TimeUnit.SECONDS), b.get(20, TimeUnit.SECONDS));
        }
    }
}
