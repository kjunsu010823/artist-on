package com.musictycoon.artist;

import static com.musictycoon.artist.ArtistLock.WorkStatus.ON_GIG;
import static com.musictycoon.artist.ArtistLock.WorkStatus.PRODUCING;
import static com.musictycoon.artist.ArtistLock.WorkStatus.TRAINING;
import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.util.Map;
import java.util.concurrent.CyclicBarrier;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;
import org.springframework.transaction.annotation.Transactional;

class ArtistContractsTest extends IntegrationTest {
    @Autowired ArtistLock lock;
    @Autowired ArtistGrowth growth;

    @Test
    void onlyOneConcurrentAssignmentWinsAndFreeAllowsAnotherJob() throws Exception {
        long artist = artist();
        var start = new CyclicBarrier(2);
        try (var pool = Executors.newFixedThreadPool(2)) {
            var training = pool.submit(() -> {
                start.await(5, TimeUnit.SECONDS);
                return lock.occupy(artist, TRAINING);
            });
            var gig = pool.submit(() -> {
                start.await(5, TimeUnit.SECONDS);
                return lock.occupy(artist, ON_GIG);
            });
            boolean trained = training.get(15, TimeUnit.SECONDS);
            assertThat(gig.get(15, TimeUnit.SECONDS)).isEqualTo(!trained);
            assertThat(status(artist)).isEqualTo(trained ? "TRAINING" : "ON_GIG");
        }
        assertThat(lock.occupy(artist, PRODUCING)).isFalse();
        lock.free(artist);
        assertThat(lock.occupy(artist, PRODUCING)).isTrue();
        lock.free(artist);
        assertThat(status(artist)).isEqualTo("IDLE");
    }

    @Test
    void unsignedAndDiscardedArtistsCannotWorkOrGainExperience() {
        long unsigned = artist(), discarded = artist(), vocal = sessionId("VOCAL");
        jdbc.sql("UPDATE artist SET owner_agency_id = NULL WHERE id = ?").param(unsigned).update();
        jdbc.sql("UPDATE artist SET status = 'DISCARDED' WHERE id = ?").param(discarded).update();
        for (long id : new long[]{unsigned, discarded}) {
            assertThat(lock.occupy(id, TRAINING)).isFalse();
            growth.addExp(id, vocal, 120);
            lock.free(id);
            assertThat(exp(id, vocal)).isZero();
        }
        assertThat(status(unsigned)).isEqualTo("IDLE");
        assertThat(status(discarded)).isEqualTo("DISCARDED");
    }

    @Test
    void hiddenLimitsApplyOnlyToTheSelectedSkillAndExpertKeepsEarningWithoutOverflow() {
        long artist = artist(), other = artist(), vocal = sessionId("VOCAL"), piano = sessionId("PIANO");
        int[] caps = {119, 479, 1199};
        for (int rank = 0; rank < caps.length; rank++) {
            limit(artist, vocal, rank);
            growth.addExp(artist, vocal, Integer.MAX_VALUE);
            assertThat(exp(artist, vocal)).isEqualTo(caps[rank]);
            assertThat(growth.rankOf(artist, vocal)).isEqualTo(rank);
        }
        limit(artist, vocal, 3);
        growth.addExp(artist, vocal, 21);
        assertThat(exp(artist, vocal)).isEqualTo(1220);
        assertThat(growth.rankOf(artist, vocal)).isEqualTo(3);
        growth.addExp(artist, vocal, Integer.MAX_VALUE);
        assertThat(exp(artist, vocal)).isEqualTo(Integer.MAX_VALUE);
        assertThatThrownBy(() -> growth.addExp(artist, vocal, -1)).isInstanceOf(IllegalArgumentException.class);
        assertThat(exp(artist, piano)).isZero();
        assertThat(exp(other, vocal)).isZero();
    }

    @Test
    @Transactional
    void rankAndLimitReadTheSameLiveThresholds() {
        long artist = artist(), vocal = sessionId("VOCAL");
        limit(artist, vocal, 1);
        growth.addExp(artist, vocal, 100);
        assertThat(growth.rankOf(artist, vocal)).isZero();
        jdbc.sql("UPDATE game_config SET `value` = '0,100,300,900' WHERE `key` = 'artist.rank.exp'").update();
        assertThat(growth.rankOf(artist, vocal)).isEqualTo(1);
        growth.addExp(artist, vocal, 201);
        assertThat(exp(artist, vocal)).isEqualTo(299);
    }

    private long artist() {
        return createArtist(createAgency(createUser(), 0), Map.of());
    }

    private void limit(long artist, long session, int rank) {
        jdbc.sql("UPDATE artist_skill SET limit_rank = ? WHERE artist_id = ? AND session_id = ?")
                .params(rank, artist, session).update();
    }

    private int exp(long artist, long session) {
        return jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                .params(artist, session).query(Integer.class).single();
    }

    private String status(long artist) {
        return jdbc.sql("SELECT status FROM artist WHERE id = ?").param(artist).query(String.class).single();
    }
}
