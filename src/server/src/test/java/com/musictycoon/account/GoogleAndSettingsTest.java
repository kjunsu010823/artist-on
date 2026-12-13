package com.musictycoon.account;

import static org.assertj.core.api.Assertions.assertThat;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class GoogleAndSettingsTest extends IntegrationTest {

    @Test
    void googleLoginCreatesOnceAndReturnsTheSameAccount() {
        Reply first = post("/api/v1/auth/google", null, "{\"idToken\":\"google:sub-a\"}");
        assertThat(first.status()).isEqualTo(200);
        Reply again = post("/api/v1/auth/google", null, "{\"idToken\":\"google:sub-a\"}");
        assertThat(again.body().get("userId").asLong()).isEqualTo(first.body().get("userId").asLong());
        assertThat(again.body().has("previousLoginAt")).isTrue();
        assertThat(post("/api/v1/auth/google", null, "{\"idToken\":\"forged\"}").code()).isEqualTo("GOOGLE_TOKEN_INVALID");
    }

    @Test
    void guestLinksToGoogleAndKeepsItsProgress() {
        Player guest = newPlayer(500);
        Reply linked = post("/api/v1/auth/google/link", guest.token(), "{\"idToken\":\"google:sub-link\"}");
        assertThat(linked.status()).isEqualTo(200);

        JsonNode login = post("/api/v1/auth/google", null, "{\"idToken\":\"google:sub-link\"}").body();
        assertThat(login.get("userId").asLong()).isEqualTo(guest.userId());
        assertThat(login.get("hasAgency").asBoolean()).isTrue();
        assertThat(post("/api/v1/auth/guest/session", null, "{\"guestKey\":\"" + guest.guestKey() + "\"}").code())
                .isEqualTo("GUEST_KEY_INVALID");
        assertThat(post("/api/v1/auth/google/link", guest.token(), "{\"idToken\":\"google:other\"}").code())
                .isEqualTo("ALREADY_LINKED");

        Player another = newPlayer(0);
        assertThat(post("/api/v1/auth/google/link", another.token(), "{\"idToken\":\"google:sub-link\"}").code())
                .isEqualTo("GOOGLE_ALREADY_USED");
        assertThat(post("/api/v1/auth/google/link", null, "{\"idToken\":\"google:x\"}").status()).isEqualTo(401);
    }

    @Test
    void volumesAreStoredOnTheServer() {
        Player p = newPlayer(0);
        JsonNode defaults = get("/api/v1/settings", p.token()).body();
        assertThat(defaults.get("bgmVolume").asInt()).isEqualTo(80);
        assertThat(defaults.get("provider").asString()).isEqualTo("GUEST");
        assertThat(defaults.get("currentBgmTitle").asString()).isEmpty();

        JsonNode saved = put("/api/v1/settings", p.token(), "{\"sfxVolume\":30,\"bgmVolume\":55}").body();
        assertThat(saved.get("sfxVolume").asInt()).isEqualTo(30);
        assertThat(get("/api/v1/settings", p.token()).body().get("bgmVolume").asInt()).isEqualTo(55);
        assertThat(put("/api/v1/settings", p.token(), "{\"sfxVolume\":101,\"bgmVolume\":0}").status()).isEqualTo(400);
    }
}
