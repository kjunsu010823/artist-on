package com.musictycoon.agency.hub;

import java.security.Principal;
import java.util.OptionalLong;

/** Adapter to the account service. Resolve only a principal verified by server-side authentication. */
@FunctionalInterface
public interface HubAccountIdentity {
    OptionalLong userId(Principal principal);
}
