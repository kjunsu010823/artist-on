package com.musictycoon.ops;

import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import jakarta.servlet.http.HttpServletRequest;
import jakarta.validation.Valid;
import jakarta.validation.constraints.Max;
import jakarta.validation.constraints.Min;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Pattern;
import jakarta.validation.constraints.Size;
import org.springframework.http.HttpStatus;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RestController;

/**
 * What the game reports about itself: the screen that is open and the events since the last report. The only player
 * endpoint of the console. It never fails the game: the client sends and forgets.
 */
@Tag(name = "telemetry", description = "앱 사용 기록")
@RestController
class PlayTelemetryController {
    static final String PATH = "/api/v1/telemetry";
    static final int MAX_EVENTS = 60;
    private static final int MAX_BYTES = 64 * 1024;

    /** @param ago milliseconds before this report was sent. The phone's own clock may be wrong, so it is never asked. */
    record Event(@Min(1) int seq, @Min(0) @Max(86_400_000) long ago,
                 @Pattern(regexp = "SCREEN|TAP|API_ERROR|EXCEPTION|PERF|NET|GUIDE|START|PAUSE|RESUME|END|CRASH") @NotNull String kind,
                 String name, String prev, int ms, double value, int extra, String detail) {}

    /** @param session 32 hex digits the app made for this stretch of play */
    record Report(@NotNull @Pattern(regexp = "[0-9a-f]{32}") String session, @Min(0) @Max(86_400_000) long playMs,
                  boolean foreground, String screen, String device, String os,
                  @NotNull @Size(max = MAX_EVENTS) List<@Valid Event> events) {}

    record Received(int stored) {}

    private final PlayTracking tracking;
    private final CurrentAgency current;

    PlayTelemetryController(PlayTracking tracking, CurrentAgency current) {
        this.tracking = tracking;
        this.current = current;
    }

    @Operation(summary = "앱 사용 기록 보내기", description = "한 번에 60건까지. 같은 묶음을 다시 보내도 한 번만 저장한다.")
    @PostMapping(PATH)
    Received report(@Valid @RequestBody Report report, HttpServletRequest request) {
        if (request.getContentLengthLong() > MAX_BYTES)
            throw new ApiException(HttpStatus.CONTENT_TOO_LARGE, "REPORT_TOO_LARGE", "기록이 너무 큽니다.");
        return new Received(tracking.store(current.userId(), TelemetryFilter.client(request.getHeader(TelemetryFilter.APP_HEADER)), report));
    }
}
