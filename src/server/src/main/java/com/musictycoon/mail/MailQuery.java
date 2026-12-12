package com.musictycoon.mail;

public interface MailQuery {
    /** 해당 기획사의 우편함에서 claimed_at이 비어 있는 우편 수를 반환한다. */
    long countUnclaimed(long agencyId);
}
