package com.musictycoon.common.time;

import java.time.Clock;
import java.time.Instant;
import java.time.LocalDate;
import java.time.ZoneId;

import com.musictycoon.common.MusicTycoonProperties;
import org.springframework.stereotype.Component;

/**
 * Server time. Every timer (production, training, gig, auction) is judged with this, never with the client clock.
 * Stored values are instants; {@link #today()} is the Korean calendar day used for daily rows such as login_history.
 */
@Component
public class GameClock {
    private final Clock clock;
    private final ZoneId zone;

    public GameClock(Clock clock, MusicTycoonProperties properties) {
        this.clock = clock;
        this.zone = properties.zone();
    }

    public Instant now() {
        return clock.instant();
    }

    public LocalDate today() {
        return LocalDate.ofInstant(now(), zone);
    }

    public ZoneId zone() {
        return zone;
    }
}
