package com.musictycoon.market;

import java.sql.Timestamp;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.util.List;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

@RestController
@RequestMapping("/api/v1/market/fans")
class FanController {
    record Ticket(long releaseId,int newFans) {}
    record Profile(long totalFans,long weekDelta,LocalDate weekStart,LocalDate firstRankedWeek,List<Ticket> pending) {}
    record Result(long releaseId,int newFans,boolean alreadyCompleted) {}
    record Standing(long agencyId,String agencyName,long netFans,int rank,String titleCode,String titleName) {}
    record Leaderboard(LocalDate weekStart,int participantCount,Standing mine,List<Standing> items) {}
    private final WeeklyCompetition competition;
    private final JdbcClient jdbc;
    private final CurrentAgency current;
    private final GameClock clock;
    private final FanRanking ranking;

    FanController(JdbcClient jdbc,CurrentAgency current,GameClock clock,FanRanking ranking, WeeklyCompetition competition) {
        this.competition=competition;
        this.jdbc=jdbc;
        this.current=current;
        this.clock=clock;
        this.ranking=ranking;
    }

    @GetMapping
    @Transactional(readOnly=true)
    Profile profile() {
        long agency=current.id();
        var week=clock.today().with(DayOfWeek.MONDAY);
        var tickets=jdbc.sql("""
                SELECT release_id,fan_award FROM encore_ticket WHERE agency_id=? AND completed_at IS NULL
                ORDER BY release_id LIMIT 50
                """).param(agency).query((rs,n)->new Ticket(rs.getLong(1),rs.getInt(2))).list();
        LocalDate first=ranking.firstWeek();
        return jdbc.sql("""
                SELECT COALESCE(SUM(delta),0),COALESCE(SUM(IF(occurred_at>=? AND occurred_at<?,delta,0)),0)
                FROM fan_event WHERE agency_id=?
                """).params(ranking.start(week),ranking.start(week.plusWeeks(1)),agency)
                .query((rs,n)->new Profile(rs.getLong(1),rs.getLong(2),week,first,tickets)).single();
    }

    @PostMapping("/encores/{releaseId}/complete")
    @Transactional
    Result complete(@PathVariable long releaseId) {
        long agency=current.id();
        var ticket=jdbc.sql("""
                SELECT fan_award,completed_at IS NOT NULL FROM encore_ticket
                WHERE release_id=? AND agency_id=? FOR UPDATE
                """).params(releaseId,agency).query((rs,n)->new Result(releaseId,rs.getInt(1),rs.getBoolean(2)))
                .optional().orElseThrow(()->new ApiException(HttpStatus.NOT_FOUND,"ENCORE_UNKNOWN","공연 초대권이 없습니다."));
        if (ticket.alreadyCompleted()) return new Result(releaseId,0,true);
        var now=clock.now().truncatedTo(java.time.temporal.ChronoUnit.SECONDS);
        ranking.recordEncore(agency,releaseId,ticket.newFans(),now);
        jdbc.sql("UPDATE encore_ticket SET completed_at=? WHERE release_id=?")
                .params(Timestamp.from(now),releaseId).update();
        return ticket;
    }

    @GetMapping("/weekly")
    @Transactional(readOnly=true)
    Leaderboard weekly(@RequestParam(required=false) LocalDate weekStart) {
        competition.requireEnabled();
        long agency=current.id();
        var monday=clock.today().with(DayOfWeek.MONDAY);
        var week=weekStart==null ? monday.minusWeeks(1) : weekStart;
        if (week.getDayOfWeek()!=DayOfWeek.MONDAY || !week.isBefore(monday))
            throw new ApiException(HttpStatus.BAD_REQUEST,"INVALID_FAN_WEEK","종료된 주의 월요일을 선택해 주세요.");
        if (!ranking.finalized(week))
            throw new ApiException(HttpStatus.NOT_FOUND,"FAN_RANK_NOT_READY","팬 순위 집계 전입니다.");
        var rows=jdbc.sql("""
                SELECT r.agency_id,a.name,r.net_fans,r.position_no,p.title_code,p.title_name
                FROM fan_ranking r JOIN agency a ON a.id=r.agency_id
                LEFT JOIN weekly_chart_reward p ON p.week_start=r.week_start AND p.agency_id=r.agency_id
                    AND p.sent_at IS NOT NULL
                WHERE r.week_start=? AND (r.position_no<=50 OR r.agency_id=?) ORDER BY r.position_no,r.agency_id
                """).params(week,agency)
                .query((rs,n)->new Standing(rs.getLong(1),rs.getString(2),rs.getLong(3),rs.getInt(4),rs.getString(5),rs.getString(6))).list();
        int participantCount=jdbc.sql("SELECT participant_count FROM fan_week WHERE week_start=?")
                .param(week).query(Integer.class).single();
        return new Leaderboard(week,participantCount,rows.stream().filter(s->s.agencyId()==agency).findFirst().orElse(null),
                rows.stream().filter(s->s.rank()<=50).toList());
    }
}
