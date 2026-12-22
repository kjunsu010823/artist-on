package com.musictycoon.auction;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.Duration;
import java.time.ZoneId;
import java.util.List;
import java.util.Map;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.function.Supplier;

import com.musictycoon.mail.MailService;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.junit.jupiter.params.ParameterizedTest;
import org.junit.jupiter.params.provider.ValueSource;
import org.springframework.beans.factory.annotation.Autowired;
import tools.jackson.databind.JsonNode;

/** FR-012. Use two real guest sessions against the same round and check the resulting MySQL records. */
class AuctionTest extends IntegrationTest {
    private static final String ROOT = "/api/v1/auctions";
    private static final String RECRUIT = "/api/v1/artists/recruit/";
    private static final ZoneId SEOUL = ZoneId.of("Asia/Seoul");

    @Autowired AuctionRounds rounds;
    @Autowired MailService mailbox;

    @ParameterizedTest
    @ValueSource(ints = {0, 9, 14, 19})
    void koreanOpeningHoursHaveOneNoticeOneOpeningAndOneUnsoldResult(int hour) throws Exception {
        beforeOpening(hour);
        Player p = started(600);
        JsonNode waiting = board(p);
        assertThat(waiting.get("status").asString()).isEqualTo("CLOSED");
        assertThat(waiting.get("remainingSeconds").asInt()).isEqualTo(301);
        assertThat(waiting.get("nextOpen").asString()).endsWith("%02d:00".formatted(hour));
        assertThat(events(p, "AUCTION_NOTICE")).isZero();
        assertThat(waiting.get("preview").valueStream().map(l -> l.get("startPrice").asLong()))
                .hasSize(2).containsOnly(1_000_000L);

        clock.advance(Duration.ofSeconds(1));
        rounds.sync();
        rounds.sync();
        assertThat(events(p, "AUCTION_NOTICE")).isOne();
        assertThat(events(p, "AUCTION_OPEN")).isZero();

        clock.advance(Duration.ofMinutes(5));
        List<Reply> reads = race(() -> get(ROOT, p.token()), () -> get(ROOT, p.token()));
        JsonNode open = ok(reads.getFirst());
        assertThat(ok(reads.getLast())).isEqualTo(open);
        assertThat(open.get("status").asString()).isEqualTo("OPEN");
        assertThat(open.get("remainingSeconds").asInt()).isEqualTo(300);
        assertThat(open.get("lots").size()).isEqualTo(2);
        assertThat(events(p, "AUCTION_OPEN")).isOne();
        assertThat(waiting.get("preview").valueStream().map(l -> l.get("artistId").asLong()))
                .containsExactlyInAnyOrderElementsOf(open.get("lots").valueStream().map(l -> l.get("artistId").asLong()).toList());

        clock.advance(Duration.ofMinutes(10));
        rounds.sync();
        JsonNode closed = board(p);
        assertThat(closed.get("status").asString()).isEqualTo("CLOSED");
        assertThat(closed.get("roundId")).isEqualTo(open.get("roundId"));
        assertThat(closed.get("lots").valueStream().map(l -> l.get("status").asString()))
                .hasSize(2).containsOnly("UNSOLD");
        assertThat(jdbc.sql("""
                        SELECT COUNT(*) FROM auction_lot l JOIN artist a ON a.id = l.artist_id
                        WHERE l.round_id = ? AND l.winner_agency_id IS NULL AND a.owner_agency_id IS NULL
                        AND a.status = 'DISCARDED' AND l.top_bid_id IS NULL
                        """).param(id(open)).query(Integer.class).single()).isEqualTo(2);
        assertThat(events(p, "AUCTION_UNSOLD")).isOne();
        assertThat(events(p, "AUCTION_WON")).isZero();
    }

    @Test
    void twoFeaturedArtistsUseSGradePriceRankAndHiddenGrowthLimits() {
        String grade = "S";
        openRound();
        Player p = started(3_000_000);
        JsonNode board = board(p);
        assertThat(board.toString()).doesNotContain("limit_rank", "limitRank", "agencyId", "guestKey");
        assertThat(board.get("lots").valueStream().map(l -> l.get("session").asString()))
                .containsExactly("보컬", "베이스");
        if (grade.equals("S")) {
            JsonNode featured = board.get("lots").get(0);
            assertThat(featured.get("name").asString()).isEqualTo("반박");
            assertThat(featured.get("session").asString()).isEqualTo("보컬");
            assertThat(featured.get("skills").size()).isEqualTo(6);
        }
        assertThat(board.get("lots").get(1).get("name").asString()).isEqualTo("강다온");
        record Skill(String name, int experience, int limit) {}
        for (JsonNode lot : board.get("lots")) {
            assertThat(lot.get("potentialGrade").asString()).isEqualTo(grade);
            int price = Map.of("S", 1_000_000, "A", 900, "B", 500).get(grade);
            assertThat(lot.get("startPrice").asInt()).isEqualTo(price);
            assertThat(lot.get("currentPrice").asInt()).isEqualTo(price);
            assertThat(lot.get("hasBid").asBoolean()).isFalse();
            assertThat(lot.get("rank").asInt()).isEqualTo(grade.equals("S") ? 2 : 1);
            List<Skill> skills = jdbc.sql("""
                            SELECT s.name, sk.exp, sk.limit_rank FROM artist_skill sk
                            JOIN session s ON s.id = sk.session_id JOIN artist a ON a.id = sk.artist_id
                            WHERE sk.artist_id = ? AND a.origin = 'AUCTION' AND a.owner_agency_id IS NULL
                            ORDER BY sk.exp DESC
                            """).param(lot.get("artistId").asLong())
                    .query((r, n) -> new Skill(r.getString(1), r.getInt(2), r.getInt(3))).list();
            assertThat(skills.getFirst().name()).isEqualTo(lot.get("session").asString());
            assertThat(skills.getFirst().experience()).isEqualTo(grade.equals("S") ? 480 : 120);
            assertThat(skills.getFirst().limit()).isGreaterThanOrEqualTo(lot.get("rank").asInt());
            List<Integer> limits = switch (grade) {
                case "S" -> List.of(3, 3, 3, 2, 2, 2);
                case "A" -> List.of(3, 3, 2, 2, 1, 1);
                case "B" -> List.of(3, 2, 2, 1, 1, 1);
                default -> throw new AssertionError(grade);
            };
            assertThat(skills).extracting(Skill::limit).containsExactlyInAnyOrderElementsOf(limits);
        }
        long start = lot(board, 0).get("startPrice").asLong();
        JsonNode leading = ok(bid(p, board, 0, start));
        JsonNode leader = lot(leading, 0).get("bidders").get(0);
        assertThat(leader.get("mine").asBoolean()).isTrue();
        assertThat(leader.get("amount").asLong()).isEqualTo(start);
        assertThat(leader.get("name").asString()).isNotBlank();
        assertThat(lot(leading, 0).get("minimumBid").asLong()).isEqualTo(start + 50_000);
    }

