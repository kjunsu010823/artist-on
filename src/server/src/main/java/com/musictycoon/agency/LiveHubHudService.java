package com.musictycoon.agency;

import com.musictycoon.agency.hub.HubHudService;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.gig.GigCompletion;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.wallet.WalletService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Isolation;
import org.springframework.transaction.annotation.Transactional;

@Service
class LiveHubHudService implements HubHudService {
    private final CurrentAgency currentAgency;
    private final WalletService wallet;
    private final MailQuery mail;
    private final JdbcClient jdbc;
    private final GigCompletion gigs;

    LiveHubHudService(CurrentAgency currentAgency, WalletService wallet, MailQuery mail, JdbcClient jdbc, GigCompletion gigs) {
        this.currentAgency = currentAgency;
        this.wallet = wallet;
        this.mail = mail;
        this.jdbc = jdbc;
        this.gigs = gigs;
    }

    @Override
    // Resolve the player before taking the agency lock, then see a concurrent payout after waiting.
    @Transactional(isolation = Isolation.READ_COMMITTED)
    public Hud read() {
        long agencyId = currentAgency.id();
        gigs.completeDue(agencyId);
        // The HUD shows all unread events, including auction notices omitted from the away summary.
        long unread = jdbc.sql("SELECT COUNT(*) FROM notification WHERE agency_id = ? AND read_at IS NULL")
                .param(agencyId).query(Long.class).single();
        return new Hud(wallet.balance(agencyId), mail.countUnclaimed(agencyId), unread);
    }
}
