package com.musictycoon.agency;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.sql.Timestamp;
import java.util.Map;

import com.musictycoon.artist.ArtistLock;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;

@Transactional
class AgencyContractsTest extends IntegrationTest {
    @Autowired AgencyGrowth growth;
    @Autowired FacilityQuery facilities;
    @Autowired BoothService booths;
    @Autowired ArtistLock artists;

    @Test
    void experienceCrossesThresholdsWithoutLosingExcessAtMaxLevel() {
        long agency = createAgency(createUser(), 0);
        growth.addExp(agency, 99);
        assertGrowth(agency, 99, 1, "1.00");
        growth.addExp(agency, 1);
        assertGrowth(agency, 100, 2, "1.05");
        growth.addExp(agency, 500);
        assertGrowth(agency, 600, 4, "1.15");
        growth.addExp(agency, 410);
        assertGrowth(agency, 1010, 5, "1.20");
    }

    @Test
    void balanceChangesApplyImmediatelyWithoutDemotingAnAgency() {
        long agency = createAgency(createUser(), 0);
        growth.addExp(agency, 300);
        assertGrowth(agency, 300, 3, "1.10");
        jdbc.sql("UPDATE game_config SET `value` = '0,200,400,800,1200' WHERE `key` = 'agency.level.exp'").update();
        jdbc.sql("UPDATE game_config SET `value` = '0.10' WHERE `key` = 'agency.revenue.step'").update();
        growth.addExp(agency, 1);
        assertGrowth(agency, 301, 3, "1.20");
        growth.addExp(agency, 299);
        assertGrowth(agency, 600, 3, "1.20");
        assertThatThrownBy(() -> growth.addExp(agency, -1)).isInstanceOf(IllegalArgumentException.class);
        assertGrowth(agency, 600, 3, "1.20");
    }

    @Test
    void onlyTheStudioLevelControlsRecordingCapacityAndDuration() {
        long agency = createAgency(createUser(), 0);
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'PRACTICE', 3)").param(agency).update();
        assertStudio(agency, 1, "1.0");
        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'STUDIO', 2)").param(agency).update();
        assertStudio(agency, 1, "0.8");
        jdbc.sql("UPDATE facility SET level = 3 WHERE agency_id = ? AND type = 'STUDIO'").param(agency).update();
        assertStudio(agency, 2, "0.6");
    }

    @Test
    void productionAndDeliveryShareBoothsOnlyWithinTheirAgencyWhileInProgress() {
        long agency = createAgency(createUser(), 0);
        long other = createAgency(createUser(), 0);
        assignGig(agency, "EVENT", false);
        assertThat(booths.hasFree(agency)).isTrue();
        assignGig(agency, "DELIVERY", true);
        assertThat(booths.hasFree(agency)).isFalse();
        assertThat(booths.hasFree(other)).isTrue();

        jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, 'STUDIO', 3)").param(agency).update();
        assertThat(booths.hasFree(agency)).isTrue();
        jdbc.sql("""
                        INSERT INTO production (agency_id, genre_id, target_song_id, cost, ends_at)
                        SELECT ?, genre_id, id, 320, CURRENT_TIMESTAMP + INTERVAL 6 MINUTE
                        FROM song WHERE genre_id = ? AND unlock_order = 1
                        """).params(agency, genreId("BALLAD")).update();
        assertThat(booths.hasFree(agency)).isFalse();
        assertThat(booths.hasFree(other)).isTrue();
        jdbc.sql("UPDATE production SET status = 'DONE' WHERE agency_id = ?").param(agency).update();
        assertThat(booths.hasFree(agency)).isTrue();

        jdbc.sql("UPDATE facility SET level = 1 WHERE agency_id = ?").param(agency).update();
        assertThat(booths.hasFree(agency)).isFalse();
        jdbc.sql("UPDATE gig_assignment SET status = 'DONE' WHERE agency_id = ?").param(agency).update();
        assertThat(booths.hasFree(agency)).isTrue();
    }

    @Test
    @Transactional(propagation = Propagation.NOT_SUPPORTED)
    void productionRejectsDeliveryAndTrainingConflictsWithoutChargingOrLockingOtherArtists() {
        Player p = fundedPlayer(600);
        long id = p.agencyId();
        jdbc.sql("UPDATE agency SET tutorial_done_at = CURRENT_TIMESTAMP WHERE id = ?").param(id).update();
        long vocal = createArtist(id, Map.of());
        long piano = createArtist(id, Map.of());
        String body = """
                {"genreId":%d,"slots":[{"sessionId":%d,"artistId":%d},{"sessionId":%d,"artistId":%d}]}
                """.formatted(genreId("BALLAD"), sessionId("VOCAL"), vocal, sessionId("PIANO"), piano);

        assignGig(id, "DELIVERY", true);
        assertThat(post("/api/v1/productions", p.token(), body).code()).isEqualTo("BOOTH_BUSY");
        assertThat(balance(id)).isEqualTo(600);
        jdbc.sql("UPDATE gig_assignment SET status = 'DONE' WHERE agency_id = ?").param(id).update();

        assertThat(artists.occupy(piano, ArtistLock.WorkStatus.TRAINING)).isTrue();
        assertThat(post("/api/v1/productions", p.token(), body).code()).isEqualTo("ARTIST_BUSY");
        assertThat(balance(id)).isEqualTo(600);
        assertThat(jdbc.sql("SELECT status FROM artist WHERE id = ?").param(vocal).query(String.class).single())
                .isEqualTo("IDLE");
        artists.free(piano);

        Reply started = post("/api/v1/productions", p.token(), body);
        assertThat(started.status()).isEqualTo(201);
        assertThat(balance(id)).isEqualTo(420);
        long production = started.body().get("productionId").asLong();
        assertThat(post("/api/v1/productions/" + production + "/cancel", p.token(), null).status()).isEqualTo(200);
        assertThat(booths.hasFree(id)).isTrue();
    }

    private void assertGrowth(long agency, int exp, int level, String multiplier) {
        assertThat(jdbc.sql("SELECT exp FROM agency WHERE id = ?").param(agency).query(Integer.class).single())
                .isEqualTo(exp);
        assertThat(jdbc.sql("SELECT level FROM agency WHERE id = ?").param(agency).query(Integer.class).single())
                .isEqualTo(level);
        assertThat(growth.revenueMultiplier(agency)).isEqualByComparingTo(multiplier);
    }

    private void assertStudio(long agency, int capacity, String time) {
        FacilityQuery.Studio studio = facilities.studio(agency);
        assertThat(studio.boothCount()).isEqualTo(capacity);
        assertThat(studio.productionTimeMultiplier()).isEqualByComparingTo(time);
    }

    private void assignGig(long agency, String kind, boolean usesBooth) {
        long artist = createArtist(agency, Map.of());
        String code = kind + "-" + artist;
        jdbc.sql("""
                        INSERT INTO gig (code, kind, name, session_id, minutes, pay, uses_booth)
                        VALUES (?, ?, ?, ?, 5, 100, ?)
                        """).params(code, kind, kind, sessionId("VOCAL"), usesBooth).update();
        jdbc.sql("""
                        INSERT INTO gig_assignment (agency_id, artist_id, gig_id, pay, started_at, ends_at)
                        SELECT ?, ?, id, pay, ?, ? FROM gig WHERE code = ?
                        """).params(agency, artist, Timestamp.from(clock.instant()),
                        Timestamp.from(clock.instant().plusSeconds(300)), code).update();
    }
}
