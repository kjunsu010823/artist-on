package com.musictycoon.artist;

public interface ArtistLock {
    enum WorkStatus { TRAINING, PRODUCING, ON_GIG }

    /**
     * 대기 중인 아티스트를 작업에 배정한다.
     * 같은 아티스트에게 동시에 배정하면 상태를 먼저 바꾼 호출만 true를 받는다.
     */
    boolean occupy(long artistId, WorkStatus status);

    /** 작업의 완료를 처음 반영하는 트랜잭션에서 호출해 아티스트를 대기로 돌린다. */
    void free(long artistId);
}
