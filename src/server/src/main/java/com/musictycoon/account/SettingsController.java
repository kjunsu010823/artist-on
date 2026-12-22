package com.musictycoon.account;

import com.musictycoon.common.auth.CurrentAgency;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/** Settings (FR-020): volumes are saved on the server so they follow the account; the provider drives the link button. */
@RestController
@RequestMapping("/api/v1/settings")
class SettingsController {
    /** currentBgmTitle is empty when no BGM is chosen (SCR-019 shows it with a link to the showcase). */
    record Settings(int sfxVolume, int bgmVolume, String provider, boolean googleLinked, String currentBgmTitle) {}

    record Volumes(@Min(0) @Max(100) int sfxVolume, @Min(0) @Max(100) int bgmVolume) {}

    private final JdbcClient jdbc;
    private final CurrentAgency currentAgency;

    SettingsController(JdbcClient jdbc, CurrentAgency currentAgency) {
        this.jdbc = jdbc;
        this.currentAgency = currentAgency;
    }

    @GetMapping
    ResponseEntity<Settings> get() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(read(currentAgency.id()));
    }

    @PutMapping
    ResponseEntity<Settings> put(@Valid @RequestBody Volumes body) {
        long agencyId = currentAgency.id();
        jdbc.sql("UPDATE agency SET sfx_volume = ?, bgm_volume = ? WHERE id = ?")
                .params(body.sfxVolume(), body.bgmVolume(), agencyId).update();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(read(agencyId));
    }

    private Settings read(long agencyId) {
        return jdbc.sql("""
                        SELECT a.sfx_volume, a.bgm_volume, u.provider, COALESCE(s.title, t.title)
                        FROM agency a JOIN user_account u ON u.id = a.user_id LEFT JOIN song s ON s.id = a.current_bgm_song_id
                        LEFT JOIN default_track t ON t.id = a.current_bgm_track_id
                        WHERE a.id = ?
                        """)
                .param(agencyId)
                .query((rs, n) -> new Settings(rs.getInt(1), rs.getInt(2), rs.getString(3), "GOOGLE".equals(rs.getString(3)),
                        rs.getString(4) == null ? "" : rs.getString(4)))
                .single();
    }
}
