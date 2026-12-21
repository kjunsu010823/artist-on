package com.musictycoon.mail;

import java.util.List;

public interface MailService {
    enum MailType { AUCTION_REFUND, ADMIN_GRANT, REWARD }

    /**
     * 재화가 첨부된 우편을 발행한다. 같은 원인(sourceType, sourceId)의 우편은 한 번만 생성한다.
     * 재화는 플레이어가 우편을 수령할 때 지급한다.
     */
    void send(long agencyId, MailType type, long amount, String sourceType, long sourceId);

    record ItemReward(long agencyId, long itemId, int quantity, String sourceType, long sourceId, String title) {}

    /** Item attachments, claimed through the same mailbox transaction as currency mail. */
    void sendItemRewards(List<ItemReward> rewards);
}
