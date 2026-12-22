package com.musictycoon.auction;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.wallet.WalletService;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.http.HttpStatus;

@Service
class AuctionBudget {
    record Entry(long roundId, long initialAmount, long availableAmount, long returnedAmount, String studioOwner, boolean closed) {}
    private final JdbcClient jdbc;
    private final WalletService wallet;
    private final com.musictycoon.common.time.GameClock clock;
    private final com.musictycoon.common.config.GameConfig config;

    AuctionBudget(JdbcClient jdbc, WalletService wallet, com.musictycoon.common.time.GameClock clock,com.musictycoon.common.config.GameConfig config) {
        this.jdbc = jdbc;
        this.wallet = wallet;
        this.clock=clock;
        this.config=config;
    }

    Entry find(long round, long agency) {
        return jdbc.sql("""
                SELECT round_id,initial_amount,available_amount,returned_amount,studio_owner
                FROM auction_budget WHERE round_id=? AND agency_id=?
                """).params(round, agency).query((r,n)->new Entry(r.getLong(1),r.getLong(2),r.getLong(3),
                r.getLong(4),r.getString(5),r.getObject(4,Long.class)!=null)).optional().orElse(null);
    }

    boolean required(long round) {
        return round != 0 && jdbc.sql("SELECT budget_required FROM auction_round WHERE id=?")
                .param(round).query(Boolean.class).single();
    }

    void join(long round, long agency, long amount, String studioOwner, Long studioBalance) {
        record Round(String status,java.time.Instant close,java.time.Instant opens,boolean rolling) {}
        var state=jdbc.sql("SELECT status,closes_at,opens_at,rolling_mode FROM auction_round WHERE id=? FOR UPDATE")
                .param(round).query((r,n)->new Round(r.getString(1),r.getTimestamp(2).toInstant(),r.getTimestamp(3).toInstant(),r.getBoolean(4))).optional().orElse(null);
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(agency).query(Long.class).single();
        Entry existing=find(round,agency);
        if(existing!=null) {
            if(existing.initialAmount()!=amount || !java.util.Objects.equals(existing.studioOwner(),studioOwner))
                throw conflict("BUDGET_LOCKED","이미 이번 경매 예산을 확정했어요.");
            return;
        }
        var now=clock.now();
        boolean upcoming=state!=null && state.rolling() && state.status().equals("SCHEDULED") &&
                now.isBefore(state.opens()) && !now.isBefore(state.opens().minusSeconds(config.getInt("auction.notice.seconds")));
        boolean open=state!=null && state.status().equals("OPEN") && now.isBefore(state.close());
        if((!open && !upcoming) || !required(round))throw conflict("AUCTION_CLOSED","경매가 종료됐어요.");
        if(studioBalance!=null) {
            long current=wallet.balance(agency);
            if(studioBalance>current)wallet.earn(agency,studioBalance-current,"STUDIO_QA_SYNC",new WalletService.Ref("auction_round",round));
            else if(studioBalance<current)wallet.spend(agency,current-studioBalance,"STUDIO_QA_SYNC",new WalletService.Ref("auction_round",round));
        }
        wallet.spend(agency,amount,"AUCTION_BUDGET_HOLD",new WalletService.Ref("auction_round",round));
        jdbc.sql("""
            INSERT INTO auction_budget(round_id,agency_id,initial_amount,available_amount,studio_owner)
            VALUES (?,?,?,?,?)
            """).params(round,agency,amount,amount,studioOwner).update();
    }

    void debit(long round,long agency,long amount) {
        if(jdbc.sql("""
            UPDATE auction_budget SET available_amount=available_amount-?
            WHERE round_id=? AND agency_id=? AND returned_amount IS NULL AND available_amount>=?
            """).params(amount,round,agency,amount).update()!=1)
            throw conflict("BUDGET_INSUFFICIENT","경매 가능 금액이 부족해요.");
    }

    void refund(long round,long agency,long amount) {
        if(jdbc.sql("""
            UPDATE auction_budget SET available_amount=available_amount+?
            WHERE round_id=? AND agency_id=? AND returned_amount IS NULL
            """).params(amount,round,agency).update()!=1)
            throw new IllegalStateException("Missing auction budget");
    }

    void close(long round) {
        record Refund(long agency,long amount) {}
        var entries=jdbc.sql("""
            SELECT agency_id,available_amount FROM auction_budget
            WHERE round_id=? AND returned_amount IS NULL ORDER BY agency_id
            """).param(round).query((r,n)->new Refund(r.getLong(1),r.getLong(2))).list();
        for(var entry:entries) {
            if(entry.amount()>0)wallet.earn(entry.agency(),entry.amount(),"AUCTION_BUDGET_RETURN",new WalletService.Ref("auction_round",round));
            jdbc.sql("""
                UPDATE auction_budget SET returned_amount=available_amount,available_amount=0
                WHERE round_id=? AND agency_id=? AND returned_amount IS NULL
                """).params(round,entry.agency()).update();
        }
    }

    private static ApiException conflict(String code,String message) {
        return new ApiException(HttpStatus.CONFLICT,code,message);
    }
}
