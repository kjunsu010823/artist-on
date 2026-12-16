package com.musictycoon.admin;

import java.util.List;
import java.util.Map;

import com.musictycoon.common.ItemNames;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.ops.OpsAudit;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotBlank;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.CacheControl;
import org.springframework.http.HttpStatus;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

/**
 * Item definitions (D-44). This scope has no in-game use for items yet; operators define them here to grant and
 * revoke. When time-skip tickets are added they apply to production, training and gigs alike (12/13 decision).
 * GET needs VIEWER, POST needs OPERATOR (SecurityConfig).
 */
@RestController
@RequestMapping("/admin/api/items")
class AdminItemController {
    record Item(long id, String code, String name, String type) {
        Item {
            name = ItemNames.display(code, name);
        }
    }

    record Create(@NotBlank @Pattern(regexp = "[A-Z0-9_]{2,64}") String code, @NotBlank @Size(max = 100) String name,
                  @Size(max = 40) String type) {}

    private final JdbcClient jdbc;
    private final CurrentAdmin current;
    private final OpsAudit audit;

    AdminItemController(JdbcClient jdbc, CurrentAdmin current, OpsAudit audit) {
        this.jdbc = jdbc;
        this.current = current;
        this.audit = audit;
    }

    @GetMapping
    ResponseEntity<List<Item>> list() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(
                jdbc.sql("SELECT id, code, name, type FROM item ORDER BY id")
                        .query((rs, n) -> new Item(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getString(4)))
                        .list());
    }

    @PostMapping
    @Transactional
    public ResponseEntity<Item> create(@Valid @RequestBody Create body) {
        try {
            jdbc.sql("INSERT INTO item (code, name, type) VALUES (?, ?, ?)")
                    .params(body.code(), body.name().strip(),
                            body.type() == null || body.type().isBlank() ? null : body.type().strip())
                    .update();
        } catch (DuplicateKeyException e) {
            throw new ApiException(HttpStatus.CONFLICT, "ITEM_CODE_TAKEN", "이미 있는 아이템 코드입니다.");
        }
        Item item = jdbc.sql("SELECT id, code, name, type FROM item WHERE code = ?").param(body.code())
                        .query((rs, n) -> new Item(rs.getLong(1), rs.getString(2), rs.getString(3), rs.getString(4)))
                .single();
        audit.write(current.id(), "ITEM_CREATE", "item", item.id(), "아이템 추가 " + item.name(), Map.of("code", item.code()));
        return ResponseEntity.status(HttpStatus.CREATED).body(item);
    }
}
