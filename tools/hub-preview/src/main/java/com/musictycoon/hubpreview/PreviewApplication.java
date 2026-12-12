package com.musictycoon.hubpreview;

import com.musictycoon.agency.hub.HubAccountIdentity;
import com.mysql.cj.jdbc.MysqlDataSource;
import org.springframework.boot.SpringApplication;
import org.springframework.boot.autoconfigure.SpringBootApplication;
import org.springframework.context.annotation.Bean;

import java.util.OptionalLong;
import javax.sql.DataSource;

@SpringBootApplication(scanBasePackages = {"com.musictycoon.agency.hub", "com.musictycoon.hubpreview"})
public class PreviewApplication {
    public static void main(String[] args) {
        SpringApplication.run(PreviewApplication.class,
                "--server.address=127.0.0.1", "--server.port=18786", "--spring.main.banner-mode=off");
    }

    @Bean
    DataSource previewDataSource() {
        String password = System.getenv("HUB_PREVIEW_DB_PASSWORD");
        if (password == null || password.isBlank()) throw new IllegalStateException("Start via the preview launcher");
        MysqlDataSource source = new MysqlDataSource();
        source.setUrl("jdbc:mysql://127.0.0.1:33346/music_agency_erd?sslMode=DISABLED&allowPublicKeyRetrieval=true");
        source.setUser("hub_reader");
        source.setPassword(password);
        return source;
    }

    @Bean
    HubAccountIdentity previewIdentity() {
        return principal -> principal instanceof PreviewSessions.PreviewUser user
                ? OptionalLong.of(user.id()) : OptionalLong.empty();
    }
}
