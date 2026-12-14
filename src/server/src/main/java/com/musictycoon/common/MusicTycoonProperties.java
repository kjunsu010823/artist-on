package com.musictycoon.common;

import java.time.ZoneId;
import java.util.List;

import org.springframework.boot.context.properties.ConfigurationProperties;

/** Settings under {@code musictycoon.*} in application.yml. */
@ConfigurationProperties("musictycoon")
public record MusicTycoonProperties(ZoneId zone, Auth auth, Admin admin) {
    /**
     * @param googleClientIds OAuth client ids whose Google ID tokens are accepted (Android and web). Empty turns
     *                        Google login off with 503 GOOGLE_NOT_CONFIGURED.
     */
    public record Auth(String jwtSecret, int accessTokenMinutes, List<String> googleClientIds) {
        public List<String> googleClientIds() {
            return googleClientIds == null ? List.of()
                    : googleClientIds.stream().filter(id -> id != null && !id.isBlank()).toList();
        }
    }

    /**
     * @param bootstrapPassword creates the first ADMIN account "admin" when there is no operator yet; empty skips it
     */
    public record Admin(int accessTokenMinutes, String bootstrapPassword) {}
}
