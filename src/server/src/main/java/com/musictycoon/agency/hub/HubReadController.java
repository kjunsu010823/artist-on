package com.musictycoon.agency.hub;

import java.security.Principal;
import java.sql.SQLException;
import java.util.List;
import java.util.Optional;

import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.server.ResponseStatusException;

@RestController
@RequestMapping("/api/v1/hub")
public final class HubReadController {
    private final HubAccountIdentity identity;
    private final HubReadRepository repository;
    private final HubHudService hudService;

    public record Items<T>(List<T> items) {}

    public HubReadController(HubAccountIdentity identity, HubReadRepository repository, HubHudService hudService) {
        this.identity = identity;
        this.repository = repository;
        this.hudService = hudService;
    }

    @GetMapping("/hud")
    public ResponseEntity<HubHudService.Hud> hud() throws SQLException {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(hudService.read());
    }

    @GetMapping("/recruit-candidates")
    public ResponseEntity<Items<HubReadRepository.Candidate>> candidates(Principal caller) throws SQLException {
        return privateResponse(repository.candidates(userId(caller)).map(Items::new));
    }

    @GetMapping("/production-genres")
    public ResponseEntity<Items<HubReadRepository.Genre>> genres(Principal caller) throws SQLException {
        return privateResponse(repository.productionGenres(userId(caller)).map(Items::new));
    }

    private long userId(Principal caller) {
        if (caller == null) throw new ResponseStatusException(HttpStatus.UNAUTHORIZED);
        return identity.userId(caller).orElseThrow(() -> new ResponseStatusException(HttpStatus.UNAUTHORIZED));
    }

    private static <T> ResponseEntity<T> privateResponse(Optional<T> result) {
        T body = result.orElseThrow(() -> new ResponseStatusException(HttpStatus.FORBIDDEN));
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(body);
    }
}
