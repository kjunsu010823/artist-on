package com.musictycoon.notification;

import java.time.Instant;

public interface NotificationQuery {
    /** 지정 시각 이후에 생성된 복귀 요약용 알림 수. 지난 경매 개장 예고와 개장은 제외한다. */
    long countSince(long agencyId, Instant time);
}
