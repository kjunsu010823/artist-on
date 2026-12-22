package com.musictycoon.auction;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.mail.MailClaims;
import jakarta.validation.Valid;
import jakarta.validation.constraints.NotNull;
import jakarta.validation.constraints.Positive;
import jakarta.validation.constraints.PositiveOrZero;
import org.springframework.http.CacheControl;
import org.springframework.beans.factory.annotation.Value;
import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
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

    record Join(@NotNull @Positive Long roundId,@NotNull @Positive Long amount,String studioOwner,Long studioBalance) {}
    private final CurrentAgency current;
    private final JdbcClient jdbc;
    @Value("${musictycoon.dev.fixtures:false}") private boolean devFixtures;
    private final AuctionRounds rounds;
    private final AuctionService auctions;
    private final MailClaims claims;

    AuctionController(CurrentAgency current, AuctionRounds rounds, AuctionService auctions, MailClaims claims,JdbcClient jdbc) {
        this.current = current;
        this.rounds = rounds;
        this.auctions = auctions;
        this.claims = claims;
        this.jdbc=jdbc;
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

    @PostMapping("/budget")
    ResponseEntity<AuctionService.Board> join(@Valid @RequestBody Join request) {
        long agency=sync();
        if(request.studioBalance()!=null) {
            boolean guest=jdbc.sql("SELECT u.provider='GUEST' FROM agency a JOIN user_account u ON u.id=a.user_id WHERE a.id=?")
                .param(agency).query(Boolean.class).single();
            if(!devFixtures || !guest || request.studioOwner()==null || !request.studioOwner().matches("[a-f0-9]{32}") ||
               request.studioBalance()<request.amount())
                throw new ApiException(HttpStatus.FORBIDDEN,"STUDIO_BUDGET_DISABLED","테스트 골드 연결을 사용할 수 없어요.");
        } else if(request.studioOwner()!=null)throw new ApiException(HttpStatus.BAD_REQUEST,"INVALID_BUDGET","경매 예산을 확인해 주세요.");
        auctions.join(request.roundId(),agency,request.amount(),request.studioOwner(),request.studioBalance());
        return view(agency);
    }

    @GetMapping("/budget/{roundId}")
    ResponseEntity<AuctionBudget.Entry> budget(@PathVariable long roundId) {
        long agency=sync();
        var entry=auctions.budget(roundId,agency);
        return entry==null?ResponseEntity.notFound().build():ResponseEntity.ok(entry);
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
