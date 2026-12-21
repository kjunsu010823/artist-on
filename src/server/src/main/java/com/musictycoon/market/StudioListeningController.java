package com.musictycoon.market;

import java.time.DayOfWeek;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RestController;

@RestController
class StudioListeningController {
    record Counters(String sourceKey,long ballad,long rnb) {}
    private final JdbcClient jdbc;
    private final CurrentAgency current;
    private final GameClock clock;

    StudioListeningController(JdbcClient jdbc,CurrentAgency current,GameClock clock) {
        this.jdbc=jdbc;
        this.current=current;
        this.clock=clock;
    }

    // Save-scoped high water marks survive lost responses, reordering and week boundaries.
    @PostMapping("/api/v1/market/studio/listening")
    @Transactional
    Counters recordListening(@RequestBody Counters request) {
        long agency=current.id();
        if (request.sourceKey()==null || !request.sourceKey().matches("[0-9a-f]{32}") ||
                request.ballad()<0 || request.rnb()<0 || request.ballad()>Integer.MAX_VALUE || request.rnb()>Integer.MAX_VALUE)
            throw new ApiException(HttpStatus.BAD_REQUEST,"INVALID_LISTENING","감상 시간을 확인해 주세요.");
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(agency).query(Long.class).single();
        var prior=jdbc.sql("""
                SELECT ballad,rnb FROM studio_listener WHERE agency_id=? AND source_key=? FOR UPDATE
                """).params(agency,request.sourceKey()).query((rs,n)->new Counters(request.sourceKey(),
                        rs.getLong(1),rs.getLong(2))).optional().orElse(new Counters(request.sourceKey(),0,0));
        long ballad=Math.max(0,request.ballad()-prior.ballad()), rnb=Math.max(0,request.rnb()-prior.rnb());
        if (ballad+rnb==0) return prior;
        var week=clock.today().with(DayOfWeek.MONDAY);
        long recorded=jdbc.sql("""
                SELECT ballad+rnb FROM studio_listening WHERE week_start=? AND agency_id=? FOR UPDATE
                """).params(week,agency).query(Long.class).optional().orElse(0L);
        // Cap all linked saves together. Advance the cursor even at the cap to avoid spilling into next week.
        long room=604800-recorded;
        if (ballad+rnb>room) {
            ballad=room*ballad/(ballad+rnb);
            rnb=room-ballad;
        }
        if (ballad+rnb>0) jdbc.sql("""
                INSERT INTO studio_listening(week_start,agency_id,ballad,rnb) VALUES(?,?,?,?)
                ON DUPLICATE KEY UPDATE ballad=ballad+?,rnb=rnb+?
                """).params(week,agency,ballad,rnb,ballad,rnb).update();
        var next=new Counters(request.sourceKey(),Math.max(prior.ballad(),request.ballad()),Math.max(prior.rnb(),request.rnb()));
        jdbc.sql("""
                INSERT INTO studio_listener(agency_id,source_key,ballad,rnb) VALUES(?,?,?,?)
                ON DUPLICATE KEY UPDATE ballad=?,rnb=?
                """).params(agency,next.sourceKey(),next.ballad(),next.rnb(),next.ballad(),next.rnb()).update();
        return next;
    }
}
