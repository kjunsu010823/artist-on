package com.musictycoon.notification;

public interface NotificationService {
    /** 해당 기획사의 알림함에 사건 유형과 관련 화면의 이동 경로를 기록한다. */
    void push(long agencyId, String type, String linkTarget);
}
