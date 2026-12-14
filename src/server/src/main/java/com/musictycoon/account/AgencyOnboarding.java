package com.musictycoon.account;

import java.text.Normalizer;
import java.util.Arrays;
import java.util.Locale;
import java.util.regex.Pattern;

import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.wallet.WalletService;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.jdbc.support.GeneratedKeyHolder;
import org.springframework.jdbc.support.KeyHolder;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

/**
 * First start (FR-001, SCR-020): the player names the agency once. The server makes the agency row, the three
 * facilities at Lv.1 and pays the start money through the wallet so it shows in the ledger. The agency and facility
 * tables belong to Seyoung's feature; this is the only place that inserts them, everything after is hers.
 * The free first artist comes from her tutorial recruit.
 */
@Service
public class AgencyOnboarding {
    public record Created(long agencyId, String name, long currency) {}

    /** Hangul syllables, Latin letters, digits and single inner spaces. */
    private static final Pattern NAME = Pattern.compile("[가-힣A-Za-z0-9]+( [가-힣A-Za-z0-9]+)*");

    private final JdbcClient jdbc;
    private final GameConfig config;
    private final WalletService wallet;

    AgencyOnboarding(JdbcClient jdbc, GameConfig config, WalletService wallet) {
        this.jdbc = jdbc;
        this.config = config;
        this.wallet = wallet;
    }

    /** Normalized name, or a 400 with the reason the screen shows. */
    public String validate(String raw) {
        String name = raw == null ? "" : Normalizer.normalize(raw.strip(), Normalizer.Form.NFC);
        int length = name.codePointCount(0, name.length());
        if (length < 2 || length > 12)
            throw new ApiException(HttpStatus.BAD_REQUEST, "NAME_LENGTH", "기획사 이름은 2~12자로 정해 주세요.");
        if (!NAME.matcher(name).matches())
            throw new ApiException(HttpStatus.BAD_REQUEST, "NAME_CHARACTERS", "한글 · 영문 · 숫자만 쓸 수 있어요. 띄어쓰기는 한 칸만 돼요.");
        // Spaces and digits are ignored so "시 1 발" is caught like "시발".
        String folded = name.replaceAll("[\\s0-9]", "").toLowerCase(Locale.ROOT);
        boolean banned = Arrays.stream(config.find("agency.name.banned").orElse("").split(","))
                .map(word -> word.strip().toLowerCase(Locale.ROOT))
                .anyMatch(word -> !word.isEmpty() && folded.contains(word));
        if (banned) throw new ApiException(HttpStatus.BAD_REQUEST, "NAME_BANNED", "쓸 수 없는 단어가 들어 있어요.");
        return name;
    }

    public boolean isTaken(String name) {
        return jdbc.sql("SELECT COUNT(*) FROM agency WHERE name = ?").param(name).query(Long.class).single() > 0;
    }

    /** Creates the agency for an active account that has none yet. The name cannot be changed later. */
    @Transactional
    public Created create(long userId, String raw) {
        String name = validate(raw);
        String status = jdbc.sql("SELECT status FROM user_account WHERE id = ? FOR UPDATE").param(userId)
                .query(String.class).single();
        if (!"ACTIVE".equals(status))
            throw new ApiException(HttpStatus.FORBIDDEN, "ACCOUNT_RESTRICTED", "이용이 제한된 계정입니다.");
        if (jdbc.sql("SELECT COUNT(*) FROM agency WHERE user_id = ?").param(userId).query(Long.class).single() > 0)
            throw new ApiException(HttpStatus.CONFLICT, "AGENCY_EXISTS", "이미 기획사가 있습니다.");

        KeyHolder keys = new GeneratedKeyHolder();
        try {
            jdbc.sql("INSERT INTO agency (user_id, name, currency) VALUES (?, ?, 0)").params(userId, name).update(keys);
        } catch (DuplicateKeyException e) {
            throw new ApiException(HttpStatus.CONFLICT, "NAME_TAKEN", "이미 있는 기획사 이름이에요.");
        }
        long agencyId = keys.getKey().longValue();
        for (String type : new String[] {"OFFICE", "STUDIO", "PRACTICE"})
            jdbc.sql("INSERT INTO facility (agency_id, type, level) VALUES (?, ?, 1)").params(agencyId, type).update();
        long start = config.getLong("agency.start.currency");
        long balance = start > 0
                ? wallet.earn(agencyId, start, "START_FUNDS", new WalletService.Ref("agency", agencyId))
                : 0;
        return new Created(agencyId, name, balance);
    }
}
