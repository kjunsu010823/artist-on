package com.musictycoon.auction;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.mail.MailClaims;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import jakarta.validation.constraints.PositiveOrZero;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/auctions")
class AuctionController {
    record Bid(@NotNull @Positive Long roundId, @NotNull @Positive Long lotId,
               @NotNull @PositiveOrZero Integer expectedVersion, @NotNull @Positive Long amount) {}

    private final CurrentAgency current;
    private final AuctionRounds rounds;
    private final AuctionService auctions;
    private final MailClaims claims;

    AuctionController(CurrentAgency current, AuctionRounds rounds, AuctionService auctions, MailClaims claims) {
        this.current = current;
        this.rounds = rounds;
        this.auctions = auctions;
        this.claims = claims;
    }

    // Commit due settlements separately. A late bid must not undo a just-finished round.
    private long sync() {
        long agency = current.id();
        rounds.sync();
        return agency;
    }

    @GetMapping
    ResponseEntity<AuctionService.Board> board() {
        return view(sync());
    }

    @PostMapping("/presence")
    ResponseEntity<AuctionService.Board> presence() {
        long agency = sync();
        auctions.heartbeat(agency);
        return view(agency);
    }

    @PostMapping("/bids")
    ResponseEntity<AuctionService.Board> bid(@Valid @RequestBody Bid request) {
        long agency = sync();
        auctions.bid(agency, request.roundId(), request.lotId(), request.expectedVersion(), request.amount());
        return view(agency);
    }

    @PostMapping("/refunds/{mailId}/claim")
    ResponseEntity<AuctionService.Board> claim(@PathVariable long mailId) {
        long agency = sync();
        claims.claimRefund(agency, mailId);
        return view(agency);
    }

    private ResponseEntity<AuctionService.Board> view(long agency) {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(auctions.board(agency));
    }
}
