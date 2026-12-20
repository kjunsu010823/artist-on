package com.musictycoon.ops;

import java.util.Set;

/** One channel of the console: a group of player API paths that can be watched and locked together. */
enum Domain {
    ACCOUNT("계정·가입", "신규 가입", "/api/v1/auth", "/api/v1/agency", "/api/v1/settings"),
    HUB("사옥·요약", null, "/api/v1/hub", "/api/v1/summary", "/api/v1/tutorial"),
    STUDIO("제작·발매", "새 녹음 · 발매", "/api/v1/productions", "/api/v1/songs"),
    RECRUIT("영입", "영입 · 재굴림", "/api/v1/artists"),
    TRAINING("훈련", "새 훈련", "/api/v1/trainings"),
    GIG("일감", "새 일감", "/api/v1/gigs"),
    AUCTION("경매", "입찰 · 반환금 수령", "/api/v1/auctions"),
    FACILITY("시설", "시설 개선", "/api/v1/facilities"),
    MAIL("우편·알림", "우편 수령", "/api/v1/mail", "/api/v1/notifications"),
    AI("AI 매니저", "AI 질문", "/api/v1/ai"),
    OTHER("기타", null);

    final String label;
    /** What stops when the channel is locked; null when it cannot be locked. */
    final String locks;
    private final String[] prefixes;

    Domain(String label, String locks, String... prefixes) {
        this.label = label;
        this.locks = locks;
        this.prefixes = prefixes;
    }

    static Domain of(String path) {
        for (Domain d : values())
            for (String prefix : d.prefixes)
                if (path.startsWith(prefix) && (path.length() == prefix.length() || path.charAt(prefix.length()) == '/'))
                    return d;
        return OTHER;
    }

    private static final Set<String> SIGN_UP = Set.of("/api/v1/auth/guest", "/api/v1/agency");

    /**
     * A lock only refuses requests that start something new. Reads stay open so screens keep working, existing players
     * can always log in, and notifications can still be marked read.
     */
    boolean blocks(String method, String path) {
        if (locks == null || method.equals("GET")) return false;
        if (this == ACCOUNT) return SIGN_UP.contains(path);
        if (this == MAIL) return path.startsWith("/api/v1/mail");
        return true;
    }
}
