package com.musictycoon.notification;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiExceptionHandler.ErrorBody;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.web.method.annotation.MethodArgumentTypeMismatchException;

@RestController
@RequestMapping("/api/v1/notifications")
class NotificationController {
    private final CurrentAgency current;
    private final NotificationInbox inbox;

    NotificationController(CurrentAgency current, NotificationInbox inbox) {
        this.current = current;
        this.inbox = inbox;
    }

    @GetMapping
    ResponseEntity<NotificationInbox.Page> list(@RequestParam(required = false) Long beforeId,
                                                 @RequestParam(defaultValue = "30") int limit) {
        return response(inbox.list(current.id(), beforeId, limit));
    }

    @PostMapping("/{notificationId}/read")
    ResponseEntity<NotificationInbox.ReadResult> read(@PathVariable long notificationId) {
        return response(inbox.read(current.id(), notificationId));
    }

    @PostMapping("/read-all")
    ResponseEntity<NotificationInbox.ReadResult> readAll() {
        return response(inbox.readAll(current.id()));
    }

    @ExceptionHandler(MethodArgumentTypeMismatchException.class)
    ResponseEntity<ErrorBody> invalidNumber() {
        return ResponseEntity.badRequest().body(new ErrorBody("INVALID_REQUEST", "알림 번호와 조회 건수는 정수로 입력해 주세요."));
    }

    private static <T> ResponseEntity<T> response(T body) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(body);
    }
}
