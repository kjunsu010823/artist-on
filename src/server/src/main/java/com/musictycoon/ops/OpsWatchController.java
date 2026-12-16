package com.musictycoon.ops;

import java.time.Duration;
import java.time.Instant;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

import com.musictycoon.admin.CurrentAdmin;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.http.MediaType;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.servlet.mvc.method.annotation.SseEmitter;

/** Watching: live stream, server performance, errors, alert rules and incidents. GET needs VIEWER, the rest OPERATOR. */
@RestController
@RequestMapping("/admin/api/ops")
class OpsWatchController {
    record RuleBody(@NotBlank @Size(max = 80) String name, @NotBlank @Size(max = 40) String metric,
                    @Pattern(regexp = "GT|LT") String comparator, double threshold, @Min(0) @Max(86400) int forSeconds,
                    @Pattern(regexp = "INFO|WARN|CRIT") String severity, boolean enabled) {
        Alerts.Rule rule() {
            return new Alerts.Rule(0, name.strip(), metric, comparator, threshold, forSeconds, severity, enabled);
        }
    }

    record NoteBody(@NotBlank @Size(max = 1000) String body) {}

    record IncidentDetail(Alerts.Incident incident, Metrics.Definition metric, List<Alerts.Note> notes) {}

    private final LiveHub live;
    private final Pulse pulse;
    private final MinuteHistory history;
    private final Telemetry telemetry;
    private final SqlProbe sql;
    private final ServerInspector inspector;
    private final ErrorJournal errors;
    private final Alerts alerts;
    private final AlertWebhook webhook;
    private final CurrentAdmin admin;

    OpsWatchController(LiveHub live, Pulse pulse, MinuteHistory history, Telemetry telemetry, SqlProbe sql,
                       ServerInspector inspector, ErrorJournal errors, Alerts alerts, AlertWebhook webhook, CurrentAdmin admin) {
        this.live = live;
        this.pulse = pulse;
        this.history = history;
        this.telemetry = telemetry;
        this.sql = sql;
        this.inspector = inspector;
        this.errors = errors;
        this.alerts = alerts;
        this.webhook = webhook;
        this.admin = admin;
    }

    @GetMapping(path = "/live", produces = MediaType.TEXT_EVENT_STREAM_VALUE)
    SseEmitter live(jakarta.servlet.http.HttpServletResponse response) {
        response.setHeader("Cache-Control", "no-store");
        response.setHeader("X-Accel-Buffering", "no"); // nginx must pass each event on at once
        return live.open(Duration.between(Instant.now(), admin.tokenExpiresAt()));
    }

    @GetMapping("/snapshot")
    Pulse.Snapshot snapshot() {
        return pulse.snapshot();
    }

    @GetMapping("/history")
    List<MinuteHistory.Point> history(@RequestParam(defaultValue = "1") int hours) {
        return hours <= 1 ? history.lastHour() : history.stored(Math.min(hours, 24 * 30));
    }

    @GetMapping("/apm")
    Map<String, Object> apm(@RequestParam(defaultValue = "15") int minutes) {
        long now = Instant.now().getEpochSecond();
        int span = Math.clamp(minutes, 1, 60);
        Map<String, Object> result = new LinkedHashMap<>();
        result.put("routes", telemetry.routes(span));
        result.put("latencyEdges", LatencyHistogram.EDGES);
        result.put("latency", telemetry.total.window(now, span * 60).bins);
        result.put("server", pulse.server());
        return result;
    }

    @GetMapping("/apm/timeline")
    Telemetry.Timeline timeline() {
        return telemetry.timeline();
    }

    @GetMapping("/traces")
    List<Telemetry.Trace> traces(@RequestParam(defaultValue = "slow") String kind, @RequestParam(defaultValue = "100") int limit) {
        return telemetry.traces(kind, Math.clamp(limit, 1, 400));
    }

    @GetMapping("/sql")
    List<SqlProbe.Statement> sql(@RequestParam(defaultValue = "total") String order) {
        return sql.top(order, 60);
    }

    @GetMapping("/jobs")
    ServerInspector.Jobs jobs() {
        return inspector.jobs();
    }

    @GetMapping("/database")
    ServerInspector.Database database() {
        return inspector.database();
    }

    @GetMapping("/errors")
    List<ErrorJournal.Problem> errors() {
        return errors.problems();
    }

    @GetMapping("/alerts")
    Map<String, Object> alerts() {
        return Map.of("rules", alerts.status(), "metrics", Metrics.ALL, "webhook", webhook.configured());
    }

    @PostMapping("/alerts")
    Alerts.Rule createRule(@Valid @RequestBody RuleBody body) {
        return alerts.saveRule(admin.id(), null, body.rule());
    }

    @PutMapping("/alerts/{id}")
    Alerts.Rule updateRule(@PathVariable long id, @Valid @RequestBody RuleBody body) {
        return alerts.saveRule(admin.id(), id, body.rule());
    }

    @GetMapping("/incidents")
    List<Alerts.Incident> incidents() {
        return alerts.incidents(100);
    }

    @GetMapping("/incidents/{id}")
    IncidentDetail incident(@PathVariable long id) {
        Alerts.Incident incident = alerts.find(id);
        return new IncidentDetail(incident, Metrics.find(incident.metric()), alerts.notes(id));
    }

    @PostMapping("/incidents/{id}/ack")
    Alerts.Incident acknowledge(@PathVariable long id) {
        return alerts.acknowledge(admin.id(), id);
    }

    @PostMapping("/incidents/{id}/notes")
    Alerts.Note note(@PathVariable long id, @Valid @RequestBody NoteBody body) {
        return alerts.comment(admin.id(), id, body.body());
    }
}
