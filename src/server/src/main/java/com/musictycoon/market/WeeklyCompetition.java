package com.musictycoon.market;

import com.musictycoon.common.error.ApiException;
import org.springframework.beans.factory.annotation.Value;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Component;

/** One rollout switch for the legacy charts, ranking and weekly payouts. */
@Component
public record WeeklyCompetition(@Value("${musictycoon.weekly-competition:false}") boolean enabled) {
    void requireEnabled() {
        if (!enabled) throw new ApiException(HttpStatus.NOT_FOUND,"COMPETITION_DISABLED","주간 랭킹은 운영하지 않아요.");
    }
}
