package com.musictycoon.tutorial;

import static org.assertj.core.api.Assertions.assertThat;

import java.sql.Timestamp;
import java.time.Duration;
import java.util.List;
import java.util.Map;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class FirstReleaseTutorialTest extends IntegrationTest {
    private static final String OPEN = "/api/v1/tutorial/open";
    private static final String SKIP = "/api/v1/tutorial/skip";
    private static final String RECRUIT = "/api/v1/artists/first-recruit/";
    private static final String PRODUCTIONS = "/api/v1/productions";

    @Test
    void newGuestResumesFromConfirmedActionsAndEarnsOnlyOnManualRelease() {
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        String token = guest.get("accessToken").asString();
        long userId = guest.get("userId").asLong();
        Reply agency = post("/api/v1/agency", token, "{\"name\":\"첫발매" + userId + "\"}");
        assertThat(agency.status()).isEqualTo(201);
        Player p = new Player(userId, agency.body().get("agencyId").asLong(), token, guest.get("guestKey").asString());

        assertState(p, OPEN, "RECRUIT");
        assertThat(post(RECRUIT + "open", p.token(), null).status()).isEqualTo(200);
        p = relogin(p);
        assertState(p, OPEN, "RECRUIT"); // Viewing the offer does not grant the artist.
        long artist = recruit(p);
        assertState(p, OPEN, "STUDIO");
        long id = startFreeSong(p, artist);
        clock.advance(Duration.ofSeconds(9));
        p = relogin(p);
        assertState(p, OPEN, "PRODUCING");
        clock.advance(Duration.ofSeconds(1));
        assertState(p, OPEN, "READY"); // The scheduler has not run.
        assertThat(milestones(p)).isEqualTo(new Milestones(null, null));
        assertThat(balance(p.agencyId())).isEqualTo(600);

        release(p, id);
        // A lost release response must be recoverable without a client-side completion signal.
        clock.advance(Duration.ofMinutes(1));
        p = relogin(p);
        assertState(p, OPEN, "COMPLETED");
        assertState(p, SKIP, "COMPLETED");
        assertState(p, OPEN, "COMPLETED");
        assertThat(milestones(p)).isEqualTo(new Milestones(firstRelease(p), null));
        assertThat(get("/api/v1/hub/hud", p.token()).body().get("balance").asLong()).isEqualTo(780);
        assertThat(jdbc.sql("SELECT reason FROM currency_ledger WHERE agency_id = ? ORDER BY id")
                .param(p.agencyId()).query(String.class).list()).containsExactly("START_FUNDS", "RELEASE_REVENUE");
    }

    @Test
    void skippingBeforeRecruitSurvivesReloginAndPreservesBothFirstTimeBenefits() {
        Player p = fundedPlayer(600);
        assertState(p, SKIP, "SKIPPED");
        Timestamp skipped = milestones(p).skipped();
        assertThat(skipped).isNotNull();
        clock.advance(Duration.ofMinutes(1));
        p = relogin(p);
        assertState(p, OPEN, "SKIPPED");
        assertState(p, SKIP, "SKIPPED");
        assertThat(milestones(p)).isEqualTo(new Milestones(null, skipped));
        assertThat(get(PRODUCTIONS + "/board", p.token()).body().get("tutorial").asBoolean()).isTrue();

        long id = startFreeSong(p, recruit(p));
        clock.advance(Duration.ofSeconds(10));
        assertState(p, OPEN, "SKIPPED");
        release(p, id);
        p = relogin(p);
        assertState(p, OPEN, "SKIPPED");
        assertThat(milestones(p)).isEqualTo(new Milestones(firstRelease(p), skipped));
        assertThat(get(PRODUCTIONS + "/board", p.token()).body().get("tutorial").asBoolean()).isFalse();
    }

    @Test
    void skippingDuringProductionDoesNotCancelOrAutoReleaseTheSong() {
        Player p = fundedPlayer(600);
        long id = startFreeSong(p, recruit(p));
        assertState(p, SKIP, "SKIPPED");
        clock.advance(Duration.ofSeconds(10));
        p = relogin(p);
        assertState(p, OPEN, "SKIPPED");
        assertThat(balance(p.agencyId())).isEqualTo(600);
        release(p, id);
    }

    @Test
    void cancelledSongReturnsToStudioWithFreeRetry() {
        Player p = fundedPlayer(600);
        long artist = recruit(p);
        long id = startFreeSong(p, artist);
        assertThat(post(PRODUCTIONS + "/" + id + "/cancel", p.token(), null).status()).isEqualTo(200);
        clock.advance(Duration.ofMinutes(1));
        p = relogin(p);
        assertState(p, OPEN, "STUDIO");
        assertThat(milestones(p)).isEqualTo(new Milestones(null, null));
        startFreeSong(p, artist);
        assertState(p, OPEN, "PRODUCING");
    }

    @Test
    void existingBandSkipsRecruitAndExistingReleaseTakesPrecedenceOverLateSkip() {
        Player p = fundedPlayer(600);
        long artist = createArtist(p.agencyId(), Map.of("VOCAL", 120));
        assertState(p, OPEN, "STUDIO");
        long id = startFreeSong(p, artist);
        clock.advance(Duration.ofSeconds(10));
        release(p, id);
        clock.advance(Duration.ofMinutes(1));
        assertState(p, SKIP, "COMPLETED");
        assertThat(milestones(p)).isEqualTo(new Milestones(firstRelease(p), null));
    }

    @Test
    void guideStateIsScopedToTheAuthenticatedAgency() {
        String noAgency = post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
        for (String path : List.of(OPEN, SKIP)) {
            assertThat(post(path, null, "{}").status()).isEqualTo(401);
            assertThat(post(path, noAgency, "{}").code()).isEqualTo("NO_AGENCY");
        }
        Player p = fundedPlayer(600);
        Player other = fundedPlayer(600);
        assertState(p, SKIP, "SKIPPED");
        assertState(other, OPEN, "RECRUIT");
        assertThat(milestones(other)).isEqualTo(new Milestones(null, null));
    }

    private void assertState(Player p, String path, String expected) {
        Reply reply = post(path, p.token(), "{}");
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        assertThat(reply.body().get("state").asString()).isEqualTo(expected);
    }

    private long recruit(Player p) {
        assertThat(post(RECRUIT + "open", p.token(), null).status()).isEqualTo(200);
        Reply confirmed = post(RECRUIT + "confirm", p.token(), "{\"rollNumber\":1}");
        assertThat(confirmed.status()).isEqualTo(200);
        assertThat(balance(p.agencyId())).isEqualTo(600);
        return confirmed.body().get("artistId").asLong();
    }

    private long startFreeSong(Player p, long artist) {
        String slot = """
                {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d}]}
                """.formatted(genreId("BALLAD"), sessionId("VOCAL"), artist);
        Reply started = post(PRODUCTIONS, p.token(), slot);
        assertThat(started.status()).as(String.valueOf(started.body())).isEqualTo(201);
        JsonNode current = started.body().get("current");
        assertThat(current.get("secondsLeft").asLong()).isEqualTo(10);
        assertThat(current.get("cost").asLong()).isZero();
        assertThat(balance(p.agencyId())).isEqualTo(600);
        return started.body().get("productionId").asLong();
    }

    private void release(Player p, long id) {
        Reply reply = post(PRODUCTIONS + "/" + id + "/release", p.token(), null);
        assertThat(reply.status()).as(String.valueOf(reply.body())).isEqualTo(200);
        assertThat(reply.body().get("revenue").asLong()).isEqualTo(180);
        assertThat(reply.body().get("balance").asLong()).isEqualTo(780);
    }

    private record Milestones(Timestamp done, Timestamp skipped) {}

    private Milestones milestones(Player p) {
        return jdbc.sql("SELECT tutorial_done_at, tutorial_skipped_at FROM agency WHERE id = ?")
                .param(p.agencyId()).query((rs, i) -> new Milestones(rs.getTimestamp(1), rs.getTimestamp(2))).single();
    }

    private Timestamp firstRelease(Player p) {
        return jdbc.sql("SELECT released_at FROM `release` WHERE agency_id = ?")
                .param(p.agencyId()).query(Timestamp.class).single();
    }
}
