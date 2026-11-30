package com.musictycoon.server;

import java.time.Instant;

import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
class SystemTimeController {

    @GetMapping("/api/v1/system/time")
    SystemTime currentTime() {
        return new SystemTime(Instant.now());
    }

    record SystemTime(Instant serverTime) {
    }
}
