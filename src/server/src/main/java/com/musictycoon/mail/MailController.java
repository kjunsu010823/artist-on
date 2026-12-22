package com.musictycoon.mail;

import com.musictycoon.common.auth.CurrentAgency;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/mail")
class MailController {
    private final CurrentAgency current;
    private final JdbcMailbox mailbox;
    private final MailClaims claims;

    MailController(CurrentAgency current, JdbcMailbox mailbox, MailClaims claims) {
        this.current = current;
        this.mailbox = mailbox;
        this.claims = claims;
    }

    @GetMapping
    ResponseEntity<JdbcMailbox.Board> inbox() {
        return view(current.id(), 0);
    }

    @PostMapping("/{mailId}/claim")
    ResponseEntity<JdbcMailbox.Board> claim(@PathVariable long mailId) {
        long agency = current.id();
        claims.claim(agency, mailId);
        return view(agency, 1);
    }

    @PostMapping("/claim-all")
    ResponseEntity<JdbcMailbox.Board> claimAll() {
        long agency = current.id();
        return view(agency, claims.claimAll(agency));
    }

    @PostMapping("/archive-claimed")
    ResponseEntity<JdbcMailbox.Board> archiveClaimed() {
        long agency = current.id();
        mailbox.archiveClaimed(agency);
        return view(agency, 0);
    }

    private ResponseEntity<JdbcMailbox.Board> view(long agency, int claimedCount) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(mailbox.board(agency, claimedCount));
    }
}
