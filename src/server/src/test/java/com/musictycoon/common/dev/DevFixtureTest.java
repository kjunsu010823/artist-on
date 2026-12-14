package com.musictycoon.common.dev;

import static org.assertj.core.api.Assertions.assertThat;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class DevFixtureTest extends IntegrationTest {

    @Test
    void newGuestGetsATestAgencyThatCanFillAllFourSlots() {
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        String token = guest.get("accessToken").asString();
        assertThat(get("/api/v1/productions/board", token).status()).isEqualTo(403);

        Reply created = post("/api/v1/dev/agency?full=true", token, null);
        assertThat(created.status()).isEqualTo(201);
        assertThat(created.body().get("artists").asInt()).isEqualTo(6);
        assertThat(post("/api/v1/dev/agency", token, null).body().get("artists").asInt()).isEqualTo(1); // adds a starter

        JsonNode board = get("/api/v1/productions/board", token).body();
        assertThat(board.get("tutorial").asBoolean()).isTrue();
        assertThat(board.get("artists").size()).isEqualTo(7);
        assertThat(get("/api/v1/hub/hud", token).body().get("balance").asLong()).isEqualTo(600);
        assertThat(post("/api/v1/auth/guest/session", null,
                "{\"guestKey\":\"" + guest.get("guestKey").asString() + "\"}").body().get("hasAgency").asBoolean()).isTrue();
    }

    @Test
    void apiDocsAreServed() {
        Reply docs = get("/v3/api-docs", null);
        assertThat(docs.status()).isEqualTo(200);
        assertThat(docs.body().get("paths").has("/api/v1/productions/{id}/release")).isTrue();
        assertThat(docs.body().get("paths").has("/admin/api/users")).isTrue();
    }
}
