package com.musictycoon.ops;

import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.time.Duration;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.concurrent.ConcurrentHashMap;
import java.util.concurrent.locks.ReentrantLock;

import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.http.MediaType;
import org.springframework.stereotype.Component;
import org.springframework.web.servlet.mvc.method.annotation.SseEmitter;
import tools.jackson.databind.json.JsonMapper;

/** Pushes the snapshot every 2 seconds, and game events and alerts as they happen, to every open console (SSE). */
@Component
class LiveHub implements OpsTasks.Source {
    private static final int MAX_VIEWERS = 50;
    private static final MediaType UTF8 = new MediaType(MediaType.TEXT_PLAIN, StandardCharsets.UTF_8);

    private static final class Viewer {
        final SseEmitter emitter;
        /** Not synchronized: a blocked virtual thread must not hold its carrier thread. */
        final ReentrantLock turn = new ReentrantLock(true);

        Viewer(SseEmitter emitter) {
            this.emitter = emitter;
        }
    }

    private final Pulse pulse;
    private final GameFeed feed;
    private final JsonMapper json;
    private final Set<Viewer> viewers = ConcurrentHashMap.newKeySet();

    LiveHub(Pulse pulse, GameFeed feed, JsonMapper json) {
        this.pulse = pulse;
        this.feed = feed;
        this.json = json;
    }

    /** @param lifetime the rest of the operator's token; the console connects again with a new one */
    SseEmitter open(Duration lifetime) {
        if (viewers.size() >= MAX_VIEWERS)
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "TOO_MANY_VIEWERS", "실시간 화면을 너무 많이 열었습니다.");
        SseEmitter emitter = new SseEmitter(Math.clamp(lifetime.toMillis(), 1000L, 30 * 60_000L));
        Viewer viewer = new Viewer(emitter);
        emitter.onCompletion(() -> viewers.remove(viewer));
        emitter.onTimeout(emitter::complete);
        emitter.onError(e -> viewers.remove(viewer));
        viewers.add(viewer);
        send(viewer, "hello", json.writeValueAsString(Map.of("events", feed.recent(), "snapshot", pulse.snapshot())));
        return emitter;
    }

    @Override
    public List<OpsTasks.Task> tasks() {
        // Apart, so that a slow database delays the events but not the pulse of the server.
        return List.of(OpsTasks.Task.everyProcess("실시간 송출", Duration.ofSeconds(2), this::sendSnapshot),
                OpsTasks.Task.everyProcess("게임 이벤트 읽기", Duration.ofSeconds(2), this::sendEvents));
    }

    void sendSnapshot() {
        if (!viewers.isEmpty()) broadcast("snapshot", pulse.snapshot());
    }

    void sendEvents() {
        List<GameFeed.Event> events = feed.poll();
        if (!events.isEmpty()) broadcast("events", events);
    }

    void broadcast(String name, Object data) {
        if (viewers.isEmpty()) return;
        String text = json.writeValueAsString(data);
        for (Viewer viewer : viewers) {
            // One slow browser must not hold up the others: it skips snapshots until it catches up.
            if (name.equals("snapshot") && viewer.turn.isLocked()) continue;
            Thread.startVirtualThread(() -> send(viewer, name, text));
        }
    }

    private void send(Viewer viewer, String name, String data) {
        viewer.turn.lock();
        try {
            viewer.emitter.send(SseEmitter.event().name(name).data(data, UTF8));
        } catch (IOException | IllegalStateException e) {
            viewers.remove(viewer);
            viewer.emitter.complete();
        } finally {
            viewer.turn.unlock();
        }
    }

    int viewers() {
        return viewers.size();
    }
}
