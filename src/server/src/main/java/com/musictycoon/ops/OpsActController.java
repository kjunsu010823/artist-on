package com.musictycoon.ops;

import java.time.Instant;
import java.util.ArrayList;
import java.util.List;
import java.util.Map;

import com.musictycoon.admin.CurrentAdmin;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.http.HttpStatus;
import org.springframework.transaction.support.TransactionTemplate;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.PutMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** Acting on the running game: maintenance, channel locks, balance patches and campaigns. Everything is audited. */
@RestController
@RequestMapping("/admin/api/ops")
class OpsActController {
    record Channel(String id, String label, String locks, boolean locked, String message) {}

    record Control(Gate.Maintenance maintenance, boolean active, List<Channel> channels) {}

    record MaintenanceBody(boolean enabled, Instant startsAt, Instant endsAt, @Size(max = 200) String message,
                           @Size(max = 50) List<@NotNull Long> allowUserIds) {}

    record LockBody(boolean locked, @Size(max = 200) String message) {}

    record ChangeBody(@NotBlank @Size(max = 140) String target, @NotBlank @Size(max = 1024) String newValue) {}

    record PatchBody(@NotBlank @Size(max = 120) String title, @Size(max = 2000) String note,
                     @NotNull @Size(min = 1, max = 100) List<@Valid @NotNull ChangeBody> changes) {
        BalancePatches.Draft draft() {
            return new BalancePatches.Draft(title, note,
                    changes.stream().map(c -> new BalancePatches.Change(c.target(), null, c.newValue())).toList());
        }
    }

    record SubmitBody(@Size(max = 60_000) String forecast) {}

    record ApproveBody(@Size(max = 500) String note, Instant applyAt) {}

    record ReasonBody(@NotBlank @Size(max = 500) String reason) {}

    record CampaignBody(@Pattern(regexp = "MAIL|NOTICE") @NotNull String kind, @NotBlank @Size(max = 100) String title,
                        @Size(max = 380) String body, @Min(0) @Max(1_000_000) long currencyAmount, Long itemId,
                        @Min(0) @Max(10_000) int itemQty, Campaigns.Segment segment, @NotBlank @Size(max = 500) String reason,
                        Instant sendAt) {}

    record PreviewBody(Campaigns.Segment segment, long currencyAmount) {}

    private final Gate gate;
    private final BalanceCatalog catalog;
    private final BalancePatches patches;
    private final Campaigns campaigns;
    private final OpsAudit audit;
    private final LiveHub live;
    private final GameClock clock;
    private final TransactionTemplate tx;
    private final CurrentAdmin admin;

    OpsActController(Gate gate, BalanceCatalog catalog, BalancePatches patches, Campaigns campaigns, OpsAudit audit,
                     LiveHub live, GameClock clock, TransactionTemplate tx, CurrentAdmin admin) {
        this.gate = gate;
        this.catalog = catalog;
        this.patches = patches;
        this.campaigns = campaigns;
        this.audit = audit;
        this.live = live;
        this.clock = clock;
        this.tx = tx;
        this.admin = admin;
    }

    // ---- maintenance and locks ----

    @GetMapping("/control")
    Control control() {
        Map<Domain, String> locks = gate.locks();
        List<Channel> channels = new ArrayList<>();
        for (Domain d : Domain.values())
            if (d.locks != null) channels.add(new Channel(d.name(), d.label, d.locks, locks.containsKey(d), locks.get(d)));
        return new Control(gate.maintenance(), gate.inMaintenance(), channels);
    }

    @PutMapping("/control/maintenance")
    Control maintenance(@Valid @RequestBody MaintenanceBody body) {
        if (body.enabled() && body.endsAt() != null) {
            Instant start = body.startsAt() == null ? clock.now() : body.startsAt();
            if (!body.endsAt().isAfter(start) || !body.endsAt().isAfter(clock.now()))
                throw new ApiException(HttpStatus.BAD_REQUEST, "MAINTENANCE_TIME", "점검 종료 시각은 시작과 지금보다 뒤여야 합니다.");
        }
        Gate.Maintenance next = new Gate.Maintenance(body.enabled(), body.startsAt(), body.endsAt(), body.message(), body.allowUserIds());
        tx.executeWithoutResult(s -> {
            gate.save(Gate.MAINTENANCE, next, admin.id());
            audit.write(admin.id(), body.enabled() ? "MAINTENANCE_ON" : "MAINTENANCE_OFF", "control", "maintenance",
                    body.enabled() ? "점검 설정: " + next.message() : "점검 해제",
                    Map.of("startsAt", String.valueOf(next.startsAt()), "endsAt", String.valueOf(next.endsAt()),
                            "allowUserIds", next.allowUserIds()));
        });
        return changed();
    }

