package com.musictycoon.artist;

import java.util.ArrayList;
import java.util.Arrays;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.concurrent.ThreadLocalRandom;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/** FR-003. Only a server-generated roll number can be selected. Neither the hidden limits nor a price cross the wire. */
@Service
class FirstRecruitService {
    record Skill(String code, String name, int exp, int rank) {}
    record Roll(int rollNumber, List<Skill> skills) {}
    record Offer(String status, long artistId, String name, String potentialGrade, int remainingRerolls,
                 int selectedRollNumber, List<Roll> rolls) {}

    private record Candidate(long id, long artistId, String name, String grade, int selected) {}
    private record Session(long id, String code) {}

    // D-33: 하람's A-grade limits, matching the studio starter. Assigned only once, before the first reroll.
    private static final Map<String, Integer> LIMITS = Map.of(
            "VOCAL", 3, "PIANO", 2, "STRINGS", 1, "DRUM", 2, "SYNTH_PAD", 3, "BASS", 1);

    private final JdbcClient jdbc;
    private final GameConfig config;

    FirstRecruitService(JdbcClient jdbc, GameConfig config) {
        this.jdbc = jdbc;
        this.config = config;
    }

    @Transactional
    public Offer open(long agencyId) {
        Candidate candidate = lock(agencyId);
        if (candidate != null && candidate.selected() != 0) return offer(candidate);
        if (hasArtists(agencyId))
            return new Offer("INELIGIBLE", 0, "", "", 0, 0, List.of());
        if (candidate == null) {
            candidate = createCandidate(agencyId);
            addRoll(candidate, 1);
        }
        return offer(candidate);
    }

    @Transactional
    public Offer reroll(long agencyId, int expectedRollCount) {
        Candidate candidate = requireCandidate(agencyId);
        if (candidate.selected() != 0) throw alreadyRecruited();
        int count = jdbc.sql("SELECT MAX(roll_number) FROM recruit_roll WHERE candidate_id = ?")
                .param(candidate.id()).query(Integer.class).single();
        if (expectedRollCount != count)
            throw conflict("STALE_ROLL_COUNT", "결과가 바뀌었어요. 지금까지 나온 결과를 다시 확인해 주세요.");
        if (count > config.getInt("artist.first.rerolls"))
            throw conflict("REROLL_LIMIT", "다시 굴릴 기회를 모두 사용했어요.");
        addRoll(candidate, count + 1);
        return offer(candidate);
    }

    @Transactional
    public Offer confirm(long agencyId, int rollNumber) {
        Candidate candidate = requireCandidate(agencyId);
        if (candidate.selected() != 0) {
            if (candidate.selected() == rollNumber) return offer(candidate);
            throw alreadyRecruited();
        }
        int skills = jdbc.sql("SELECT COUNT(*) FROM recruit_roll WHERE candidate_id = ? AND roll_number = ?")
                .params(candidate.id(), rollNumber).query(Integer.class).single();
        if (skills != LIMITS.size())
            throw new ApiException(HttpStatus.BAD_REQUEST, "INVALID_ROLL", "이미 나온 결과 중 하나를 골라 주세요.");

        int granted = jdbc.sql("UPDATE artist SET owner_agency_id = ? WHERE id = ? AND owner_agency_id IS NULL")
                .params(agencyId, candidate.artistId()).update();
        if (granted != 1) throw alreadyRecruited();
        jdbc.sql("""
                        UPDATE artist_skill s JOIN recruit_roll r ON r.session_id = s.session_id
                        SET s.exp = r.exp WHERE s.artist_id = ? AND r.candidate_id = ? AND r.roll_number = ?
                        """).params(candidate.artistId(), candidate.id(), rollNumber).update();
        jdbc.sql("UPDATE recruit_candidate SET status = 'RECRUITED', selected_roll = ? WHERE id = ?")
                .params(rollNumber, candidate.id()).update();
        return offer(new Candidate(candidate.id(), candidate.artistId(), candidate.name(), candidate.grade(), rollNumber));
    }

    /** Lock before the first snapshot read. A second device must see the previous transaction's committed rolls. */
    private Candidate lock(long agencyId) {
        jdbc.sql("SELECT id FROM agency WHERE id = ? FOR UPDATE").param(agencyId).query(Long.class).single();
        return jdbc.sql("""
                        SELECT c.id, c.artist_id, a.name, a.potential_grade, c.selected_roll
                        FROM recruit_candidate c JOIN artist a ON a.id = c.artist_id
                        WHERE c.first_agency_id = ?
                        """).param(agencyId)
                .query((r, i) -> new Candidate(r.getLong(1), r.getLong(2), r.getString(3), r.getString(4), r.getInt(5)))
                .optional().orElse(null);
    }

    private Candidate requireCandidate(long agencyId) {
        Candidate candidate = lock(agencyId);
        if ((candidate == null || candidate.selected() == 0) && hasArtists(agencyId))
            throw conflict("FIRST_RECRUIT_INELIGIBLE", "이미 아티스트를 보유한 기획사예요.");
        if (candidate == null)
            throw conflict("FIRST_RECRUIT_NOT_OPEN", "첫 영입 화면을 먼저 열어 주세요.");
        return candidate;
    }

