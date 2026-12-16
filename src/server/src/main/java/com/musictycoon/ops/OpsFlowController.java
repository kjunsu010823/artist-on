package com.musictycoon.ops;

import java.util.List;

import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** Traffic, the ways players take through the app, their sessions, and how the app runs on their phones. */
@RestController
@RequestMapping("/admin/api/ops")
class OpsFlowController {
    private final Traffic traffic;
    private final Flows flows;
    private final ClientHealth health;

    OpsFlowController(Traffic traffic, Flows flows, ClientHealth health) {
        this.traffic = traffic;
        this.flows = flows;
        this.health = health;
    }

    @GetMapping("/traffic")
    Traffic.Overview traffic(@RequestParam(defaultValue = "24") int hours, @RequestParam(defaultValue = "24") int backHours) {
        return traffic.overview(Math.clamp(hours, 1, 720), Math.clamp(backHours, 1, 720));
    }

    @GetMapping("/traffic/week")
    Traffic.Week week() {
        return traffic.week();
    }

    @GetMapping("/flows")
    Flows.Overview flows(@RequestParam(defaultValue = "7") int days, @RequestParam(defaultValue = "") String platform,
                         @RequestParam(defaultValue = "") String version, @RequestParam(defaultValue = "") String who) {
        return flows.overview(filter(days, platform, version, who));
    }

    @GetMapping("/flows/path")
    Flows.Path path(@RequestParam(defaultValue = "7") int days, @RequestParam(defaultValue = "") String platform,
                    @RequestParam(defaultValue = "") String version, @RequestParam(defaultValue = "") String who,
                    @RequestParam(defaultValue = "") String start, @RequestParam(defaultValue = "true") boolean forward,
                    @RequestParam(defaultValue = "4") int steps) {
        return flows.path(filter(days, platform, version, who), start, forward, Math.clamp(steps, 1, 8));
    }

    @GetMapping("/flows/funnel")
    List<Flows.FunnelStep> funnel(@RequestParam(defaultValue = "7") int days, @RequestParam(defaultValue = "") String platform,
                                  @RequestParam(defaultValue = "") String version, @RequestParam(defaultValue = "") String who,
                                  @RequestParam List<String> step) {
        return flows.funnel(filter(days, platform, version, who), step);
    }

    @GetMapping("/sessions")
    List<Flows.Session> sessions(@RequestParam(defaultValue = "all") String kind, @RequestParam(required = false) Long userId,
                                 @RequestParam(defaultValue = "") String query, @RequestParam(defaultValue = "100") int limit) {
        return flows.sessions(kind, userId, query, Math.clamp(limit, 1, 300));
    }

    @GetMapping("/sessions/summary")
    Flows.Sessions summary(@RequestParam(defaultValue = "14") int days) {
        return flows.summary(Math.clamp(days, 1, 90));
    }

    @GetMapping("/sessions/{id}")
    Flows.Replay replay(@PathVariable long id) {
        return flows.replay(id);
    }

    @GetMapping("/client")
    ClientHealth.Health client(@RequestParam(defaultValue = "7") int days) {
        return health.health(Math.clamp(days, 1, 30));
    }

    /** Events are kept for 30 days, so there is nothing to see further back. */
    private static Flows.Filter filter(int days, String platform, String version, String who) {
        return new Flows.Filter(Math.clamp(days, 1, 30), platform, version, who);
    }
}
