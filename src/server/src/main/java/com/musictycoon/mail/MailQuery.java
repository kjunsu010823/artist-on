package com.musictycoon.mail;

public interface MailQuery {
    /** Shared by the standalone count and the HUD subquery. Bind the cutoff time using the game clock. */
    String UNCLAIMED = "m.claimed_at IS NULL AND " + JdbcMailbox.VISIBLE;

    /** 아직 수령하지 않았고 만료 시각이 지나지 않은 우편 수. 기한 없는 경매 반환금도 포함한다. */
    long countUnclaimed(long agencyId);
}
