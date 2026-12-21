package com.musictycoon.market;

import java.time.DayOfWeek;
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
@RequestMapping("/api/v1/market/fans/rewards")
@org.springframework.boot.autoconfigure.condition.ConditionalOnProperty(name="musictycoon.weekly-competition",havingValue="true")
class FanRewardsController {
    record Title(String code, String name, LocalDate rankingWeek, int rank,
                 Instant startsAt, Instant expiresAt) {}
    record Progress(int weeks, int wins, int top10, Integer bestRank) {}
    record Achievement(String code, LocalDate achievedWeek) {}
    record Rewards(Title activeTitle, int vinylBalance, Progress progress, List<Achievement> achievements) {}

    private final JdbcClient jdbc;
    private final CurrentAgency current;
    private final GameClock clock;
    private final VinylWallet vinyl;

    FanRewardsController(JdbcClient jdbc, CurrentAgency current, GameClock clock, VinylWallet vinyl) {
        this.jdbc = jdbc;
        this.current = current;
        this.clock = clock;
        this.vinyl = vinyl;
    }

    @GetMapping
    @Transactional(readOnly = true)
    ResponseEntity<Rewards> rewards() {
        long agency = current.id();
        LocalDate monday = clock.today().with(DayOfWeek.MONDAY);
        Title title = jdbc.sql("""
                SELECT title_code,title_name,week_start,chart_rank FROM weekly_chart_reward
                WHERE week_start=? AND agency_id=? AND sent_at IS NOT NULL AND title_code IS NOT NULL
                """).params(monday.minusWeeks(1),agency).query((rs,n)->new Title(
                        rs.getString(1),rs.getString(2),rs.getObject(3,LocalDate.class),rs.getInt(4),
                        monday.atStartOfDay(clock.zone()).toInstant(),
                        monday.plusWeeks(1).atStartOfDay(clock.zone()).toInstant())).optional().orElse(null);
        Progress progress = jdbc.sql("""
                SELECT COUNT(*),COALESCE(SUM(position_no=1),0),COALESCE(SUM(position_no<=10),0),MIN(position_no)
                FROM fan_ranking WHERE agency_id=?
                """).param(agency).query((rs,n)->new Progress(rs.getInt(1),rs.getInt(2),rs.getInt(3),
                        rs.getObject(4,Integer.class))).single();
        var achievements = jdbc.sql("""
                SELECT code,achieved_week FROM fan_achievement WHERE agency_id=? ORDER BY achieved_week,code
                """).param(agency).query((rs,n)->new Achievement(rs.getString(1),rs.getObject(2,LocalDate.class))).list();
        return ResponseEntity.ok().cacheControl(CacheControl.noStore())
                .body(new Rewards(title, vinyl.balance(agency), progress, achievements));
    }
}
