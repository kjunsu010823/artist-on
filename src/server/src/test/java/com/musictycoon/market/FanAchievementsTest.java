package com.musictycoon.market;

import static org.assertj.core.api.Assertions.assertThat;

import java.time.LocalDate;
import java.util.Set;
import com.musictycoon.support.IntegrationTest;
import org.junit.jupiter.api.Test;
import org.springframework.beans.factory.annotation.Autowired;

class FanAchievementsTest extends IntegrationTest {
    @Autowired FanRanking fans;
    @Autowired FanAchievements achievements;

    @Test
    void retainsFirstMilestonesAfterRepeatedCaptureAndDoesNotGrantPermanentRewards() {
        long agency=createAgency(createUser(),100);
        LocalDate start=fans.firstWeek().plusWeeks(120);
        long second=createAgency(createUser(),100);
        Set<Integer> winningWeeks=Set.of(0,2,4,5,6,8,10,12,14,16);
        for(int i=0;i<52;i++) {
            LocalDate week=start.plusWeeks(i);
            jdbc.sql("INSERT INTO fan_week(week_start,closed,participant_count) VALUES(?,true,2)").param(week).update();
            jdbc.sql("INSERT INTO fan_ranking VALUES(?,?,100,?)").params(week,agency,winningWeeks.contains(i)?1:12).update();
            if (i==0 || i==2 || i==4)
                jdbc.sql("INSERT INTO fan_ranking VALUES(?,?,100,1)").params(week,second).update();
        }
        achievements.capture(start.plusWeeks(51));
        achievements.capture(start.plusWeeks(4));
        achievements.capture(start.plusWeeks(51));
        var milestones=jdbc.sql("""
                SELECT code,achieved_week FROM fan_achievement WHERE agency_id=? ORDER BY code
                """).param(agency).query((rs,n)->rs.getString(1)+":"+rs.getObject(2,LocalDate.class)).list();
        assertThat(milestones).containsExactly(
                "FIFTY_TWO_WEEKS:"+start.plusWeeks(51),"FIRST_TOP10:"+start,"FIRST_WIN:"+start,
                "TEN_WINS:"+start.plusWeeks(16),"THREE_CONSECUTIVE_WINS:"+start.plusWeeks(6),
                "THREE_WINS:"+start.plusWeeks(4));
        assertThat(jdbc.sql("SELECT code FROM fan_achievement WHERE agency_id=? ORDER BY code")
                .param(second).query(String.class).list()).containsExactly("FIRST_TOP10","FIRST_WIN","THREE_WINS");
        assertThat(balance(agency)).isEqualTo(100);
        assertThat(jdbc.sql("SELECT COUNT(*) FROM mail WHERE agency_id=?").param(agency).query(Integer.class).single())
                .isZero();
        assertThat(jdbc.sql("SELECT COUNT(*) FROM item_inventory WHERE agency_id=?")
                .param(agency).query(Integer.class).single()).isZero();
    }
}
