package com.musictycoon.notification;

public interface NotificationService {
    /** 해당 기획사의 알림함에 사건 유형과 관련 화면의 이동 경로를 기록한다. */
    void push(long agencyId, String type, String linkTarget);

    /** 복귀 요약에서 여러 일감이 한꺼번에 끝났을 때도 보상을 구분한다. */
    default void pushGigDone(long agencyId, String artist, String gig, long pay) {
        push(agencyId, "GIG_DONE", "Gig");
    }

    /** 승급 시에만 다음 랭크 가능 여부를 전달한다. 비공개 한계 수치는 기록하지 않는다. */
    default void pushRankUp(long agencyId, String artist, String session, boolean nextRankPossible, String linkTarget) {
        push(agencyId, "RANK_UP", linkTarget);
    }
}
