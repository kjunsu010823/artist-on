package com.musictycoon.agency.hub;

import java.sql.SQLException;

import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.stereotype.Component;

/** Keep the preview's fixture principal on the original servlet thread. */
@Component
final class HudDispatch {
    private final HubHudService service;

    HudDispatch(HubHudService service) {
        this.service = service;
    }

    ResponseEntity<HubHudService.Hud> read() throws SQLException {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(service.read());
    }
}
