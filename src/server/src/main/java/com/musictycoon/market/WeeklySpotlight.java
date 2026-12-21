package com.musictycoon.market;

import java.sql.Timestamp;
import java.time.DayOfWeek;
import java.time.LocalDate;
import java.util.ArrayList;
import java.util.List;
import java.util.Random;

import com.musictycoon.common.time.GameClock;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.stereotype.Service;
import org.springframework.transaction.annotation.Transactional;

@Service
class WeeklySpotlight {
    record Candidate(long genre, long track, double share) {}
    record Weight(long genre, int shareBps, int weightBps) {}

    private final JdbcClient jdbc;
    private final GameClock clock;

    WeeklySpotlight(JdbcClient jdbc, GameClock clock) {
        this.jdbc = jdbc;
        this.clock = clock;
    }

    LocalDate current() {
        return clock.today().with(DayOfWeek.MONDAY);
    }

    boolean ready(LocalDate week) {
        return jdbc.sql("SELECT 1 FROM weekly_spotlight WHERE week_start=?").param(week)
                .query(Integer.class).optional().isPresent();
    }

    boolean hasCatalog() {
        return jdbc.sql("""
                SELECT 1 FROM spotlight_track t JOIN genre g ON g.id=t.genre_id
                WHERE t.active AND g.released LIMIT 1
                """).query(Integer.class).optional().isPresent();
    }

    private Timestamp start(LocalDate day) {
        return Timestamp.from(day.atStartOfDay(clock.zone()).toInstant());
    }

    @Transactional
    public void publish(LocalDate week) {
        if (week.getDayOfWeek()!=DayOfWeek.MONDAY || week.isAfter(current()))
            throw new IllegalArgumentException("Invalid spotlight week");
        if (ready(week)) return;
        // Divide each activity by that agency's total for that activity, then normalize
        // the available signals to one vote per agency. No activity means no vote.
        var from=start(week.minusWeeks(1));
        var until=start(week);
        var pool = jdbc.sql("""
                WITH activity AS (
                    SELECT agency_id,genre_id,30 AS weight,COUNT(*) AS units FROM (
                        SELECT r.agency_id,r.genre_id
                        FROM `release` r JOIN production p ON p.id=r.production_id
                        WHERE r.released_at>=? AND r.released_at<? AND p.cost>0 AND p.status='RELEASED'
                        UNION ALL
                        SELECT agency_id,genre_id FROM studio_release WHERE released_at>=? AND released_at<?
                    ) paid_releases GROUP BY agency_id,genre_id
                    UNION ALL
                    SELECT agency_id,genre_id,20,COUNT(*) FROM (
                        SELECT e.agency_id,r.genre_id FROM encore_ticket e
                        JOIN `release` r ON r.id=e.release_id AND r.agency_id=e.agency_id
                        WHERE e.completed_at>=? AND e.completed_at<?
                        UNION ALL
                        SELECT agency_id,genre_id FROM studio_release WHERE performed_at>=? AND performed_at<?
                    ) shows GROUP BY agency_id,genre_id
                    UNION ALL
                    SELECT l.agency_id,g.id,50,IF(g.code='BALLAD',l.ballad,l.rnb)
                    FROM studio_listening l JOIN genre g ON g.code IN ('BALLAD','RNB')
                    WHERE l.week_start=? AND IF(g.code='BALLAD',l.ballad,l.rnb)>0
                ), signals AS (
                    SELECT agency_id,genre_id,
                           weight*CAST(units AS DECIMAL(24,12))/SUM(units) OVER (PARTITION BY agency_id,weight) AS points
                    FROM activity JOIN genre g ON g.id=genre_id AND g.released
                ), votes AS (
                    SELECT genre_id,points/SUM(points) OVER (PARTITION BY agency_id) AS vote FROM signals
                ), shares AS (
                    SELECT genre_id,SUM(vote)/SUM(SUM(vote)) OVER () AS share FROM votes GROUP BY genre_id
                ), rotation AS (
                    SELECT t.id,t.genre_id,ROW_NUMBER() OVER (
                        PARTITION BY t.genre_id ORDER BY MAX(w.week_start),t.id) AS pos
                    FROM spotlight_track t JOIN genre g ON g.id=t.genre_id AND g.released
                    LEFT JOIN weekly_spotlight w ON w.track_id=t.id AND w.week_start<?
                    WHERE t.active GROUP BY t.id,t.genre_id
                )
                SELECT r.genre_id,r.id,COALESCE(s.share,0) FROM rotation r
                LEFT JOIN shares s ON r.genre_id=s.genre_id WHERE r.pos=1 ORDER BY r.genre_id
                """).params(from,until,from,until,from,until,from,until,week.minusWeeks(1),week)
                .query((rs,n)->new Candidate(rs.getLong(1),rs.getLong(2),rs.getDouble(3))).list();
        if (pool.isEmpty()) throw new IllegalStateException("No active spotlight tracks");
        long last = previous(week.minusWeeks(1));
        long older = previous(week.minusWeeks(2));
        var weights = weights(pool,last,older);
        // Stable across retries. Persist both the draw and the underlying weights.
        int draw = new Random(week.toEpochDay() * 0x9E3779B97F4A7C15L).nextInt(10000);
        int sum = 0;
        for (int i=0;i<weights.size();i++) {
            sum += weights.get(i).weightBps();
            if (draw>=sum) continue;
            Candidate selected=pool.get(i);
            jdbc.sql("INSERT INTO weekly_spotlight(week_start,genre_id,track_id,draw_bps,created_at) VALUES(?,?,?,?,?)")
                    .params(week,selected.genre(),selected.track(),draw,Timestamp.from(clock.now())).update();
            for (Weight w : weights) {
                jdbc.sql("INSERT INTO spotlight_weight VALUES(?,?,?,?)")
                        .params(week,w.genre(),w.shareBps(),w.weightBps()).update();
            }
            return;
        }
        throw new IllegalStateException("Invalid spotlight weights");
    }

    private long previous(LocalDate week) {
        return jdbc.sql("SELECT genre_id FROM weekly_spotlight WHERE week_start=?").param(week)
                .query(Long.class).optional().orElse(0L);
    }

    static List<Weight> weights(List<Candidate> pool,long last,long older) {
        boolean rotate = last==older && pool.size()>1;
        double[] raw = pool.stream().mapToDouble(c -> c.genre()==last ?
                (rotate ? 0 : c.share()/2) : c.share()).toArray();
        double total = java.util.Arrays.stream(raw).sum();
        if (total==0) {
            for (int i=0;i<raw.length;i++) {
                raw[i] = pool.get(i).genre()==last ? (rotate ? 0 : .5) : 1;
                total+=raw[i];
            }
        }
        List<Weight> result=new ArrayList<>();
        double sum=0;
        int allocated=0;
        for (int i=0;i<raw.length;i++) {
            sum+=raw[i];
            int cumulative=(int)Math.round(sum*10000/total);
            var c=pool.get(i);
            result.add(new Weight(c.genre(),(int)Math.round(c.share()*10000),cumulative-allocated));
            allocated=cumulative;
        }
        return result;
    }
}
