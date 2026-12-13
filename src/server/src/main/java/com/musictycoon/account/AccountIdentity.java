package com.musictycoon.account;

import java.security.Principal;
import java.util.OptionalLong;

import com.musictycoon.agency.hub.HubAccountIdentity;
import com.musictycoon.common.auth.CurrentAgency;
import org.springframework.stereotype.Component;

/** Connects Seyoung's Hub read API to the real login: a verified player token's subject is user_account.id. */
@Component
class AccountIdentity implements HubAccountIdentity {
    @Override
    public OptionalLong userId(Principal principal) {
        return CurrentAgency.userIdOf(principal);
    }
}
