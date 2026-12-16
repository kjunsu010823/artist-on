package com.musictycoon.ops;

import java.util.List;

import com.musictycoon.admin.CurrentAdmin;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Size;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** Understanding: game analytics, players, risk cases and the audit chain. */
@RestController
@RequestMapping("/admin/api/ops")
class OpsGameController {
    record CloseBody(boolean sanctioned, @NotBlank @Size(max = 500) String note) {}

    private final Analytics analytics;
    private final PlayerDossier players;
    private final RiskDetector risks;
    private final OpsAudit audit;
    private final CurrentAdmin admin;

    OpsGameController(Analytics analytics, PlayerDossier players, RiskDetector risks, OpsAudit audit, CurrentAdmin admin) {
        this.analytics = analytics;
        this.players = players;
        this.risks = risks;
        this.audit = audit;
        this.admin = admin;
    }

    @GetMapping("/economy")
    Analytics.Economy economy(@RequestParam(defaultValue = "14") int days) {
        return analytics.economy(Math.clamp(days, 1, 90));
    }

    @GetMapping("/activity")
    List<Analytics.Minute> activity(@RequestParam(defaultValue = "60") int minutes) {
        return analytics.activity(Math.clamp(minutes, 10, 180));
    }

    @GetMapping("/players")
    Analytics.Players players(@RequestParam(defaultValue = "14") int days) {
        return analytics.players(Math.clamp(days, 1, 90));
    }

    @GetMapping("/auctions")
    Analytics.Auctions auctions(@RequestParam(defaultValue = "14") int days) {
        return analytics.auctions(Math.clamp(days, 1, 90));
    }

    @GetMapping("/auctions/{roundId}/prices")
    List<Analytics.PriceStep> prices(@PathVariable long roundId) {
        return analytics.priceSteps(roundId);
    }

    @GetMapping("/content")
    Analytics.Content content(@RequestParam(defaultValue = "14") int days) {
        return analytics.content(Math.clamp(days, 1, 90));
    }

    @GetMapping("/search")
    PlayerDossier.Page search(@RequestParam(defaultValue = "") String query, @RequestParam(required = false) String status,
                              @RequestParam(required = false) String provider, @RequestParam(defaultValue = "recent") String sort,
                              @RequestParam(defaultValue = "0") int page) {
        return players.search(query, status, provider, sort, page);
    }

    @GetMapping("/players/{userId}")
    PlayerDossier.Dossier dossier(@PathVariable long userId) {
        return players.dossier(userId);
    }

    @GetMapping("/risks")
    List<RiskDetector.Case> risks(@RequestParam(defaultValue = "OPEN") String status) {
        return risks.cases(status, null, 200);
    }

    @PostMapping("/risks/{id}/close")
    void close(@PathVariable long id, @Valid @RequestBody CloseBody body) {
        risks.close(admin.id(), id, body.sanctioned(), body.note());
    }

    @GetMapping("/audit")
    List<OpsAudit.Entry> audit(@RequestParam(required = false) Long beforeId, @RequestParam(required = false) Long adminId,
                               @RequestParam(required = false) String action, @RequestParam(required = false) String query,
                               @RequestParam(defaultValue = "100") int limit) {
        return audit.list(beforeId, adminId, action, query, limit);
    }

    @GetMapping("/audit/activity")
    List<OpsAudit.DayCount> auditActivity(@RequestParam(defaultValue = "30") int days) {
        return audit.activity(Math.clamp(days, 1, 90));
    }

    @GetMapping("/audit/verify")
    OpsAudit.Verification verify() {
        return audit.verify();
    }
}
