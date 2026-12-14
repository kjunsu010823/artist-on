package com.musictycoon.admin;

import org.springframework.security.core.Authentication;
import org.springframework.security.core.context.SecurityContextHolder;
import org.springframework.stereotype.Component;

/** The operator behind the current /admin/api request (admin_user.id). Security already checked the role. */
@Component
class CurrentAdmin {
    long id() {
        Authentication authentication = SecurityContextHolder.getContext().getAuthentication();
        return Long.parseLong(authentication.getName());
    }
}
