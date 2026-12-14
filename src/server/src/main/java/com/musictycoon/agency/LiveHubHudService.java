package com.musictycoon.agency;

import com.musictycoon.agency.hub.HubHudService;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.notification.NotificationInbox;
import com.musictycoon.wallet.WalletService;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;

@Service
class LiveHubHudService implements HubHudService {
    private final CurrentAgency currentAgency;
    private final WalletService wallet;
    private final MailQuery mail;
    private final NotificationInbox notifications;
    private final GigCompletion gigs;

    LiveHubHudService(CurrentAgency currentAgency, WalletService wallet, MailQuery mail,
                      NotificationInbox notifications, GigCompletion gigs) {
        this.currentAgency = currentAgency;
        this.wallet = wallet;
        this.mail = mail;
        this.notifications = notifications;
        this.gigs = gigs;
    }

    @Override
    // Resolve the player before taking the agency lock, then see a concurrent payout after waiting.
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Hud read() {
        long agencyId = currentAgency.id();
        gigs.completeDue(agencyId);
        return new Hud(wallet.balance(agencyId), mail.countUnclaimed(agencyId), notifications.unreadCount(agencyId));
    }
}