    @Test
    void countsFiveDistinctActiveAgenciesAndExpiresDisconnectedViewers() {
        openRound();
        var players = java.util.stream.IntStream.range(0, 5).mapToObj(i -> started(5_000_000)).toList();
        for (int i = 0; i < players.size(); i++) {
            JsonNode state = ok(post(ROOT + "/presence", players.get(i).token(), "{}"));
            assertThat(state.get("participantCount").asInt()).isEqualTo(i + 1);
        }
        assertThat(ok(post(ROOT + "/presence", players.getFirst().token(), "{}")).get("participantCount").asInt()).isEqualTo(5);
        clock.advance(Duration.ofSeconds(13));
        assertThat(board(players.getFirst()).get("participantCount").asInt()).isZero();
        assertThat(ok(post(ROOT + "/presence", players.getFirst().token(), "{}")).get("participantCount").asInt()).isOne();
    }

    @Test
    void invalidForeignAndUnfundedBidsDoNotChangeTheLotOrWallet() {
        openRound();
        assertThat(get(ROOT, null).status()).isEqualTo(401);
        String token = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        assertThat(get(ROOT, token).code()).isEqualTo("NO_AGENCY");
        Player p = started(499);
        JsonNode open = board(p);
        assertThat(lot(open, 0).get("blockedReason").asString()).isEqualTo("999,501원 부족");
        assertThat(post(ROOT + "/bids", p.token(), "{}").status()).isEqualTo(400);
        assertThat(bid(p, open, 0, -1).status()).isEqualTo(400);
        assertThat(place(p, Long.MAX_VALUE, lot(open, 0).get("id").asLong(), 0, 1_600_000).status()).isEqualTo(409);
        assertThat(place(p, id(open), Long.MAX_VALUE, 0, 1_600_000).status()).isEqualTo(409);
        assertThat(bid(p, open, 0, 1_600_000).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(board(p)).isEqualTo(open);
        assertThat(balance(p.agencyId())).isEqualTo(499);
        assertThat(ledger(p)).isEmpty();
    }

    @Test
    void raisingOwnBidHoldsOnlyTheDifferenceAndLocksOtherLots() {
        openRound();
        Player p = started(1_050_000);
        JsonNode open = board(p);
        JsonNode first = ok(bid(p, open, 0, 1_000_000));
        assertFunds(first, 50_000, 1_000_000);
        assertThat(lot(first, 0).get("mine").asBoolean()).isTrue();
        assertThat(lot(first, 0).get("blockedReason").asString()).isEmpty();
        assertThat(lot(first, 1).get("blockedReason").asString()).isNotBlank();
        assertThat(lot(first, 0).get("minimumBid").asLong()).isEqualTo(1_050_000);
        assertThat(bid(p, first, 0, 1_049_999).code()).isEqualTo("BID_TOO_LOW");
        assertThat(bid(p, open, 0, 1_050_000).code()).isEqualTo("BID_CHANGED");
        assertThat(bid(p, first, 0, 1_050_001).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        JsonNode raised = ok(bid(p, first, 0, 1_050_000));
        assertFunds(raised, 0, 1_050_000);
        assertThat(raised.get("refunds").size()).isZero();
        assertThat(ledger(p)).containsExactly(-1_000_000L, -50_000L);
        assertThat(jdbc.sql("""
                        SELECT amount FROM bid WHERE agency_id = ? AND status = 'TOP' AND raised_at IS NOT NULL
                        """).param(p.agencyId()).query(Long.class).list()).containsExactly(1_050_000L);
        assertThat(events(p, "AUCTION_OUTBID")).isZero();
    }

    @Test
    void outbidRefundIsPrivateAndSingleUseAndEnablesARealCounterbid() throws Exception {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        JsonNode first = ok(bid(a, board(a), 0, 1_600_000));
        JsonNode raised = ok(bid(a, first, 0, 1_680_000));
        assertThat(bid(a, raised, 1, 1_600_000).code()).isEqualTo("BID_BLOCKED");
        assertThat(bid(b, first, 0, 1_764_000).code()).isEqualTo("BID_CHANGED");
        assertThat(balance(b.agencyId())).isEqualTo(3_000_000);
        String summary = "/api/v1/summary?since=" + clock.instant();
        clock.advance(Duration.ofSeconds(1));
        JsonNode leading = ok(bid(b, board(b), 0, 1_764_000));
        assertFunds(leading, 1_236_000, 1_764_000);
        assertThat(leading.get("refunds").size()).isZero();
        // The operator console shows every price, also the one that the raise overwrote in the bid row.
        assertThat(ok(get("/admin/api/ops/auctions/" + id(leading) + "/prices", createOperator("VIEWER"))).valueStream()
                .map(step -> step.get("amount").asLong())).containsExactly(1_600_000L, 1_680_000L, 1_764_000L);

        Player back = relogin(a);
        JsonNode outbid = board(back);
        assertFunds(outbid, 1_320_000, 0);
        assertThat(lot(outbid, 0).get("outbid").asBoolean()).isTrue();
        assertThat(events(a, "AUCTION_OUTBID")).isOne();
        long mail = refund(outbid, 1_680_000);
        assertThat(jdbc.sql("""
                        SELECT m.id FROM mail m JOIN bid b ON m.source_id = b.id AND m.agency_id = b.agency_id
                        WHERE m.agency_id = ? AND m.type = 'AUCTION_REFUND' AND m.source_type = 'BID'
                            AND m.expires_at IS NULL AND m.claimed_at IS NULL AND m.currency_amount = b.amount
                            AND b.status = 'OUTBID' AND b.outbid_at IS NOT NULL
                        """).param(a.agencyId()).query(Long.class).list()).containsExactly(mail);
        assertThat(unclaimed(back)).isEqualTo(1);
        assertThat(ok(get(summary, back.token())).get("items").valueStream().map(i -> i.get("linkTarget").asString()))
                .containsExactly("Auction", "Mail");
        assertThat(claim(b, mail).status()).isEqualTo(404);
        assertThat(bid(back, outbid, 0, 1_853_000).code()).isEqualTo("INSUFFICIENT_CURRENCY");
        assertThat(events(b, "AUCTION_OUTBID")).isZero();
        assertThat(unclaimed(b)).isZero();

        List<Reply> claims = race(() -> claim(back, mail), () -> claim(back, mail));
        assertThat(claims).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(claim(back, mail).code()).isEqualTo("REFUND_CLAIMED");
        assertThat(unclaimed(back)).isZero();
        JsonNode paid = board(back);
        assertFunds(paid, 3_000_000, 0);
        assertThat(paid.get("refunds").size()).isZero();
        JsonNode again = ok(bid(back, paid, 0, 1_853_000));
        assertFunds(again, 1_147_000, 1_853_000);
        assertThat(ledger(a)).containsExactly(-1_600_000L, -80_000L, 1_680_000L, -1_853_000L);
        assertThat(ledger(b)).containsExactly(-1_764_000L);
        assertThat(refund(board(b), 1_764_000)).isNotEqualTo(mail);
        assertThat(events(b, "AUCTION_OUTBID")).isOne();
    }

    @Test
    void newGuestCanBrowseButMustSignTheStarterBeforeBidding() {
        openRound();
        Player p = newPlayer(5_000_000);
        JsonNode market = board(p);
        assertThat(market.get("lots").size()).isEqualTo(2);
        assertThat(lot(market, 0).get("blockedReason").asString()).isNotBlank();
        assertThat(bid(p, market, 0, 1_600_000).status()).isEqualTo(409);
        assertThat(ledger(p)).isEmpty();
        assertThat(balance(p.agencyId())).isEqualTo(5_000_000);
    }

    @Test
    void refundEndpointCannotClaimOtherMailEvenForTheRecipient() {
        openRound();
        Player p = started(600);
        mailbox.send(p.agencyId(), MailService.MailType.ADMIN_GRANT, 900, "auction_test_grant", p.agencyId());
        long mail = jdbc.sql("SELECT id FROM mail WHERE agency_id = ?").param(p.agencyId()).query(Long.class).single();
        assertThat(board(p).get("refunds").size()).isZero();
        assertThat(claim(p, mail).status()).isEqualTo(404);
        assertThat(balance(p.agencyId())).isEqualTo(600);
        assertThat(ledger(p)).isEmpty();
        assertThat(unclaimed(p)).isOne();
    }

    @Test
    void competingMailboxAndAuctionClaimsReturnTheSameBidOnlyOnce() throws Exception {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        ok(bid(a, board(a), 0, 1_600_000));
        ok(bid(b, board(b), 0, 1_680_000));
        long mail = refund(board(a), 1_600_000);

        List<Reply> replies = race(() -> claim(a, mail),
                () -> post("/api/v1/mail/" + mail + "/claim", a.token(), "{}"));
        assertThat(replies).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        assertThat(claim(a, mail).code()).isEqualTo("REFUND_CLAIMED");
        assertThat(post("/api/v1/mail/" + mail + "/claim", a.token(), "{}").code()).isEqualTo("MAIL_CLAIMED");
        assertThat(ledger(a)).containsExactly(-1_600_000L, 1_600_000L);
        assertThat(balance(a.agencyId())).isEqualTo(3_000_000);
        assertThat(board(a).get("refunds").size()).isZero();
        assertThat(unclaimed(a)).isZero();
    }

    @Test
    void claimAllIncludesOldRefundsAndNewRewardsButSkipsExpiredGrants() {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        ok(bid(a, board(a), 0, 1_600_000));
        ok(bid(b, board(b), 0, 1_680_000));
        long mail = refund(board(a), 1_600_000);
        mailbox.send(a.agencyId(), MailService.MailType.ADMIN_GRANT, 100, "old_grant", a.agencyId());
        clock.advance(Duration.ofDays(31));
        Player back = relogin(a);
        JsonNode refund = ok(get("/api/v1/mail", back.token())).get("mails").get(0);
        assertThat(refund.get("mailId").asLong()).isEqualTo(mail);
        assertThat(refund.get("remainingSeconds").asLong()).isEqualTo(-1);
        assertThat(refund.get("expiresAt").asString()).isEmpty();

        mailbox.send(a.agencyId(), MailService.MailType.REWARD, 35, "new_reward", a.agencyId());
        JsonNode result = ok(post("/api/v1/mail/claim-all", back.token(), "{}"));
        assertThat(result.get("claimedCount").asInt()).isEqualTo(2);
        assertThat(result.get("unclaimedCount").asInt()).isZero();
        assertThat(result.get("currency").asLong()).isEqualTo(3_000_035);
        assertThat(ledger(a)).containsExactlyInAnyOrder(-1_600_000L, 1_600_000L, 35L);
        assertThat(board(back).get("refunds").size()).isZero();
        assertThat(claim(back, mail).code()).isEqualTo("REFUND_CLAIMED");
    }

    @Test
    void summaryAtDeadlineSettlesBeforeTheNextTickAndTrainingCannotRewriteTheListing() {
        openRound();
        Player p = started(3_000_000);
        String summary = "/api/v1/summary?since=" + clock.instant();
        JsonNode open = board(p);
        JsonNode offer = lot(open, 0);
        ok(bid(p, open, 0, 1_600_000));
        clock.advance(Duration.ofMinutes(10));
        assertThat(ok(get(summary, p.token())).get("items").valueStream()
                .map(i -> i.get("detail").asString())).anyMatch(s -> s.contains("낙찰"));
        assertWon(p, offer);
        jdbc.sql("""
                        UPDATE artist_skill SET exp = 1000 WHERE artist_id = ? AND session_id <>
                        (SELECT main_session_id FROM auction_lot WHERE id = ?) LIMIT 1
                        """).params(offer.get("artistId").asLong(), offer.get("id").asLong()).update();
        assertThat(lot(board(p), 0).get("session")).isEqualTo(offer.get("session"));
    }

    @Test
    void firstBidCanMatchTheStartPriceAndTheNextPriceRequiresAtLeastFiftyThousand() {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        JsonNode open = board(a);
        long price = lot(open, 0).get("startPrice").asLong();
        assertThat(lot(open, 0).get("minimumBid").asLong()).isEqualTo(price);
        assertThat(bid(a, open, 0, price - 1).status()).isEqualTo(409);
        JsonNode first = ok(bid(a, open, 0, price));
        assertFunds(first, 3_000_000 - price, price);
        long minimum = price + 50_000;
        assertThat(lot(first, 0).get("minimumBid").asLong()).isEqualTo(minimum);
        assertThat(bid(b, open, 0, minimum).status()).isEqualTo(409);
        JsonNode live = board(b);
        assertThat(bid(b, live, 0, minimum - 1).status()).isEqualTo(409);
        assertThat(ledger(b)).isEmpty();
        assertFunds(ok(bid(b, live, 0, minimum)), 3_000_000 - minimum, minimum);
        refund(board(a), price);
    }

    @Test
    void oneSeatIsReservedOnlyUntilOutbidAndThePaidRecruitPriceStillUsesActualHeadcount() {
        openRound();
        Player a = started(5_000_000);
        Player b = started(5_000_000);
        JsonNode top = ok(bid(a, board(a), 0, 1_600_000));
        assertThat(bid(a, top, 1, 1_600_000).status()).isEqualTo(409);
        JsonNode signed = ok(sign(a, paidOffer(a, 0)));
        assertThat(signed.get("ownedCount").asInt()).isEqualTo(2);
        assertThat(signed.get("reserved").asInt()).isEqualTo(1);
        assertThat(balance(a.agencyId())).isEqualTo(3_399_750);
        JsonNode last = signed.get("items").get(1);
        assertThat(sign(a, last).code()).isEqualTo("RECRUIT_CAPACITY_FULL");
        assertThat(balance(a.agencyId())).isEqualTo(3_399_750);
        JsonNode raised = ok(bid(a, board(a), 0, 1_680_000));
        assertFunds(raised, 3_319_750, 1_680_000);
        ok(bid(b, board(b), 0, 1_764_000));

        JsonNode full = ok(sign(a, last));
        assertThat(full.get("ownedCount").asInt()).isEqualTo(3);
        assertThat(full.get("reserved").asInt()).isZero();
        assertThat(balance(a.agencyId())).isEqualTo(3_319_450);
        JsonNode released = board(a);
        assertThat(released.get("held").asLong()).isZero();
        assertThat(lot(released, 0).get("blockedReason").asString()).isNotBlank();
        assertThat(bid(a, released, 0, 1_853_000).status()).isEqualTo(409);
        assertThat(balance(a.agencyId())).isEqualTo(3_319_450);
        refund(released, 1_680_000);
    }

    @Test
    void finalSeatCannotBeUsedByConcurrentRecruitmentAndBidding() throws Exception {
        openRound();
        Player p = started(5_000_000);
        ok(sign(p, paidOffer(p, 0)));
        JsonNode last = paidOffer(p, 1);
        JsonNode open = board(p);
        List<Reply> race = race(() -> sign(p, last), () -> bid(p, open, 0, 1_600_000));
        assertThat(race).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        clock.advance(Duration.ofMinutes(10));
        JsonNode closed = board(p);
        assertThat(closed.get("ownedCount").asInt()).isEqualTo(3);
        assertThat(closed.get("held").asLong()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(race.getFirst().status() == 200 ? 4_999_450L : 3_399_750L);
    }

    @Test
    void simultaneousEqualBidsHaveOneLeaderAndOnlyOneHold() throws Exception {
        openRound();
        Player a = started(5_000_000);
        Player b = started(5_000_000);
        JsonNode open = board(a);
        List<Reply> answers = race(() -> bid(a, open, 0, 1_600_000), () -> bid(b, open, 0, 1_600_000));
        assertThat(answers).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        Player top = answers.getFirst().status() == 200 ? a : b;
        Player other = top == a ? b : a;
        assertFunds(board(top), 3_400_000, 1_600_000);
        assertFunds(board(other), 5_000_000, 0);
        assertThat(ledger(top)).containsExactly(-1_600_000L);
        assertThat(ledger(other)).isEmpty();
        assertThat(unclaimed(a) + unclaimed(b)).isZero();
    }

    @Test
    void simultaneousBidsOnSeparateLotsCannotMakeOneAgencyLeadTwice() throws Exception {
        openRound();
        Player p = started(5_000_000);
        JsonNode open = board(p);
        List<Reply> answers = race(() -> bid(p, open, 0, 1_600_000), () -> bid(p, open, 1, 1_600_000));
        assertThat(answers).extracting(Reply::status).containsExactlyInAnyOrder(200, 409);
        JsonNode result = board(p);
        assertFunds(result, 3_400_000, 1_600_000);
        assertThat(result.get("lots").valueStream().filter(l -> l.get("mine").asBoolean())).hasSize(1);
        assertThat(ledger(p)).containsExactly(-1_600_000L);
    }

    @Test
    void fiveAgenciesCompeteInOrderAndBothAwardsSurviveReconnect() throws Exception {
        openRound();
        List<Player> players = java.util.stream.IntStream.range(0, 5).mapToObj(i -> started(10_000_000)).toList();
        for (Player player : players) ok(post(ROOT + "/presence", player.token(), "{}"));
        Player first = players.get(0);
        Player second = players.get(1);
        JsonNode initial = board(first);
        assertThat(lot(initial, 0).get("bidStep").asLong()).isEqualTo(50_000);
        assertThat(lot(initial, 0).get("minimumBid").asLong()).isEqualTo(1_000_000);
        assertThat(initial.get("participantCount").asInt()).isEqualTo(5);
        assertThat(lot(initial, 1).get("minimumBid").asLong()).isZero();
        ok(bid(players.get(2), initial, 0, 1_000_000));
        ok(bid(players.get(4), board(players.get(4)), 0, 1_050_000));
        clock.advance(Duration.ofSeconds(294));
        assertThat(lot(board(first), 0).get("minimumBid").asLong()).isEqualTo(1_100_000);
        assertThat(bid(first, board(first), 0, 1_099_999).code()).isEqualTo("BID_TOO_LOW");
        JsonNode extended = ok(bid(first, board(first), 0, 1_100_000));
        assertThat(extended.get("remainingSeconds").asInt()).isEqualTo(36);
        clock.advance(Duration.ofSeconds(35));
        assertThat(bid(second, initial, 1, 1_000_000).code()).isEqualTo("BID_BLOCKED");
        clock.advance(Duration.ofSeconds(1));
        List<Reply> opens = race(() -> get(ROOT, first.token()), () -> get(ROOT, second.token()));
        for (Reply reply : opens) {
            assertThat(lot(ok(reply), 0).get("status").asString()).isEqualTo("SOLD");
            assertThat(lot(ok(reply), 1).get("status").asString()).isEqualTo("OPEN");
        }
        assertThat(events(first, "AUCTION_WON")).isOne();
        ok(bid(players.get(3), board(players.get(3)), 1, 1_000_000));
        clock.advance(Duration.ofSeconds(279));
        JsonNode finale = ok(bid(second, board(second), 1, 1_050_000));
        assertThat(finale.get("remainingSeconds").asInt()).isEqualTo(51);
        clock.advance(Duration.ofSeconds(51));
        assertThat(board(relogin(second)).get("status").asString()).isEqualTo("CLOSED");
        assertThat(lot(board(first), 0).get("winnerName").asString())
                .isEqualTo(lot(extended, 0).get("bidders").get(2).get("name").asString());
        assertThat(lot(board(first), 1).get("winnerName").asString()).isNotBlank();
        assertWon(first, lot(initial, 0));
        assertWon(second, lot(initial, 1));
        assertFunds(board(first), 8_900_000, 0);
        assertFunds(board(second), 8_950_000, 0);
    }

    @Test
    void arrivingAfterTheFirstDeadlineSkipsTheUnsoldArtist() {
        openRound();
        Player player = started(3_000_000);
        clock.advance(Duration.ofSeconds(302));
        JsonNode live = board(player);
        assertThat(lot(live, 0).get("status").asString()).isEqualTo("UNSOLD");
        assertThat(lot(live, 1).get("status").asString()).isEqualTo("OPEN");
        assertThat(live.get("remainingSeconds").asInt()).isEqualTo(298);
        ok(bid(player, live, 1, 1_000_000));
    }

    @Test
    void extensionsPreserveTheSecondSlotAndRespectTheSharedLimit() {
        openRound();
        Player p = started(10_000_000);
        Player other = started(5_000_000);
        JsonNode open = board(p);
        clock.advance(Duration.ofSeconds(269));
        JsonNode state = ok(bid(p, open, 0, 1_600_000));
        assertThat(state.get("remainingSeconds").asInt()).isEqualTo(31);
        assertThat(state.get("extendCount").asInt()).isZero();
        clock.advance(Duration.ofSeconds(1));
        assertThat(bid(p, state, 0, 1_600_001).status()).isEqualTo(409);
        assertThat(board(p).get("extendCount").asInt()).isZero();
        for (int i = 1; i <= 6; i++) {
            state = ok(bid(p, state, 0, lot(state, 0).get("minimumBid").asLong()));
            assertThat(state.get("extendCount").asInt()).isEqualTo(Math.min(i, 5));
            assertThat(state.get("remainingSeconds").asInt()).isEqualTo(i <= 5 ? 60 : 30);
            assertThat(board(other).get("remainingSeconds")).isEqualTo(state.get("remainingSeconds"));
            clock.advance(Duration.ofSeconds(30));
        }
        JsonNode second = board(other);
        assertThat(second.get("remainingSeconds").asInt()).isEqualTo(300);
        assertThat(lot(second, 0).get("status").asString()).isEqualTo("SOLD");
        assertThat(lot(second, 1).get("status").asString()).isEqualTo("OPEN");
        clock.advance(Duration.ofMinutes(5));
        assertThat(bid(other, open, 1, 1_600_000).code()).isEqualTo("AUCTION_CLOSED");
        assertThat(ledger(other)).isEmpty();
        assertThat(board(p).get("status").asString()).isEqualTo("CLOSED");
        assertThat(jdbc.sql("SELECT TIMESTAMPDIFF(SECOND, opens_at, closes_at) FROM auction_round WHERE id = ?")
                .param(id(open)).query(Integer.class).single()).isEqualTo(750);
    }

    @Test
    void concurrentSchedulerAndReconnectAwardEachArtistOnceWithNoSecondCharge() throws Exception {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        JsonNode open = board(a);
        ok(bid(a, open, 0, 1_600_000));
        assertThat(lot(open, 1).get("status").asString()).isEqualTo("WAITING");
        assertThat(bid(b, board(b), 1, 1_700_000).code()).isEqualTo("BID_BLOCKED");
        clock.advance(Duration.ofMinutes(5));
        assertThat(bid(b, open, 0, 1_800_000).status()).isEqualTo(409);
        assertThat(board(a).get("ownedCount").asInt()).isEqualTo(2);
        ok(bid(b, board(b), 1, 1_700_000));
        clock.advance(Duration.ofMinutes(5));
        Player back = relogin(a);
        List<Reply> readers = race(() -> {
            rounds.sync();
            return get(ROOT, back.token());
        }, () -> get(ROOT, back.token()));
        JsonNode won = ok(readers.getFirst());
        assertThat(ok(readers.getLast())).isEqualTo(won);
        rounds.sync();
        assertThat(won.get("status").asString()).isEqualTo("CLOSED");
        assertThat(won.get("firstWinGuest").asBoolean()).isTrue();
        assertFunds(won, 1_400_000, 0);
        assertFunds(board(b), 1_300_000, 0);
        assertWon(a, lot(open, 0));
        assertWon(b, lot(open, 1));
        assertThat(ledger(a)).containsExactly(-1_600_000L);
        assertThat(ledger(b)).containsExactly(-1_700_000L);
        assertThat(jdbc.sql("SELECT status FROM bid WHERE round_id = ?").param(id(open))
                .query(String.class).list()).containsExactly("WON", "WON");
        assertThat(board(a).get("lots").valueStream().map(l -> l.get("status").asString()))
                .containsExactlyInAnyOrder("SOLD", "SOLD");
    }

    @Test
    void interruptedSettlementCanResumeAndTheRefundStillWorksAfterThirtyDays() {
        openRound();
        Player a = started(3_000_000);
        Player b = started(3_000_000);
        JsonNode open = board(a);
        ok(bid(a, open, 0, 1_600_000));
        ok(bid(b, board(b), 0, 1_680_000));
        long mail = refund(board(a), 1_600_000);
        clock.advance(Duration.ofMinutes(10));
        jdbc.sql("UPDATE auction_round SET status = 'SETTLING' WHERE id = ?").param(id(open)).update();
        clock.advance(Duration.ofDays(31));
        rounds.sync();
        rounds.sync();
        assertWon(b, lot(open, 0));
        Player back = relogin(a);
        assertThat(refund(board(back), 1_600_000)).isEqualTo(mail);
        assertThat(unclaimed(back)).isOne();
        assertFunds(ok(claim(back, mail)), 3_000_000, 0);
        assertThat(ledger(a)).containsExactly(-1_600_000L, 1_600_000L);
        assertThat(ledger(b)).containsExactly(-1_680_000L);
        assertThat(unclaimed(back)).isZero();
    }

    @Test
    void budgetSurvivesDisconnectAndDeliversArtistThroughNonExpiringMail() {
        openRound();
        Player a=started(4_000_000);
        Player b=started(4_000_000);
        long round=id(board(a));
        jdbc.sql("UPDATE auction_round SET budget_required=TRUE WHERE id=?").param(round).update();
        assertThat(bid(a,board(a),0,1_000_000).code()).isEqualTo("BUDGET_REQUIRED");
        String choice="""
                {"roundId":%d,"amount":3000000}
                """.formatted(round);
        ok(post(ROOT+"/budget",a.token(),choice));
        ok(post(ROOT+"/budget",a.token(),choice));
        ok(post(ROOT+"/budget",b.token(),choice));
        assertThat(balance(a.agencyId())).isEqualTo(1_000_000);
        jdbc.sql("UPDATE agency SET currency=currency+200000 WHERE id=?").param(a.agencyId()).update();
        assertThat(board(a).get("currency").asLong()).isEqualTo(3_000_000);
        ok(bid(a,board(a),0,1_000_000));
        ok(bid(b,board(b),0,1_050_000));
        assertThat(board(a).get("currency").asLong()).isEqualTo(3_000_000);
        ok(bid(a,board(a),0,1_100_000));
        clock.advance(Duration.ofMinutes(5));
        rounds.sync();
        assertThat(board(a).get("ownedCount").asInt()).isEqualTo(2);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM artist WHERE owner_agency_id=?").param(a.agencyId()).query(Integer.class).single()).isEqualTo(1);
        ok(bid(a,board(a),1,1_000_000));
        clock.advance(Duration.ofMinutes(5));
        rounds.sync();
        rounds.sync();
        assertThat(balance(a.agencyId())).isEqualTo(2_100_000);
        assertThat(balance(b.agencyId())).isEqualTo(4_000_000);
        var returned=ok(get(ROOT+"/budget/"+round,relogin(a).token()));
        assertThat(returned.get("returnedAmount").asLong()).isEqualTo(900_000);
        clock.advance(Duration.ofDays(35));
        a=relogin(a);
        b=relogin(b);
        var mails=ok(get("/api/v1/mail",a.token())).get("mails").valueStream().filter(x->x.get("type").asString().equals("AUCTION_WON")).toList();
        assertThat(mails).hasSize(2);
        assertThat(mails.getFirst().get("remainingSeconds").asLong()).isEqualTo(-1);
        long first=mails.getFirst().get("mailId").asLong();
        assertThat(post("/api/v1/mail/"+first+"/claim",b.token(),"{}").status()).isEqualTo(404);
        ok(post("/api/v1/mail/"+first+"/claim",a.token(),"{}"));
        assertThat(post("/api/v1/mail/"+first+"/claim",a.token(),"{}").status()).isEqualTo(409);
        ok(post("/api/v1/mail/claim-all",a.token(),"{}"));
        assertThat(jdbc.sql("SELECT COUNT(*) FROM artist WHERE owner_agency_id=?").param(a.agencyId()).query(Integer.class).single()).isEqualTo(3);
        assertThat(balance(a.agencyId())).isEqualTo(2_100_000);
    }

    @Test
    void testGuestCanImportStudioBalanceOnlyAtEntry() {
        openRound();
        Player a=started(600);
        long round=id(board(a));
        jdbc.sql("UPDATE auction_round SET budget_required=TRUE WHERE id=?").param(round).update();
        String join="""
            {"roundId":%d,"amount":3200000,"studioBalance":3500000,"studioOwner":"0123456789abcdef0123456789abcdef"}
            """.formatted(round);
        ok(post(ROOT+"/budget",a.token(),join));
        ok(post(ROOT+"/budget",a.token(),join));
        assertThat(balance(a.agencyId())).isEqualTo(300_000);
        assertThat(board(a).get("currency").asLong()).isEqualTo(3_200_000);
        assertThat(post(ROOT+"/budget",a.token(),join.replace("3200000","3300000")).status()).isEqualTo(409);
    }

    @Test
    void rollingAuctionResetsAfterEveryNewBidAndOneAgencyWinsOnlyOnce() throws Exception {
        scheduleBeforeOpening(9);
        List<Player> players=java.util.stream.IntStream.range(0,5).mapToObj(i->started(12_000_000)).toList();
        clock.advance(Duration.ofSeconds(301));
        rounds.sync();
        var initial=board(players.getFirst());
        assertThat(initial.get("rollingMode").asBoolean()).isTrue();
        assertThat(initial.get("remainingSeconds").asInt()).isEqualTo(20);
        long round=id(initial);
        for(Player p:players) {
            ok(post(ROOT+"/budget",p.token(),"{\"roundId\":"+round+",\"amount\":10000000}"));
            ok(post(ROOT+"/presence",p.token(),"{}"));
        }
        assertThat(board(players.getFirst()).get("participantCount").asInt()).isEqualTo(5);
        long expected=1_000_000;
        Player winner=null;
        for(int i=0;i<11;i++) {
            clock.advance(Duration.ofSeconds(19));
            Player p=players.get(i%players.size());
            JsonNode current=board(p);
            assertThat(current.get("remainingSeconds").asInt()).isEqualTo(1);
            assertThat(lot(current,0).get("minimumBid").asLong()).isEqualTo(expected);
            assertThat(bid(p,current,0,expected-1).code()).isEqualTo("BID_TOO_LOW");
            assertThat(bid(p,current,0,expected+1).code()).isEqualTo("BID_CHANGED");
            JsonNode placed=ok(bid(p,current,0,expected));
            assertThat(placed.get("remainingSeconds").asInt()).isEqualTo(20);
            assertThat(placed.get("extendCount").asInt()).isEqualTo(i+1);
            assertThat(bid(p,placed,0,lot(placed,0).get("minimumBid").asLong()).code()).isEqualTo("BID_ALREADY_LEADING");
            winner=p;
            expected=((expected*105+999_999)/1_000_000)*10_000;
        }
        Player firstWinner=winner;
        assertThat(firstWinner).isEqualTo(players.getFirst());
        long price=lot(board(firstWinner),0).get("currentPrice").asLong();
        assertThat(price).isGreaterThan(1_500_000);
        clock.advance(Duration.ofSeconds(20));
        var second=board(firstWinner);
        assertThat(second.get("remainingSeconds").asInt()).isEqualTo(20);
        assertThat(lot(second,0).get("status").asString()).isEqualTo("SOLD");
        assertThat(lot(second,1).get("blockedReason").asString()).contains("영입 완료");
        assertThat(bid(firstWinner,second,1,1_000_000).code()).isEqualTo("BID_BLOCKED");
        var wonMail=ok(get("/api/v1/mail",firstWinner.token())).get("mails").valueStream()
                .filter(x->x.get("type").asString().equals("AUCTION_WON")).findFirst().orElseThrow();
        ok(post("/api/v1/mail/"+wonMail.get("mailId").asLong()+"/claim",firstWinner.token(),"{}"));
        assertThat(bid(firstWinner,board(firstWinner),1,1_000_000).code()).isEqualTo("BID_BLOCKED");
        // A different agency may win the second artist; simultaneous same quotes settle once.
        Player b=players.get(1), c=players.get(2);
        var bBoard=board(b);
        var cBoard=board(c);
        var replies=race(()->bid(b,bBoard,1,1_000_000),()->bid(c,cBoard,1,1_000_000));
        assertThat(replies.stream().map(Reply::status).toList()).containsExactlyInAnyOrder(200,409);
        clock.advance(Duration.ofSeconds(20));
        var done=board(relogin(firstWinner));
        assertThat(done.get("status").asString()).isEqualTo("CLOSED");
        assertThat(done.get("extendCount").asInt()).isEqualTo(12);
        assertThat(done.get("lots").valueStream().map(l->l.get("winnerName").asString()).distinct().count()).isEqualTo(2);
        assertThat(balance(firstWinner.agencyId())).isEqualTo(12_000_000-price);
    }

    @Test
    void rollingPreEntryReservesBudgetDuringNoticeAndAllowsFirstBidAtOpening() {
        scheduleBeforeOpening(9);
        Player p=started(3_000_000);
        JsonNode waiting=board(p);
        long upcoming=waiting.get("nextRoundId").asLong();
        assertThat(waiting.get("preEntryOpen").asBoolean()).isFalse();
        String join="{\"roundId\":"+upcoming+",\"amount\":2000000}";
        assertThat(post(ROOT+"/budget",p.token(),join).status()).isEqualTo(409);
        clock.advance(Duration.ofSeconds(1));
        assertThat(board(p).get("preEntryOpen").asBoolean()).isTrue();
        var entered=ok(post(ROOT+"/budget",p.token(),join));
        assertThat(entered.get("upcomingBudget").get("initialAmount").asLong()).isEqualTo(2_000_000);
        assertThat(balance(p.agencyId())).isEqualTo(1_000_000);
        clock.advance(Duration.ofSeconds(300));
        var open=board(p);
        assertThat(open.get("remainingSeconds").asInt()).isEqualTo(20);
        assertThat(open.get("budget").get("availableAmount").asLong()).isEqualTo(2_000_000);
        ok(bid(p,open,0,1_000_000));
        clock.advance(Duration.ofSeconds(20));
        board(p);
        clock.advance(Duration.ofSeconds(20));
        board(p);
        assertThat(balance(p.agencyId())).isEqualTo(2_000_000);
    }

    @Test
    void rollingRoundCanOverlapTheNextScheduledSlotWithoutConcurrentAuctions() {
        scheduleBeforeOpening(9);
        Player p=started(3_000_000);
        clock.advance(Duration.ofSeconds(301));
        var first=board(p);
        long round=id(first);
        // Model the deadline of a prolonged bidding contest across the 14:00 opening.
        jdbc.sql("""
            UPDATE auction_round SET first_closes_at=TIMESTAMPADD(SECOND,18010,opens_at),
                closes_at=TIMESTAMPADD(SECOND,18030,opens_at) WHERE id=?
            """).param(round).update();
        clock.advance(Duration.ofHours(5));
        p=relogin(p);
        var still=board(p);
        assertThat(id(still)).isEqualTo(round);
        assertThat(still.get("remainingSeconds").asInt()).isEqualTo(10);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM auction_round WHERE status='OPEN'").query(Integer.class).single()).isOne();
        clock.advance(Duration.ofSeconds(10));
        assertThat(board(p).get("remainingSeconds").asInt()).isEqualTo(20);
        clock.advance(Duration.ofSeconds(20));
        var next=board(p);
        assertThat(id(next)).isNotEqualTo(round);
        assertThat(next.get("status").asString()).isEqualTo("OPEN");
        assertThat(next.get("remainingSeconds").asInt()).isEqualTo(20);
        clock.advance(Duration.ofSeconds(20));
        board(p);
        clock.advance(Duration.ofSeconds(20));
        board(p);
    }

    @Test
    void rollingSecondCandidateGetsFullWindowAfterLateRecoveryAndNoBidEndsRound() {
        scheduleBeforeOpening(9);
        Player p=started(3_000_000);
        clock.advance(Duration.ofSeconds(301));
        JsonNode initial=board(p);
        assertThat(initial.get("remainingSeconds").asInt()).isEqualTo(20);
        clock.advance(Duration.ofSeconds(90));
        // First candidate's deadline expired while no requests ran.
        JsonNode second=board(p);
        assertThat(lot(second,0).get("status").asString()).isEqualTo("UNSOLD");
        assertThat(lot(second,1).get("status").asString()).isEqualTo("OPEN");
        assertThat(second.get("remainingSeconds").asInt()).isEqualTo(20);
        clock.advance(Duration.ofSeconds(20));
        JsonNode done=board(p);
        assertThat(done.get("status").asString()).isEqualTo("CLOSED");
        assertThat(done.get("lots").valueStream().map(l->l.get("status").asString())).containsOnly("UNSOLD");
    }

    @Test
    void randomFiveAgencyAuctionReplay() throws Exception {
        scheduleBeforeOpening(9);
        var players=java.util.stream.IntStream.range(0,5).mapToObj(i->started(10_000_000)).toList();
        String[] names={"내 기획사","루나 엔터","모노 레코드","바이브 뮤직","아틀라스"};
        for(int i=0;i<players.size();i++)
            jdbc.sql("UPDATE agency SET name=? WHERE id=?").params(names[i],players.get(i).agencyId()).update();
        clock.advance(Duration.ofSeconds(301));
        var viewer=players.getFirst();
        long round=id(board(viewer));
        for(Player player:players) {
            ok(post(ROOT+"/budget",player.token(),"{\"roundId\":"+round+",\"amount\":10000000}"));
            ok(post(ROOT+"/presence",player.token(),"{}"));
        }
        var trace=JSON.createObjectNode();
        trace.put("seed",20261222);
        trace.put("ceiling",10_000_000);
        var namesJson=trace.putArray("participants");
        for(String name:names)namesJson.add(name);
        trace.set("initial",board(viewer));
        var events=trace.putArray("bids");
        var random=new java.util.Random(20261222);
        var participated=new java.util.HashSet<Integer>();
        int leader=-1,firstWinner=-1;
        long finalPrice=0;
        for(int candidate=0;candidate<2;candidate++) {
            int bids=0;
            for(;;) {
                var active=board(viewer);
                long amount=lot(active,candidate).get("minimumBid").asLong();
                if(candidate==0 && amount>10_000_000 || candidate==1 && bids==6)break;
                int delay=1+random.nextInt(19);
                clock.advance(Duration.ofSeconds(delay));
                for(Player p:players)ok(post(ROOT+"/presence",p.token(),"{}"));
                var before=board(viewer);
                assertThat(before.get("remainingSeconds").asInt()).isEqualTo(20-delay);
                assertThat(before.get("participantCount").asInt()).isEqualTo(5);
                int next;
                do { next=random.nextInt(players.size()); }
                while(next==leader || next==firstWinner);
                var bidder=players.get(next);
                var quote=board(bidder);
                assertThat(lot(quote,candidate).get("minimumBid").asLong()).isEqualTo(amount);
                ok(bid(bidder,quote,candidate,amount));
                var after=board(viewer);
                assertThat(after.get("remainingSeconds").asInt()).isEqualTo(20);
                assertThat(lot(after,candidate).get("currentPrice").asLong()).isEqualTo(amount);
                var event=events.addObject();
                event.put("candidate",candidate);
                event.put("bidder",names[next]);
                event.put("amount",amount);
                event.put("delaySeconds",delay);
                event.set("before",before);
                event.set("after",after);
                participated.add(next);
                leader=next;
                finalPrice=amount;
                bids++;
            }
            clock.advance(Duration.ofSeconds(20));
            // Reactivate all viewers so the captured second-candidate transition shows the full room.
            for(Player p:players)ok(post(ROOT+"/presence",p.token(),"{}"));
            var settled=board(viewer);
            assertThat(lot(settled,candidate).get("status").asString()).isEqualTo("SOLD");
            assertThat(lot(settled,candidate).get("winnerName").asString()).isEqualTo(names[leader]);
            if(candidate==0) {
                assertThat(bids).isEqualTo(46);
                assertThat(finalPrice).isEqualTo(9_630_000);
                assertThat(participated).hasSize(5);
                firstWinner=leader;
                trace.put("firstWinningPrice",finalPrice);
                trace.put("firstWinner",names[leader]);
                trace.set("intermission",settled);
                leader=-1;
            } else {
                assertThat(leader).isNotEqualTo(firstWinner);
                trace.put("secondWinner",names[leader]);
                trace.put("secondWinningPrice",finalPrice);
                trace.set("result",settled);
            }
        }
        var file=System.getenv("ARTIST_AUCTION_RACE_TRACE");
        if(file!=null && !file.isBlank())
            java.nio.file.Files.writeString(java.nio.file.Path.of(file),trace.toString());
    }

    // Tests share a database and a monotonic server clock. Retire previous rounds before creating each new guest.
    private void beforeOpening(int hour) {
        scheduleBeforeOpening(hour);
        jdbc.sql("""
            UPDATE auction_round SET rolling_mode=FALSE,first_closes_at=TIMESTAMPADD(SECOND,300,opens_at),
                closes_at=TIMESTAMPADD(SECOND,600,opens_at)
            WHERE status='SCHEDULED' AND opens_at=?
            """).param(java.sql.Timestamp.from(clock.instant().plusSeconds(301))).update();
    }

    private void scheduleBeforeOpening(int hour) {
        var now = clock.instant().atZone(SEOUL);
        var before = now.toLocalDate().plusDays(1).atTime(hour, 0).atZone(SEOUL).minusSeconds(301);
        if (!before.isAfter(now)) before = before.plusDays(1);
        clock.advance(Duration.between(now, before));
        rounds.sync();
    }

    private void openRound() {
        beforeOpening(9);
        clock.advance(Duration.ofSeconds(301));
        rounds.sync();
        jdbc.sql("UPDATE auction_round SET budget_required=FALSE WHERE status='OPEN'").update();
    }

    private Player started(long funds) {
        Player p = newPlayer(funds);
        jdbc.sql("INSERT INTO facility (agency_id, type) VALUES (?, 'OFFICE')").param(p.agencyId()).update();
        ok(post("/api/v1/artists/first-recruit/open", p.token(), "{}"));
        ok(post("/api/v1/artists/first-recruit/confirm", p.token(), "{\"rollNumber\":1}"));
        return p;
    }

    private JsonNode paidOffer(Player p, int index) {
        return ok(post(RECRUIT + "open", p.token(), "{}")).get("items").get(index);
    }

    private Reply sign(Player p, JsonNode offer) {
        return post(RECRUIT + "confirm", p.token(), """
                {"candidateId":%d,"expectedCost":%d}
                """.formatted(offer.get("id").asLong(), offer.get("cost").asInt()));
    }

    private JsonNode board(Player p) {
        return ok(get(ROOT, p.token()));
    }

    private static long id(JsonNode board) {
        return board.get("roundId").asLong();
    }

    private static JsonNode lot(JsonNode board, int index) {
        return board.get("lots").get(index);
    }

    private Reply bid(Player p, JsonNode board, int index, long amount) {
        JsonNode lot = lot(board, index);
        return place(p, id(board), lot.get("id").asLong(), lot.get("version").asInt(), amount);
    }

    private Reply place(Player p, long round, long lot, int version, long amount) {
        return post(ROOT + "/bids", p.token(), """
                {"roundId":%d,"lotId":%d,"expectedVersion":%d,"amount":%d}
                """.formatted(round, lot, version, amount));
    }

    private Reply claim(Player p, long mail) {
        return post(ROOT + "/refunds/" + mail + "/claim", p.token(), "{}");
    }

    private long unclaimed(Player p) {
        return ok(get("/api/v1/hub/hud", p.token())).get("unclaimedMail").asLong();
    }

    private static long refund(JsonNode board, long amount) {
        JsonNode refunds = board.get("refunds");
        assertThat(refunds.size()).isOne();
        assertThat(refunds.get(0).get("amount").asLong()).isEqualTo(amount);
        return refunds.get(0).get("mailId").asLong();
    }

    private List<Long> ledger(Player p) {
        return jdbc.sql("""
                        SELECT delta FROM currency_ledger WHERE agency_id = ?
                        AND reason IN ('BID_HOLD', 'MAIL_CLAIM') ORDER BY id
                        """).param(p.agencyId()).query(Long.class).list();
    }

    private int events(Player p, String type) {
        return jdbc.sql("SELECT COUNT(*) FROM notification WHERE agency_id = ? AND type = ?")
                .params(p.agencyId(), type).query(Integer.class).single();
    }

    private void assertWon(Player p, JsonNode lot) {
        assertThat(jdbc.sql("""
                        SELECT l.artist_id FROM auction_lot l JOIN artist a ON a.id = l.artist_id
                        JOIN bid b ON l.top_bid_id = b.id JOIN auction_round r ON r.id = l.round_id
                        WHERE l.winner_agency_id = ? AND a.owner_agency_id = l.winner_agency_id
                        AND a.status = 'IDLE' AND l.status = 'SOLD' AND b.status = 'WON'
                        AND b.agency_id = l.winner_agency_id AND r.status = 'CLOSED'
                        """).param(p.agencyId()).query(Long.class).list())
                .containsExactly(lot.get("artistId").asLong());
        assertThat(events(p, "AUCTION_WON")).isOne();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM artist WHERE owner_agency_id = ? AND origin = 'AUCTION'")
                .param(p.agencyId()).query(Integer.class).single()).isOne();
    }

    private static void assertFunds(JsonNode board, long available, long held) {
        assertThat(board.get("currency").asLong()).isEqualTo(available);
        assertThat(board.get("held").asLong()).isEqualTo(held);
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
