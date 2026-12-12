package com.musictycoon.artist;

public interface ArtistGrowth {
    /** 담당 세션의 현재 랭크를 입문(0)부터 전문(3)까지의 값으로 반환한다. */
    int rankOf(long artistId, long sessionId);

    /** 해당 세션의 비공개 한계 랭크 안에서 경험치를 더한다. */
    void addExp(long artistId, long sessionId, int exp);
}
