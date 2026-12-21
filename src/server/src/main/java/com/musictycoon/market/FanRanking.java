package com.musictycoon.market;

import java.sql.Timestamp;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.time.Instant;

import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Propagation;
import org.springframework.transaction.annotation.Transactional;

@Service
class FanRanking {
    private final JdbcClient jdbc;
    private final GameClock clock;

    private final FanAchievements achievements;

    FanRanking(JdbcClient jdbc, GameClock clock, FanAchievements achievements) {
        this.achievements=achievements;
        this.jdbc=jdbc;
        this.clock=clock;
    }

    LocalDate firstWeek() {
        return jdbc.sql("SELECT first_week FROM fan_policy WHERE id=1").query(LocalDate.class).single();
    }

    Timestamp start(LocalDate week) {
        return Timestamp.from(week.atStartOfDay(clock.zone()).toInstant());
    }

    // The shared lock admits concurrent performances but prevents closing a week mid-commit.
    @Transactional(propagation=Propagation.MANDATORY)
    public void recordEncore(long agency,long release,int award,Instant now) {
        appendEvent(agency,"ENCORE",release,award,now);
    }

    @Transactional(propagation=Propagation.MANDATORY)
    public void recordStudio(long agency,long release,int award,Instant now) {
        appendEvent(agency,"STUDIO",release,award,now);
    }

    private void appendEvent(long agency,String source,long release,int award,Instant now) {
        LocalDate week=now.atZone(clock.zone()).toLocalDate().with(DayOfWeek.MONDAY);
        jdbc.sql("INSERT IGNORE INTO fan_week(week_start) VALUES(?)").param(week).update();
        boolean closed=jdbc.sql("SELECT closed FROM fan_week WHERE week_start=? FOR SHARE")
                .param(week).query(Boolean.class).single();
        if (closed) throw new ApiException(HttpStatus.CONFLICT,"FAN_WEEK_CLOSED","집계가 마감됐어요. 다시 시도해 주세요.");
        jdbc.sql("""
                INSERT INTO fan_event(agency_id,source_type,source_id,delta,occurred_at)
                VALUES(?,?,?,?,?)
                """).params(agency,source,release,award,Timestamp.from(now)).update();
    }

    @Transactional(propagation=Propagation.MANDATORY)
    public void close(LocalDate week) {
        if (week.isBefore(firstWeek())) return;
        jdbc.sql("INSERT IGNORE INTO fan_week(week_start) VALUES(?)").param(week).update();
        if (jdbc.sql("UPDATE fan_week SET closed=true WHERE week_start=? AND NOT closed").param(week).update()==0)
            return;
        jdbc.sql("""
                INSERT INTO fan_ranking(week_start,agency_id,net_fans,position_no)
                SELECT ?,agency_id,SUM(delta),RANK() OVER (ORDER BY SUM(delta) DESC)
                FROM fan_event WHERE occurred_at>=? AND occurred_at<?
                GROUP BY agency_id HAVING SUM(delta)>0
                """).params(week,start(week),start(week.plusWeeks(1))).update();
        jdbc.sql("""
                UPDATE fan_week SET participant_count=(SELECT COUNT(*) FROM fan_ranking WHERE week_start=?)
                WHERE week_start=?
                """).params(week,week).update();
        achievements.capture(week);
    }

    boolean finalized(LocalDate week) {
        return jdbc.sql("SELECT 1 FROM fan_week WHERE week_start=? AND closed")
                .param(week).query(Integer.class).optional().isPresent();
    }
}
