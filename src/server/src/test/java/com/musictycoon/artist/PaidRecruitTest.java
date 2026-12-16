package com.musictycoon.artist;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Callable;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Supplier;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

/** FR-003: a candidate is a quote, not an owned artist. Only the server can settle it. */
class PaidRecruitTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/artists/recruit/";
    private static final String FREE = "/api/v1/artists/first-recruit/";

    @Test
    void theBoardRequiresAnAgencyAndCannotReplaceTheFreeStarter() {
        assertThat(post(ROOT + "open", null, "{}").status()).isEqualTo(401);
        String token = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(post(ROOT + "open", token, "{}").code()).isEqualTo("NO_AGENCY");

        Player p = newPlayer(600);
        assertThat(post(ROOT + "open", p.token(), "{}").code()).isEqualTo("FIRST_RECRUIT_REQUIRED");
        JsonNode pending = ok(post(FREE + "open", p.token(), "{}"));
        assertThat(post(ROOT + "open", p.token(), "{}").code()).isEqualTo("FIRST_RECRUIT_REQUIRED");
        assertThat(post(ROOT + "confirm", p.token(), "{\"candidateId\":1,\"expectedCost\":250}").code())
                .isEqualTo("FIRST_RECRUIT_REQUIRED");
        assertThat(post(ROOT + "refresh", p.token(), "{\"boardId\":1,\"expectedCost\":50}").code())
                .isEqualTo("FIRST_RECRUIT_REQUIRED");
        assertThat(ok(post(FREE + "open", p.token(), "{}"))).isEqualTo(pending);
        assertThat(artists(p).size()).isZero();
        assertThat(ledger(p)).isEmpty();
        assertThat(balance(p.agencyId())).isEqualTo(600);
    }

    @Test
    void firstSalePaysForAPianistWhoCanJoinTheNextRecordingAfterLogin() {
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        String token = guest.get("accessToken").asString();
        long userId = guest.get("userId").asLong();
        Reply agency = post("/api/v1/agency", token, "{\"name\":\"유료영입" + userId + "\"}");
        assertThat(agency.status()).isEqualTo(201);
        Player p = new Player(userId, agency.body().get("agencyId").asLong(), token, guest.get("guestKey").asString());
        long vocal = starter(p);
        String slot = "{\"sessionId\":%d,\"artistId\":%d}".formatted(sessionId("VOCAL"), vocal);
        Reply solo = startRecording(p, slot);
        assertThat(solo.status()).isEqualTo(201);
        clock.advance(Duration.ofSeconds(10));
        Reply release = post("/api/v1/productions/" + solo.body().get("productionId").asLong() + "/release", token, null);
        assertThat(release.body().get("balance").asLong()).isEqualTo(780);

        JsonNode board = open(p);
        assertThat(board.get("agencyLevel").asInt()).isEqualTo(1);
        assertThat(board.get("capacity").asInt()).isEqualTo(3);
        assertThat(board.get("ownedCount").asInt()).isEqualTo(1);
        assertThat(board.get("items").size()).isEqualTo(3);
        Map<String, String> leads = Map.of("세이지", "PIANO", "플럼", "DRUM", "네이비", "STRINGS");
        assertThat(board.get("items").valueStream().map(c -> c.get("name").asString()).toList())
                .containsExactlyInAnyOrderElementsOf(leads.keySet());
        for (JsonNode card : board.get("items")) {
            assertCard(card, "C", 250);
            assertThat(lead(card)).isEqualTo(leads.get(card.get("name").asString()));
        }
        JsonNode piano = board.get("items").valueStream().filter(c -> lead(c).equals("PIANO")).findFirst().orElseThrow();
        long pianoId = piano.get("artistId").asLong();
        String duo = slot + ",{\"sessionId\":%d,\"artistId\":%d}".formatted(sessionId("PIANO"), pianoId);
        assertThat(startRecording(p, duo).code()).isEqualTo("ARTIST_NOT_OWNED");

        JsonNode updated = ok(confirm(p, piano));
        assertThat(updated.get("balance").asLong()).isEqualTo(530);
        assertThat(updated.get("ownedCount").asInt()).isEqualTo(2);
        for (JsonNode card : updated.get("items")) {
            boolean signed = card.get("artistId").asLong() == pianoId;
            assertThat(card.get("recruited").asBoolean()).isEqualTo(signed);
            assertThat(card.get("cost").asInt()).isEqualTo(signed ? 250 : 300);
        }
        assertThat(ledger(p)).containsExactly("START_FUNDS/600/600", "RELEASE_REVENUE/180/780", "RECRUIT_COST/-250/530");
        Player resumed = relogin(p);
        assertThat(open(resumed)).isEqualTo(updated);
        assertThat(get("/api/v1/hub/hud", resumed.token()).body().get("balance").asLong()).isEqualTo(530);
        assertThat(artists(resumed).valueStream().map(a -> a.get("id").asLong()).toList())
                .containsExactlyInAnyOrder(vocal, pianoId);
        assertThat(startRecording(resumed, duo).status()).isEqualTo(201);
        assertThat(balance(p.agencyId())).isEqualTo(350);
    }

    @Test
    void foreignCardsInvalidPricesAndObsoleteQuotesHaveNoSideEffects() {
        Player p = started(1000);
        Player other = started(1000);
        JsonNode board = open(p);
        JsonNode foreign = open(other);
        assertThat(confirm(p, item(foreign, 0)).code()).isEqualTo("RECRUIT_BOARD_CHANGED");
        assertThat(refresh(p, foreign).code()).isEqualTo("RECRUIT_BOARD_CHANGED");
        assertThat(open(other)).isEqualTo(foreign);
        assertThat(ledger(other)).isEmpty();
        assertThat(confirm(p, item(board, 0), 0).code()).isEqualTo("INVALID_REQUEST");
        assertThat(confirm(p, item(board, 0), 249).code()).isEqualTo("RECRUIT_PRICE_CHANGED");
        assertThat(refresh(p, board, 49).code()).isEqualTo("RECRUIT_PRICE_CHANGED");
        assertThat(open(p)).isEqualTo(board);
        assertThat(ledger(p)).isEmpty();

        JsonNode signed = ok(confirm(p, item(board, 0)));
        assertThat(confirm(p, item(board, 1)).code()).isEqualTo("RECRUIT_PRICE_CHANGED");
        assertThat(open(p)).isEqualTo(signed);
        assertThat(ledger(p)).containsExactly("RECRUIT_COST/-250/750");
    }

    @Test
    void unpaidAndExpiredQuotesCannotChangeTheRosterOrTheWallet() {
        Player p = started(49);
        JsonNode board = open(p);
        assertThat(confirm(p, item(board, 0)).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(refresh(p, board).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(open(p)).isEqualTo(board);

        assertThat(board.get("remainingSeconds").asInt()).isEqualTo(1800);
        clock.advance(Duration.ofMinutes(30).minusSeconds(1));
        JsonNode almost = open(relogin(p));
        assertThat(almost.get("items")).isEqualTo(board.get("items"));
        assertThat(almost.get("remainingSeconds").asInt()).isEqualTo(1);
        clock.advance(Duration.ofSeconds(1));
        assertThat(refresh(p, board).code()).isEqualTo("RECRUIT_BOARD_CHANGED");
        assertThat(confirm(p, item(board, 0)).code()).isEqualTo("RECRUIT_BOARD_CHANGED");
        JsonNode replacement = open(p);
        assertThat(replacement.get("boardId")).isNotEqualTo(board.get("boardId"));
        assertThat(replacement.get("remainingSeconds").asInt()).isEqualTo(1800);
        assertThat(replacement.get("items").size()).isEqualTo(3);
        assertThat(artists(p).size()).isEqualTo(1);
        assertThat(balance(p.agencyId())).isEqualTo(49);
        assertThat(ledger(p)).isEmpty();
    }

    @Test
    void returningFeaturedArtistsTakePriorityOverTemporaryProfilesButCannotBeOwnedTwice() {
        Player p = started(1000);
        JsonNode signed = ok(confirm(p, item(open(p), 0)));
        JsonNode interim = ok(refresh(p, signed));
        clock.advance(Duration.ofMinutes(30));
        JsonNode returning = open(relogin(p));
        assertThat(returning.get("items").valueStream().map(c -> c.get("name").asString()).toList())
                .hasSize(3).doesNotHaveDuplicates().contains("플럼", "네이비").doesNotContain("하람", "세이지")
                .doesNotContainAnyElementsOf(interim.get("items").valueStream().map(c -> c.get("name").asString()).toList());
        assertThat(returning.get("roster")).isEqualTo(signed.get("roster"));
        assertThat(returning.get("balance").asLong()).isEqualTo(700);
    }

    @Test
    void oneBoardOneContractAndOneRefreshSurviveDuplicateRequests() throws Exception {
        Player p = started(1000);
        List<Reply> opens = race(() -> post(ROOT + "open", p.token(), "{}"), () -> post(ROOT + "open", p.token(), "{}"));
        JsonNode board = ok(opens.getFirst());
        assertThat(ok(opens.getLast())).isEqualTo(board);
        JsonNode chosen = item(board, 0);
        long id = chosen.get("artistId").asLong();
        List<Reply> contracts = race(() -> confirm(p, chosen), () -> confirm(p, chosen));
        JsonNode signed = ok(contracts.getFirst());
        assertThat(ok(contracts.getLast())).isEqualTo(signed);
        assertThat(signed.get("ownedCount").asInt()).isEqualTo(2);
        assertThat(signed.get("roster").valueStream().map(a -> a.get("artistId").asLong()).toList())
                .hasSize(2).containsOnlyOnce(id);
        assertThat(signed.get("refreshCost").asInt()).isEqualTo(50);
        List<Reply> refreshes = race(() -> refresh(p, signed), () -> refresh(p, signed));
        assertThat(refreshes).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(refreshes).extracting(Reply::code).contains("RECRUIT_BOARD_CHANGED");
        JsonNode replacement = open(relogin(p));
        assertThat(replacement.get("boardId")).isNotEqualTo(board.get("boardId"));
        assertThat(replacement.get("roster")).isEqualTo(signed.get("roster"));
        assertThat(replacement.get("balance").asLong()).isEqualTo(700);
        assertThat(replacement.get("items").valueStream().map(c -> c.get("name").asString()).toList())
                .hasSize(3).doesNotHaveDuplicates().doesNotContain("하람", "세이지", "플럼", "네이비");
        assertThat(confirm(p, item(board, 1), 300).code()).isEqualTo("RECRUIT_BOARD_CHANGED");
        // Each batch leaves only the signed contracts. Unowned artists must not accumulate on refresh.
        assertThat(jdbc.sql("SELECT artist_id FROM recruit_candidate WHERE board_id = ? AND status = 'RECRUITED'")
                .param(board.get("boardId").asLong()).query(Long.class).list()).containsExactly(id);
        List<Long> unused = board.get("items").valueStream().skip(1).map(c -> c.get("artistId").asLong()).toList();
        assertThat(jdbc.sql("""
                        SELECT id FROM artist WHERE id IN (:unused)
                        UNION ALL SELECT artist_id FROM artist_skill WHERE artist_id IN (:unused)
                        UNION ALL SELECT artist_id FROM recruit_candidate WHERE artist_id IN (:unused)
                        """).param("unused", unused).query(Long.class).list()).isEmpty();
        assertThat(ledger(p)).containsExactly("RECRUIT_COST/-250/750", "RECRUIT_REFRESH/-50/700");
        assertThat(jdbc.sql("SELECT CONCAT(ref_type, '/', ref_id) FROM currency_ledger WHERE agency_id = ? ORDER BY id")
                .param(p.agencyId()).query(String.class).list()).containsExactly(
                        "recruit_candidate/" + chosen.get("id").asLong(), "recruit_board/" + board.get("boardId").asLong());
    }

    @Test
    void busyArtistsCountTowardTheLastSeatEvenWhenTwoContractsRace() throws Exception {
        Player p = started(2000);
        JsonNode first = open(p);
        JsonNode next = ok(confirm(p, item(first, 0)));
        jdbc.sql("UPDATE artist SET status = 'TRAINING' WHERE id = ?")
                .param(item(first, 0).get("artistId").asLong()).update();
        List<Reply> results = race(() -> confirm(p, item(next, 1)), () -> confirm(p, item(next, 2)));
        assertThat(results).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(results).extracting(Reply::code).contains("RECRUIT_CAPACITY_FULL");
        JsonNode full = open(p);
        assertThat(full.get("ownedCount").asInt()).isEqualTo(3);
        assertThat(full.get("capacity").asInt()).isEqualTo(3);
        assertThat(full.get("maxCapacity").asInt()).isEqualTo(6);
        assertThat(full.get("roster").size()).isEqualTo(3);
        assertThat(refresh(p, full).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        JsonNode last = full.get("items").valueStream().filter(c -> c.get("cost").asInt() == 300)
                .findFirst().orElseThrow();
        assertThat(ok(confirm(p, last))).isEqualTo(full);
        assertThat(ledger(p)).containsExactly("RECRUIT_COST/-250/1750", "RECRUIT_COST/-300/1450");
    }

    @Test
    void existingDevelopmentBandCannotBuyAnotherMemberOrPayForARefresh() {
        Player p = newPlayer(1000);
        assertThat(post("/api/v1/dev/agency?full=true", p.token(), null).status()).isEqualTo(201);
        JsonNode board = open(p);
        assertThat(board.get("ownedCount").asInt()).isEqualTo(6);
        assertThat(board.get("capacity").asInt()).isEqualTo(3);
        assertThat(confirm(p, item(board, 0)).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        assertThat(refresh(p, board).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        assertThat(ledger(p)).isEmpty();
        assertThat(balance(p.agencyId())).isEqualTo(1000);
    }

    @Test
    void levelTwoUnlocksBButTheServerRechecksLevelWhenSigning() {
        Player p = started(2000);
        setAgencyLevel(p, 2);
        JsonNode board = open(p);
        assertThat(board.get("agencyLevel").asInt()).isEqualTo(2);
        assertThat(board.get("items").valueStream().map(c -> c.get("potentialGrade").asString()).toList())
                .containsExactlyInAnyOrder("C", "C", "B");
        JsonNode b = board.get("items").valueStream().filter(c -> c.get("potentialGrade").asString().equals("B"))
                .findFirst().orElseThrow();
        assertCard(b, "B", 450);
        setAgencyLevel(p, 1);
        assertThat(confirm(p, b).code()).isEqualTo("RECRUIT_LEVEL_REQUIRED");
        assertThat(ledger(p)).isEmpty();
        assertThat(balance(p.agencyId())).isEqualTo(2000);
        setAgencyLevel(p, 2);
        JsonNode signed = ok(confirm(p, b));
        assertThat(signed.get("balance").asLong()).isEqualTo(1550);
        assertThat(signed.get("ownedCount").asInt()).isEqualTo(2);
    }

    @Test
    void theRecruitBoardUsesTheConfiguredLastOfficeCapacity() {
        Player p = started(1000);
        setOfficeLevel(p, 2);
        String original = jdbc.sql("SELECT `value` FROM game_config WHERE `key` = 'facility.office.capacity'")
                .query(String.class).single();
        String update = "UPDATE game_config SET `value` = ? WHERE `key` = 'facility.office.capacity'";
        try {
            jdbc.sql(update).param("3,6,8").update();
            JsonNode board = open(p);
            assertThat(board.get("capacity").asInt()).isEqualTo(6);
            assertThat(board.get("maxCapacity").asInt()).isEqualTo(8);
        } finally {
            jdbc.sql(update).param(original).update();
        }
    }

    @Test
    void upgradedOfficesAndGradeSpecificPricesUseTheLiveRoster() {
        Player p = started(5000);
        setAgencyLevel(p, 3);
        setOfficeLevel(p, 2);
        createArtist(p.agencyId(), Map.of());
        createArtist(p.agencyId(), Map.of());
        JsonNode board = open(p);
        assertThat(board.get("capacity").asInt()).isEqualTo(4);
        assertPrices(board, 350, 550);
        JsonNode fourth = ok(confirm(p, item(board, 0)));
        assertThat(fourth.get("ownedCount").asInt()).isEqualTo(4);
        assertThat(fourth.get("capacity").asInt()).isEqualTo(4);
        assertThat(fourth.get("maxCapacity").asInt()).isEqualTo(6);
        assertThat(confirm(p, item(fourth, 1)).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        setOfficeLevel(p, 3);
        JsonNode expanded = ok(refresh(p, fourth));
        assertThat(expanded.get("capacity").asInt()).isEqualTo(6);
        assertThat(expanded.get("maxCapacity").asInt()).isEqualTo(6);
        assertPrices(expanded, 400, 600);
        JsonNode fifth = ok(confirm(p, item(expanded, 0)));
        JsonNode finalBoard = ok(refresh(p, fifth));
        assertPrices(finalBoard, 400, 600);
        JsonNode sixth = ok(confirm(p, item(finalBoard, 0)));
        assertThat(sixth.get("ownedCount").asInt()).isEqualTo(6);
        assertThat(sixth.get("capacity").asInt()).isEqualTo(6);
        assertThat(sixth.get("maxCapacity").asInt()).isEqualTo(6);
        assertThat(confirm(p, item(sixth, 1)).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        assertThat(open(relogin(p))).isEqualTo(sixth);
    }

    private void assertCard(JsonNode card, String grade, int cost) {
        boolean b = grade.equals("B");
        assertThat(card.get("potentialGrade").asString()).isEqualTo(grade);
        assertThat(card.get("cost").asInt()).isEqualTo(cost);
        assertThat(card.get("requiredLevel").asInt()).isEqualTo(b ? 2 : 1);
        assertThat(card.get("recruited").asBoolean()).isFalse();
        assertThat(card.toString()).doesNotContain("limitRank", "limit_rank");
        JsonNode skills = card.get("skills");
        assertThat(skills.valueStream().map(s -> s.get("code").asString()).toList())
                .containsExactlyInAnyOrder("VOCAL", "PIANO", "DRUM", "STRINGS", "BASS", "SYNTH_PAD");
        String lead = lead(card);
        for (JsonNode skill : skills) {
            boolean main = lead.equals(skill.get("code").asString());
            assertThat(skill.get("exp").asInt()).isEqualTo(main ? (b ? 120 : 60) : 0);
            assertThat(skill.get("rank").asInt()).isEqualTo(main && b ? 1 : 0);
        }
        List<Integer> limits = jdbc.sql("SELECT limit_rank FROM artist_skill WHERE artist_id = ? ORDER BY exp DESC, limit_rank DESC")
                .param(card.get("artistId").asLong()).query(Integer.class).list();
        assertThat(limits).isEqualTo(b ? List.of(3, 2, 2, 1, 1, 1) : List.of(2, 1, 1, 1, 1, 1));
    }

    private static void assertPrices(JsonNode board, int cCost, int bCost) {
        assertThat(board.get("items").valueStream().map(c -> c.get("cost").asInt()).toList())
                .containsExactlyInAnyOrder(cCost, cCost, bCost);
    }

    private static String lead(JsonNode card) {
        return card.get("skills").valueStream().filter(s -> s.get("exp").asInt() > 0)
                .findFirst().orElseThrow().get("code").asString();
    }

    private static JsonNode item(JsonNode board, int index) {
        return board.get("items").get(index);
    }

    private Player started(long money) {
        Player p = newPlayer(money);
        jdbc.sql("INSERT INTO facility (agency_id, type) VALUES (?, 'OFFICE')").param(p.agencyId()).update();
        starter(p);
        return p;
    }

    private long starter(Player p) {
        ok(post(FREE + "open", p.token(), "{}"));
        return ok(post(FREE + "confirm", p.token(), "{\"rollNumber\":1}")).get("artistId").asLong();
    }

    private void setAgencyLevel(Player p, int level) {
        jdbc.sql("UPDATE agency SET level = ? WHERE id = ?").params(level, p.agencyId()).update();
    }

    private void setOfficeLevel(Player p, int level) {
        jdbc.sql("UPDATE facility SET level = ? WHERE agency_id = ? AND type = 'OFFICE'")
                .params(level, p.agencyId()).update();
    }

    private JsonNode artists(Player p) {
        return get("/api/v1/productions/board", p.token()).body().get("artists");
    }

    private Reply startRecording(Player p, String slots) {
        return post("/api/v1/productions", p.token(),
                "{\"genreId\":%d,\"slots\":[%s]}".formatted(genreId("BALLAD"), slots));
    }

    private List<String> ledger(Player p) {
        return jdbc.sql("SELECT CONCAT(reason, '/', delta, '/', balance_after) FROM currency_ledger WHERE agency_id = ? ORDER BY id")
                .param(p.agencyId()).query(String.class).list();
    }

    private static JsonNode ok(Reply r) {
        assertThat(r.status()).as(String.valueOf(r.body())).isEqualTo(200);
        return r.body();
    }

    private JsonNode open(Player p) {
        return ok(post(ROOT + "open", p.token(), "{}"));
    }

    private Reply confirm(Player p, JsonNode card) {
        return confirm(p, card, card.get("cost").asInt());
    }

    private Reply confirm(Player p, JsonNode card, int cost) {
        return post(ROOT + "confirm", p.token(), "{\"candidateId\":%d,\"expectedCost\":%d}"
                .formatted(card.get("id").asLong(), cost));
    }

    private Reply refresh(Player p, JsonNode board) {
        return refresh(p, board, board.get("refreshCost").asInt());
    }

    private Reply refresh(Player p, JsonNode board, int cost) {
        return post(ROOT + "refresh", p.token(), "{\"boardId\":%d,\"expectedCost\":%d}"
                .formatted(board.get("boardId").asLong(), cost));
    }

    private static List<Reply> race(Supplier<Reply> left, Supplier<Reply> right) throws Exception {
        CyclicBarrier start = new CyclicBarrier(2);
        Callable<Reply> first = () -> { start.await(5, TimeUnit.SECONDS); return left.get(); };
        Callable<Reply> second = () -> { start.await(5, TimeUnit.SECONDS); return right.get(); };
        try (var pool = Executors.newFixedThreadPool(2)) {
            var a = pool.submit(first);
            var b = pool.submit(second);
            return List.of(a.get(15, TimeUnit.SECONDS), b.get(15, TimeUnit.SECONDS));
        }
    }
}
