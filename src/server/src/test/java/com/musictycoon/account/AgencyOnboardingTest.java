package com.musictycoon.account;

import static org.assertj.core.api.Assertions.assertThat;

import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

class AgencyOnboardingTest extends IntegrationTest {

    private String guest() {
        return post("/api/v1/auth/guest", null, null).body().get("accessToken").asString();
    }

    private Reply create(String token, String name) {
        return post("/api/v1/agency", token, "{\"name\":\"" + name + "\"}");
    }

    @Test
    void firstStartMakesTheAgencyWithStartMoneyAndThreeFacilities() {
        String token = guest();
        assertThat(get("/api/v1/hub/hud", token).status()).isEqualTo(403);

        Reply created = create(token, "  별빛 기획  ");
        assertThat(created.status()).isEqualTo(201);
        assertThat(created.body().get("name").asString()).isEqualTo("별빛 기획");
        assertThat(created.body().get("currency").asLong()).isEqualTo(600);
        long agencyId = created.body().get("agencyId").asLong();

        assertThat(get("/api/v1/hub/hud", token).body().get("balance").asLong()).isEqualTo(600);
        assertThat(jdbc.sql("SELECT GROUP_CONCAT(type ORDER BY type) FROM facility WHERE agency_id = ? AND level = 1")
                .param(agencyId).query(String.class).single()).isEqualTo("OFFICE,PRACTICE,STUDIO");
        assertThat(jdbc.sql("SELECT reason FROM currency_ledger WHERE agency_id = ?").param(agencyId)
                .query(String.class).single()).isEqualTo("START_FUNDS");
        assertThat(get("/api/v1/productions/board", token).body().get("tutorial").asBoolean()).isTrue();

        assertThat(create(token, "다른이름").code()).isEqualTo("AGENCY_EXISTS");
    }

    @Test
    void namesAreCheckedLengthCharactersBannedWordsAndUniqueness() {
        String token = guest();
        assertThat(create(token, "가").code()).isEqualTo("NAME_LENGTH");
        assertThat(create(token, "열세글자가넘는아주긴기획사이름").code()).isEqualTo("NAME_LENGTH");
        assertThat(create(token, "별빛!기획").code()).isEqualTo("NAME_CHARACTERS");
        assertThat(create(token, "별빛  기획").code()).isEqualTo("NAME_CHARACTERS");
        assertThat(create(token, "진짜 운영자").code()).isEqualTo("NAME_BANNED");
        assertThat(create(token, "Admin Music").code()).isEqualTo("NAME_BANNED");
        assertThat(create(token, "시1발 레코드").code()).isEqualTo("NAME_BANNED");   // digits are ignored
        assertThat(create(token, "존나 좋은").code()).isEqualTo("NAME_BANNED");

        assertThat(create(token, "달빛레코드").status()).isEqualTo(201);
        String other = guest();
        assertThat(create(other, "달빛레코드").code()).isEqualTo("NAME_TAKEN");

        JsonNode taken = get("/api/v1/agency/name-check?name=" + enc("달빛레코드"), other).body();
        assertThat(taken.get("available").asBoolean()).isFalse();
        assertThat(taken.get("code").asString()).isEqualTo("NAME_TAKEN");
        JsonNode free = get("/api/v1/agency/name-check?name=" + enc("햇살레코드"), other).body();
        assertThat(free.get("available").asBoolean()).isTrue();
    }

    @Test
    void suspendedAccountsCannotCreateOne() {
        JsonNode guest = post("/api/v1/auth/guest", null, null).body();
        jdbc.sql("UPDATE user_account SET status = 'SUSPENDED' WHERE id = ?").param(guest.get("userId").asLong()).update();
        assertThat(create(guest.get("accessToken").asString(), "정지된곳").code()).isEqualTo("ACCOUNT_RESTRICTED");
    }

    private static String enc(String s) {
        return URLEncoder.encode(s, StandardCharsets.UTF_8);
    }
}
