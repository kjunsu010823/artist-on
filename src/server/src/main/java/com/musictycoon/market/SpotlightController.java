package com.musictycoon.market;

import java.time.Instant;
import java.time.LocalDate;
import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.CacheControl;
import org.springframework.http.ResponseEntity;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/market/spotlight")
class SpotlightController {
    record Pick(long genreId,String genreName,long trackId,String title) {}
    record Week(LocalDate weekStart,Instant expiresAt,Pick pick,List<WeeklySpotlight.Weight> weights) {}

    private final CurrentAgency agency;
    private final GameClock clock;
    private final WeeklySpotlight spotlight;
    private final VinylWallet vinyl;
    private final JdbcClient jdbc;

    SpotlightController(CurrentAgency agency,GameClock clock,WeeklySpotlight spotlight,JdbcClient jdbc,VinylWallet vinyl) {
        this.vinyl=vinyl;
        this.agency=agency;
        this.clock=clock;
        this.spotlight=spotlight;
        this.jdbc=jdbc;
    }

    record Wallet(int vinylBalance) {}

    @GetMapping("/wallet")
    ResponseEntity<Wallet> wallet() {
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Wallet(vinyl.balance(agency.id())));
    }

    @GetMapping
    @Transactional(readOnly=true)
    ResponseEntity<Week> current() {
        agency.id();
        var week=spotlight.current();
        var pick=jdbc.sql("""
                SELECT g.id,g.name,t.id,t.title FROM weekly_spotlight w
                JOIN genre g ON g.id=w.genre_id JOIN spotlight_track t ON t.id=w.track_id
                WHERE w.week_start=?
                """).param(week).query((rs,n)->new Pick(rs.getLong(1),rs.getString(2),rs.getLong(3),rs.getString(4)))
                .optional().orElse(null);
        var weights=jdbc.sql("""
                SELECT genre_id,share_bps,weight_bps FROM spotlight_weight WHERE week_start=? ORDER BY genre_id
                """).param(week).query((rs,n)->new WeeklySpotlight.Weight(rs.getLong(1),rs.getInt(2),rs.getInt(3))).list();
        var end=week.plusWeeks(1).atStartOfDay(clock.zone()).toInstant();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore()).body(new Week(week,end,pick,weights));
    }
}
