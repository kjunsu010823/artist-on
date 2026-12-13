package com.musictycoon.common.dev;

import java.util.LinkedHashMap;
import java.util.Map;

import com.musictycoon.account.AgencyOnboarding;
import com.musictycoon.common.auth.CurrentAgency;
import org.springframework.boot.autoconfigure.condition.ConditionalOnProperty;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/**
 * LOCAL DEVELOPMENT ONLY (musictycoon.dev.fixtures=true). Gives the logged-in player artists to test the studio
 * with, before recruiting (Seyoung's feature) is connected: the free starter artist from economy.md and, with
 * {@code full=true}, one 실무 member per remaining session so all four slots can be filled. Without an agency it first
 * makes one through the real agency creation ("개발" + user id).
 */
@RestController
@RequestMapping("/api/v1/dev")
@ConditionalOnProperty(name = "musictycoon.dev.fixtures", havingValue = "true")
class DevFixtureController {
    record Created(long agencyId, int artists) {}

    /** Starter 하람 (potential A): experience and hidden limit rank per session, economy.md D-31. */
    private static final Map<String, int[]> STARTER = new LinkedHashMap<>();

    static {
        STARTER.put("VOCAL", new int[] {120, 3});
        STARTER.put("PIANO", new int[] {40, 2});
        STARTER.put("STRINGS", new int[] {0, 1});
        STARTER.put("DRUM", new int[] {30, 2});
        STARTER.put("SYNTH_PAD", new int[] {20, 3});
        STARTER.put("BASS", new int[] {0, 1});
    }

    private final JdbcClient jdbc;
    private final CurrentAgency current;
    private final AgencyOnboarding onboarding;

    DevFixtureController(JdbcClient jdbc, CurrentAgency current, AgencyOnboarding onboarding) {
        this.jdbc = jdbc;
        this.current = current;
        this.onboarding = onboarding;
    }

    @PostMapping("/agency")
    @Transactional
    ResponseEntity<Created> agency(@RequestParam(defaultValue = "false") boolean full) {
        long userId = current.userId();
        long agencyId = current.find().orElseGet(() -> onboarding.create(userId, "개발" + userId).agencyId());

        int artists = 1;
        artist(agencyId, "하람", "A", STARTER);
        if (full) {
            String[][] band = {{"세이지", "PIANO"}, {"네이비", "STRINGS"}, {"플럼", "DRUM"}, {"루미", "SYNTH_PAD"}, {"모리", "BASS"}};
            for (String[] member : band) {
                Map<String, int[]> skills = new LinkedHashMap<>();
                for (String session : STARTER.keySet()) skills.put(session, new int[] {0, 1});
                skills.put(member[1], new int[] {120, 3});
                artist(agencyId, member[0], "C", skills);
                artists++;
            }
        }
        return ResponseEntity.status(HttpStatus.CREATED).body(new Created(agencyId, artists));
    }

    private void artist(long agencyId, String name, String grade, Map<String, int[]> skills) {
        KeyHolder keys = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO artist (owner_agency_id, name, origin, potential_grade) VALUES (?, ?, 'RECRUIT', ?)")
                .params(agencyId, name, grade).update(keys);
        long artistId = keys.getKey().longValue();
        skills.forEach((session, value) -> jdbc.sql("""
                        INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank)
                        SELECT ?, id, ?, ? FROM session WHERE code = ?
                        """).params(artistId, value[0], value[1], session).update());
    }
}
