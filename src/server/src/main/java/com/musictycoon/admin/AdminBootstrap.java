package com.musictycoon.admin;

import com.musictycoon.common.MusicTycoonProperties;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.boot.ApplicationArguments;
import org.springframework.boot.ApplicationRunner;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.security.crypto.password.PasswordEncoder;
import org.springframework.stereotype.Component;

/** Creates the first operator so the admin web can be used at all. Does nothing once any operator exists. */
@Component
class AdminBootstrap implements ApplicationRunner {
    private static final Logger log = LoggerFactory.getLogger(AdminBootstrap.class);

    private final JdbcClient jdbc;
    private final PasswordEncoder passwords;
    private final MusicTycoonProperties properties;

    AdminBootstrap(JdbcClient jdbc, PasswordEncoder passwords, MusicTycoonProperties properties) {
        this.jdbc = jdbc;
        this.passwords = passwords;
        this.properties = properties;
    }

    @Override
    public void run(ApplicationArguments args) {
        String password = properties.admin().bootstrapPassword();
        if (password == null || password.isBlank()) return;
        if (jdbc.sql("SELECT COUNT(*) FROM admin_user").query(Long.class).single() > 0) return;
        if (password.length() < 10) throw new IllegalStateException("MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD needs 10+ characters");
        jdbc.sql("INSERT INTO admin_user (login_id, password_hash, role) VALUES ('admin', ?, 'ADMIN')")
                .param(passwords.encode(password)).update();
        log.info("Created the first operator 'admin'. Remove MUSIC_TYCOON_ADMIN_BOOTSTRAP_PASSWORD now.");
    }
}
