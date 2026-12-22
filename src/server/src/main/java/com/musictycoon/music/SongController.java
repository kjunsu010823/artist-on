package com.musictycoon.music;

import java.sql.Timestamp;
import java.time.Instant;
import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * The showcase (SCR-025): every song with its unlock state, the hub BGM choice (FR-009) and the true ending (FR-010).
 * agency.current_bgm_song_id, current_bgm_track_id and true_ending_at are written only by Junsu's music and production code.
 */
@RestController
@RequestMapping("/api/v1/songs")
class SongController {
    /**
     * {@code tracks} are the default lo-fi songs, free from the start. They sit outside {@code songs}, so the unlock
     * count, the true ending and the per-genre hints ignore them. At most one of the two current ids is non-zero.
     */
    record Showcase(long currentBgmSongId, long currentBgmTrackId, boolean trueEnding, Instant trueEndingAt,
                    int unlockedCount, int totalCount, List<Song> songs, List<Track> tracks) {}

    record Track(long id, String title, String fullMixKey) {}

    /**
     * Locked songs keep their title hidden on the client; {@code next} marks the one the genre unlocks next, whose
     * requirements are the hint the showcase shows (SCR-014).
     */
    record Song(long id, long genreId, String genreName, String title, int unlockOrder, boolean flagship,
                boolean unlocked, boolean next, Instant unlockedAt, int requiredScore, long requiredRevenue,
                String fullMixKey, String rewardVideoKey) {}

    /** A song or a default track (trackId); both 0 turn the BGM back to the default theme. */
    record BgmRequest(Long songId, Long trackId) {
        long song() { return songId == null ? 0 : songId; }
        long track() { return trackId == null ? 0 : trackId; }
    }

    private final JdbcClient jdbc;
    private final CurrentAgency currentAgency;

    SongController(JdbcClient jdbc, CurrentAgency currentAgency) {
        this.jdbc = jdbc;
        this.currentAgency = currentAgency;
    }

    @GetMapping
    ResponseEntity<Showcase> showcase() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(read(currentAgency.id()));
    }

    @PutMapping("/bgm")
    @Transactional
    ResponseEntity<Showcase> bgm(@RequestBody BgmRequest body) {
        long agencyId = currentAgency.id();
        if (body.song() != 0 && body.track() != 0)
            throw new ApiException(HttpStatus.BAD_REQUEST, "BGM_ONE", "곡과 기본 음악 중 하나만 고를 수 있습니다.");
        if (body.song() != 0) {
            boolean unlocked = jdbc.sql("SELECT COUNT(*) FROM unlocked_song WHERE agency_id = ? AND song_id = ?")
                    .params(agencyId, body.song()).query(Long.class).single() > 0;
            if (!unlocked) throw new ApiException(HttpStatus.CONFLICT, "SONG_LOCKED", "해금한 곡만 BGM으로 쓸 수 있습니다.");
        }
        if (body.track() != 0) {
            boolean known = jdbc.sql("SELECT COUNT(*) FROM default_track WHERE id = ?")
                    .param(body.track()).query(Long.class).single() > 0;
            if (!known) throw new ApiException(HttpStatus.NOT_FOUND, "TRACK_NOT_FOUND", "없는 기본 음악입니다.");
        }
        jdbc.sql("UPDATE agency SET current_bgm_song_id = ?, current_bgm_track_id = ? WHERE id = ?")
                .params(body.song() == 0 ? null : body.song(), body.track() == 0 ? null : body.track(), agencyId)
                .update();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(read(agencyId));
    }

    private Showcase read(long agencyId) {
        record Head(Long bgm, Long track, Timestamp ending) {}
        Head head = jdbc.sql("SELECT current_bgm_song_id, current_bgm_track_id, true_ending_at FROM agency WHERE id = ?")
                .param(agencyId)
                .query((rs, n) -> new Head(rs.getObject(1, Long.class), rs.getObject(2, Long.class), rs.getTimestamp(3)))
                .single();
        List<Track> tracks = jdbc.sql("SELECT id, title, full_mix_key FROM default_track ORDER BY sort_order, id")
                .query((rs, n) -> new Track(rs.getLong(1), rs.getString(2), rs.getString(3)))
                .list();
        List<Song> songs = jdbc.sql("""
                        SELECT s.id, g.id, g.name, s.title, s.unlock_order, s.is_flagship, u.unlocked_at,
                               s.full_mix_key, s.reward_video_key, s.required_score, s.required_revenue
                        FROM song s JOIN genre g ON g.id = s.genre_id AND g.released = TRUE
                        LEFT JOIN unlocked_song u ON u.song_id = s.id AND u.agency_id = ?
                        ORDER BY g.sort_order, g.id, s.unlock_order
                        """)
                .param(agencyId)
                .query((rs, n) -> {
                    Timestamp at = rs.getTimestamp(7);
                    boolean unlocked = at != null;
                    return new Song(rs.getLong(1), rs.getLong(2), rs.getString(3), rs.getString(4), rs.getInt(5),
                            rs.getBoolean(6), unlocked, false, unlocked ? at.toInstant() : null, rs.getInt(10),
                            rs.getLong(11), unlocked ? rs.getString(8) : null, unlocked ? rs.getString(9) : null);
                })
                .list();
        // The first locked song of each genre is the next to unlock.
        java.util.Set<Long> seen = new java.util.HashSet<>();
        songs = songs.stream().map(s -> !s.unlocked() && seen.add(s.genreId())
                ? new Song(s.id(), s.genreId(), s.genreName(), s.title(), s.unlockOrder(), s.flagship(), false, true,
                        null, s.requiredScore(), s.requiredRevenue(), null, null)
                : s).toList();
        int unlocked = (int) songs.stream().filter(Song::unlocked).count();
        return new Showcase(head.bgm() == null ? 0 : head.bgm(), head.track() == null ? 0 : head.track(),
                head.ending() != null, head.ending() == null ? null : head.ending().toInstant(), unlocked, songs.size(),
                songs, tracks);
    }
}
