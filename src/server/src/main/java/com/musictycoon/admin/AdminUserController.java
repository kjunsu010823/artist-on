package com.musictycoon.admin;

import java.util.List;

import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

/** GET needs VIEWER; POST needs OPERATOR (SecurityConfig). */
@RestController
@RequestMapping("/admin/api/users")
class AdminUserController {
    record Money(@Min(1) @Max(1_000_000) long amount, @NotBlank @Size(max = 500) String reason) {}

    record ItemMoney(@jakarta.validation.constraints.NotNull Long itemId, @Min(1) @Max(10_000) int quantity,
                     @NotBlank @Size(max = 500) String reason) {}

    record SanctionRequest(@Pattern(regexp = "WARNING|SUSPEND|BAN|LIFT") String kind,
                           @NotBlank @Size(max = 500) String reason, Integer days) {}

    private final AdminUserService users;
    private final CurrentAdmin admin;

    AdminUserController(AdminUserService users, CurrentAdmin admin) {
        this.users = users;
        this.admin = admin;
    }

    @GetMapping
    ResponseEntity<List<AdminUserService.UserRow>> search(@RequestParam(defaultValue = "") String query) {
        return noStore(users.search(query));
    }

    @GetMapping("/{userId}")
    ResponseEntity<AdminUserService.Detail> detail(@PathVariable long userId) {
        return noStore(users.detail(userId));
    }

    @PostMapping("/{userId}/grant")
    ResponseEntity<AdminUserService.Audit> grant(@PathVariable long userId, @Valid @RequestBody Money body) {
        return noStore(users.grant(admin.id(), userId, body.amount(), body.reason()));
    }

    @PostMapping("/{userId}/revoke")
    ResponseEntity<AdminUserService.Audit> revoke(@PathVariable long userId, @Valid @RequestBody Money body) {
        return noStore(users.revoke(admin.id(), userId, body.amount(), body.reason()));
    }

    @PostMapping("/{userId}/grant-item")
    ResponseEntity<AdminUserService.Audit> grantItem(@PathVariable long userId, @Valid @RequestBody ItemMoney body) {
        return noStore(users.grantItem(admin.id(), userId, body.itemId(), body.quantity(), body.reason()));
    }

    @PostMapping("/{userId}/revoke-item")
    ResponseEntity<AdminUserService.Audit> revokeItem(@PathVariable long userId, @Valid @RequestBody ItemMoney body) {
        return noStore(users.revokeItem(admin.id(), userId, body.itemId(), body.quantity(), body.reason()));
    }

    @PostMapping("/{userId}/sanctions")
    ResponseEntity<AdminUserService.Sanction> sanction(@PathVariable long userId,
                                                       @Valid @RequestBody SanctionRequest body) {
        return noStore(users.sanction(admin.id(), userId, body.kind(), body.reason(), body.days()));
    }

    private static <T> ResponseEntity<T> noStore(T body) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(body);
    }
}