    @PutMapping("/control/channels/{id}")
    Control lock(@PathVariable String id, @Valid @RequestBody LockBody body) {
        Domain domain = java.util.Arrays.stream(Domain.values()).filter(d -> d.name().equals(id) && d.locks != null).findFirst()
                .orElseThrow(() -> new ApiException(HttpStatus.NOT_FOUND, "CHANNEL_NOT_FOUND", "잠글 수 없는 기능입니다."));
        gate.refresh(); // start from what is stored now, not from a few seconds ago
        tx.executeWithoutResult(s -> {
            List<Gate.Lock> locks = new ArrayList<>();
            gate.locks().forEach((d, message) -> {
                if (d != domain) locks.add(new Gate.Lock(d, message));
            });
            String message = body.message() == null ? "" : body.message().strip();
            if (body.locked()) locks.add(new Gate.Lock(domain, message));
            gate.save(Gate.LOCKS, new Gate.Locks(locks), admin.id());
            audit.write(admin.id(), body.locked() ? "CHANNEL_LOCK" : "CHANNEL_UNLOCK", "control", domain.name(),
                    domain.label + (body.locked() ? " 잠금" : " 잠금 해제") + " (" + domain.locks + ")", Map.of("message", message));
        });
        return changed();
    }

    private Control changed() {
        gate.refresh();
        Control control = control();
        live.broadcast("control", control);
        return control;
    }

    // ---- balance ----

    @GetMapping("/balance")
    List<BalanceCatalog.Value> balance() {
        return catalog.values();
    }

    @GetMapping("/patches")
    List<BalancePatches.Patch> patches() {
        return patches.list();
    }

    @GetMapping("/patches/{id}")
    BalancePatches.Patch patch(@PathVariable long id) {
        return patches.find(id);
    }

    @PostMapping("/patches")
    BalancePatches.Patch create(@Valid @RequestBody PatchBody body) {
        return patches.create(admin.id(), body.draft());
    }

    @PutMapping("/patches/{id}")
    BalancePatches.Patch edit(@PathVariable long id, @Valid @RequestBody PatchBody body) {
        return patches.edit(admin.id(), id, body.draft());
    }

    @PostMapping("/patches/{id}/submit")
    BalancePatches.Patch submit(@PathVariable long id, @Valid @RequestBody SubmitBody body) {
        return patches.submit(admin.id(), id, body.forecast());
    }

    @PostMapping("/patches/{id}/approve")
    BalancePatches.Patch approve(@PathVariable long id, @Valid @RequestBody ApproveBody body) {
        return patches.approve(admin.id(), admin.isAdmin(), id, body.note(), body.applyAt());
    }

    @PostMapping("/patches/{id}/reject")
    BalancePatches.Patch reject(@PathVariable long id, @Valid @RequestBody ReasonBody body) {
        return patches.reject(admin.id(), id, body.reason());
    }

    @PostMapping("/patches/{id}/cancel")
    BalancePatches.Patch cancel(@PathVariable long id) {
        return patches.cancel(admin.id(), id);
    }

    @PostMapping("/patches/{id}/rollback")
    BalancePatches.Patch rollback(@PathVariable long id, @Valid @RequestBody ReasonBody body) {
        return patches.rollback(admin.id(), id, body.reason());
    }

    @GetMapping("/patches/{id}/impact")
    BalancePatches.Impact impact(@PathVariable long id, @RequestParam(defaultValue = "24") int hours) {
        return patches.impact(id, hours);
    }

    // ---- campaigns ----

    @GetMapping("/campaigns")
    List<Campaigns.Campaign> campaigns() {
        return campaigns.list();
    }

    @PostMapping("/campaigns/preview")
    Campaigns.Preview preview(@RequestBody PreviewBody body) {
        return campaigns.preview(body.segment(), body.currencyAmount());
    }

    @PostMapping("/campaigns")
    Campaigns.Campaign send(@Valid @RequestBody CampaignBody b) {
        return campaigns.create(admin.id(), new Campaigns.Request(b.kind(), b.title(), b.body(), b.currencyAmount(), b.itemId(),
                b.itemQty(), b.segment(), b.reason(), b.sendAt()));
    }

    @PostMapping("/campaigns/{id}/cancel")
    Campaigns.Campaign cancelCampaign(@PathVariable long id) {
        return campaigns.cancel(admin.id(), id);
    }
}
