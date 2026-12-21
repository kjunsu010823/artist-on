package com.musictycoon.market;

import java.sql.Timestamp;

import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import org.springframework.dao.DuplicateKeyException;
import org.springframework.http.HttpStatus;
import org.springframework.jdbc.core.simple.JdbcClient;
import org.springframework.web.bind.annotation.RestController;
import org.springframework.transaction.annotation.Transactional;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;

@RestController
class StudioSyncController {
    // Matches Agency.PartPoints, MusicState.Qualifies and InviteBand. No client clock or fan balance.
    private static final int[] POINTS={15,18,21,25}, SCORE={66,78,90}, INDEX={650,900,1050};
    record Play(String eventKey,int track,int[] levels,int rank,int producer,boolean performed) {
        int award() {
            if (eventKey==null || !eventKey.matches("[0-9a-f]{32}") || track<1 || track>6 ||
                    levels==null || levels.length!=4 || rank<0 || rank>3 || producer<0 || producer>3)
                throw invalid();
            int score=0, fans=60;
            for (int level:levels) {
                if (level<0 || level>3) throw invalid();
                score+=POINTS[level];
                fans+=2*level;
            }
            int stage=(track-1)%3;
            if (score<SCORE[stage] || score*10*(100+rank*5+producer*3)/100<INDEX[stage]) throw invalid();
            return fans;
        }

        String snapshot() {
            return ""+rank+producer+levels[0]+levels[1]+levels[2]+levels[3];
        }

        private ApiException invalid() {
            return new ApiException(HttpStatus.BAD_REQUEST,"INVALID_STUDIO_PLAY","정식 발매 조건을 확인해 주세요.");
        }
    }
    record Receipt(String eventKey,boolean performed,int creditedFans) {}
    private record Saved(long id,String key,String snapshot,boolean performed) {}

    private final JdbcClient jdbc;
    private final GameClock clock;
    private final CurrentAgency current;
    private final FanRanking ranking;

    StudioSyncController(JdbcClient jdbc,GameClock clock,CurrentAgency current,FanRanking ranking) {
        this.jdbc=jdbc;
        this.clock=clock;
        this.current=current;
        this.ranking=ranking;
    }

    @PostMapping("/api/v1/market/studio/plays")
    @Transactional
    Receipt sync(@RequestBody Play play) {
        long agency=current.id();
        int award=play.award();
        // Serialize first delivery and retries, including simultaneous release and show messages.
        jdbc.sql("SELECT id FROM agency WHERE id=? FOR UPDATE").param(agency).query(Long.class).single();
        var saved=find(agency,play.track());
        var now=clock.now();
        if (saved==null) {
            try {
                int inserted=jdbc.sql("""
                        INSERT INTO studio_release(agency_id,event_key,track_no,genre_id,snapshot,fan_award,released_at)
                        SELECT ?,?,?,id,?,?,? FROM genre WHERE code=? AND released
                        """).params(agency,play.eventKey(),play.track(),play.snapshot(),award,Timestamp.from(now),
                                play.track()<=3?"BALLAD":"RNB").update();
                if (inserted==0) throw new ApiException(HttpStatus.CONFLICT,"STUDIO_GENRE_UNAVAILABLE","장르 준비 중이에요.");
            } catch (DuplicateKeyException duplicate) {
                throw conflict();
            }
            saved=find(agency,play.track());
        }
        if (!saved.key().equals(play.eventKey()) || !saved.snapshot().equals(play.snapshot())) throw conflict();
        boolean credit=play.performed() && !saved.performed();
        if (credit) {
            ranking.recordStudio(agency,saved.id(),award,now);
            jdbc.sql("UPDATE studio_release SET performed_at=? WHERE id=?")
                    .params(Timestamp.from(now),saved.id()).update();
        }
        return new Receipt(saved.key(),saved.performed() || credit,credit?award:0);
    }

    private Saved find(long agency,int track) {
        return jdbc.sql("""
                SELECT id,event_key,snapshot,performed_at IS NOT NULL FROM studio_release
                WHERE agency_id=? AND track_no=? FOR UPDATE
                """).params(agency,track).query((rs,n)->new Saved(rs.getLong(1),rs.getString(2),
                        rs.getString(3),rs.getBoolean(4))).optional().orElse(null);
    }

    private ApiException conflict() {
        return new ApiException(HttpStatus.CONFLICT,"STUDIO_PLAY_CONFLICT","이미 다른 발매 기록이 연결돼 있어요.");
    }
}
