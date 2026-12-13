package com.musictycoon.common;

import java.time.ZoneId;

import org.springframework.boot.context.properties.ConfigurationProperties;

/** Settings under {@code musictycoon.*} in application.yml. */
@ConfigurationProperties("musictycoon")
public record MusicTycoonProperties(ZoneId zone, Auth auth) {
    public record Auth(String jwtSecret, int accessTokenMinutes) {}
}