    // Includes existing development bands, discarded artists and previous contracts that changed hands.
    private boolean hasArtists(long agencyId) {
        return jdbc.sql("""
                        SELECT EXISTS(SELECT 1 FROM artist WHERE owner_agency_id = ?)
                            OR EXISTS(SELECT 1 FROM recruit_candidate WHERE agency_id = ? AND status = 'RECRUITED')
                            OR EXISTS(SELECT 1 FROM production WHERE agency_id = ?)
                        """).params(agencyId, agencyId, agencyId).query(Boolean.class).single();
    }

    private Candidate createCandidate(long agencyId) {
        var artist = new GeneratedKeyHolder();
        jdbc.sql("INSERT INTO artist (name, origin, potential_grade) VALUES ('하람', 'RECRUIT', 'A')").update(artist);
        long artistId = artist.getKey().longValue();
        var candidate = new GeneratedKeyHolder();
        jdbc.sql("""
                        INSERT INTO recruit_candidate (agency_id, artist_id, cost, required_level, status, selected_roll)
                        VALUES (?, ?, 0, 1, 'FIRST_OPEN', 0)
                        """).params(agencyId, artistId).update(candidate);
        return new Candidate(candidate.getKey().longValue(), artistId, "하람", "A", 0);
    }

    private void addRoll(Candidate candidate, int rollNumber) {
        List<Session> sessions = jdbc.sql("SELECT id, code FROM session WHERE code IN (:codes) ORDER BY id")
                .param("codes", LIMITS.keySet()).query((r, i) -> new Session(r.getLong(1), r.getString(2))).list();
        if (sessions.size() != LIMITS.size()) throw new IllegalStateException("Missing first-recruit sessions");
        int vocal = thresholds()[1];
        int rest = config.getInt("artist.first.exp") - vocal;
        if (rest < 0 || rest >= vocal) throw new IllegalStateException("Invalid first-recruit experience budget");

        // Four ordered separators split 90 points into five non-negative amounts with equal odds per allocation.
        int count = sessions.size() - 1;
        int[] separators = ThreadLocalRandom.current().ints(1, rest + count)
                .distinct().limit(count - 1).sorted().toArray();
        int next = 0, previous = 0;
        for (Session session : sessions) {
            int exp = vocal;
            if (!session.code().equals("VOCAL")) {
                int separator = next < separators.length ? separators[next++] : rest + count;
                exp = separator - previous - 1;
                previous = separator;
            }
            if (rollNumber == 1) {
                jdbc.sql("INSERT INTO artist_skill (artist_id, session_id, exp, limit_rank) VALUES (?, ?, ?, ?)")
                        .params(candidate.artistId(), session.id(), exp, LIMITS.get(session.code())).update();
            }
            jdbc.sql("INSERT INTO recruit_roll (candidate_id, roll_number, session_id, exp) VALUES (?, ?, ?, ?)")
                    .params(candidate.id(), rollNumber, session.id(), exp).update();
        }
    }

    /** Always read the original snapshots, including after the artist has trained or moved to another agency. */
    private Offer offer(Candidate candidate) {
        int[] thresholds = thresholds();
        var skills = new LinkedHashMap<Integer, List<Skill>>();
        jdbc.sql("""
                        SELECT r.roll_number, s.code, s.name, r.exp
                        FROM recruit_roll r JOIN session s ON s.id = r.session_id
                        WHERE r.candidate_id = ? ORDER BY r.roll_number, r.session_id
                        """).param(candidate.id()).query(r -> {
                    int exp = r.getInt(4);
                    int rank = 0;
                    while (rank + 1 < thresholds.length && exp >= thresholds[rank + 1]) rank++;
                    skills.computeIfAbsent(r.getInt(1), k -> new ArrayList<>())
                            .add(new Skill(r.getString(2), r.getString(3), exp, rank));
                });
        List<Roll> rolls = skills.entrySet().stream().map(e -> new Roll(e.getKey(), e.getValue())).toList();
        boolean recruited = candidate.selected() > 0;
        int remaining = recruited ? 0 : Math.max(0, config.getInt("artist.first.rerolls") + 1 - rolls.size());
        return new Offer(recruited ? "RECRUITED" : "AVAILABLE", candidate.artistId(), candidate.name(),
                candidate.grade(), remaining, candidate.selected(), rolls);
    }

    private int[] thresholds() {
        return Arrays.stream(config.get("artist.rank.exp").split(",")).mapToInt(v -> Integer.parseInt(v.trim())).toArray();
    }

    private static ApiException alreadyRecruited() {
        return conflict("ALREADY_RECRUITED", "첫 아티스트 영입을 이미 완료했어요.");
    }

    private static ApiException conflict(String code, String message) {
        return new ApiException(HttpStatus.CONFLICT, code, message);
    }
}
