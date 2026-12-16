package com.musictycoon.ops;

import java.net.URI;
import java.net.http.HttpClient;
import java.net.http.HttpRequest;
import java.net.http.HttpResponse;
import java.time.Duration;
import java.util.Map;

import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.stereotype.Component;
import tools.jackson.databind.json.JsonMapper;

/**
 * Sends incidents to a chat room (Mattermost, Slack or Discord incoming webhook). The address comes only from the
 * environment, so nobody can point the server at another host from the console. Empty turns it off.
 */
@Component
class AlertWebhook {
    private static final Logger log = LoggerFactory.getLogger(AlertWebhook.class);

    private final URI target;
    private final JsonMapper json;
    private final HttpClient http = HttpClient.newBuilder().connectTimeout(Duration.ofSeconds(3)).build();

    AlertWebhook(@Value("${musictycoon.ops.alert-webhook-url:}") String url, JsonMapper json) {
        this.target = url.isBlank() ? null : URI.create(url.strip());
        this.json = json;
    }

    boolean configured() {
        return target != null;
    }

    void send(String text) {
        if (target == null) return;
        // Mattermost and Slack read "text", Discord reads "content".
        boolean discord = target.getHost() != null && target.getHost().contains("discord");
        HttpRequest request = HttpRequest.newBuilder(target).timeout(Duration.ofSeconds(5))
                .header("Content-Type", "application/json")
                .POST(HttpRequest.BodyPublishers.ofString(json.writeValueAsString(
                        Map.of(discord ? "content" : "text", "음악 타이쿤 " + text)))).build();
        http.sendAsync(request, HttpResponse.BodyHandlers.discarding()).whenComplete((reply, error) -> {
            // The address is a secret: never log it.
            if (error != null) log.warn("Alert webhook failed: {}", error.getClass().getSimpleName());
            else if (reply.statusCode() >= 300) log.warn("Alert webhook answered {}", reply.statusCode());
        });
    }
}
