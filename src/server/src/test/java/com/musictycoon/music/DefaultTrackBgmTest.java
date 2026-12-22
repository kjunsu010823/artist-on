package com.musictycoon.music;

import static org.assertj.core.api.Assertions.assertThat;

import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import tools.jackson.databind.JsonNode;

/** The default lo-fi tracks: free hub BGM from the start, outside the unlock count and the true ending. */
class DefaultTrackBgmTest extends IntegrationTest {

    @Test
    void everyAgencyCanPlayTheDefaultTracksWithoutUnlocking() {
        Player p = newPlayer(600);

        JsonNode showcase = get("/api/v1/songs", p.token()).body();
        JsonNode tracks = showcase.get("tracks");
        assertThat(tracks.size()).isEqualTo(3);
        assertThat(tracks.get(0).get("fullMixKey").asString()).isEqualTo("mix/lofi/1");
        // Titles must match the client's album list (AlbumPlayer.Titles 7..9).
        assertThat(java.util.List.of(tracks.get(0).get("title").asString(), tracks.get(1).get("title").asString(),
                tracks.get(2).get("title").asString())).containsExactly("새벽 연습실", "비 오는 창가", "아침 햇살 카페");
        assertThat(showcase.get("currentBgmTrackId").asLong()).isZero();
        assertThat(showcase.get("unlockedCount").asInt()).isZero();
        int total = showcase.get("totalCount").asInt();

        long second = tracks.get(1).get("id").asLong();
        JsonNode chosen = put("/api/v1/songs/bgm", p.token(), "{\"trackId\":" + second + "}").body();
        assertThat(chosen.get("currentBgmTrackId").asLong()).isEqualTo(second);
        assertThat(chosen.get("currentBgmSongId").asLong()).isZero();
        assertThat(chosen.get("unlockedCount").asInt()).isZero();          // still nothing unlocked
        assertThat(chosen.get("totalCount").asInt()).isEqualTo(total);     // the ending counts songs only
        assertThat(chosen.get("trueEnding").asBoolean()).isFalse();
        assertThat(get("/api/v1/settings", p.token()).body().get("currentBgmTitle").asString())
                .isEqualTo(tracks.get(1).get("title").asString());

        // Back to the default theme: both ids cleared.
        JsonNode off = put("/api/v1/songs/bgm", p.token(), "{\"songId\":0,\"trackId\":0}").body();
        assertThat(off.get("currentBgmTrackId").asLong()).isZero();
        assertThat(off.get("currentBgmSongId").asLong()).isZero();
        assertThat(get("/api/v1/settings", p.token()).body().get("currentBgmTitle").asString()).isEmpty();
    }

    @Test
    void refusesUnknownTracksAndTwoChoicesAtOnce() {
        Player p = newPlayer(600);
        long track = get("/api/v1/songs", p.token()).body().get("tracks").get(0).get("id").asLong();
        long song = get("/api/v1/songs", p.token()).body().get("songs").get(0).get("id").asLong();

        assertThat(put("/api/v1/songs/bgm", p.token(), "{\"trackId\":999999}").code()).isEqualTo("TRACK_NOT_FOUND");
        assertThat(put("/api/v1/songs/bgm", p.token(), "{\"songId\":" + song + ",\"trackId\":" + track + "}").code())
                .isEqualTo("BGM_ONE");
        // A locked song stays refused even while a default track plays, and the track stays.
        put("/api/v1/songs/bgm", p.token(), "{\"trackId\":" + track + "}");
        assertThat(put("/api/v1/songs/bgm", p.token(), "{\"songId\":" + song + "}").code()).isEqualTo("SONG_LOCKED");
        assertThat(get("/api/v1/songs", p.token()).body().get("currentBgmTrackId").asLong()).isEqualTo(track);
    }
}
