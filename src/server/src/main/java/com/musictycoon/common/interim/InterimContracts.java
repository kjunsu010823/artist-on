package com.musictycoon.common.interim;

import java.math.BigDecimal;
import java.sql.Timestamp;
import java.time.Duration;
import java.time.Instant;
import java.util.Arrays;
import java.util.Map;

import com.musictycoon.agency.AgencyGrowth;
import com.musictycoon.agency.BoothService;
import com.musictycoon.agency.FacilityQuery;
import com.musictycoon.artist.ArtistGrowth;
import com.musictycoon.artist.ArtistLock;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.mail.MailQuery;
import com.musictycoon.mail.MailService;
import com.musictycoon.notification.NotificationQuery;
import com.musictycoon.notification.NotificationService;
import com.musictycoon.production.ProductionQuery;
import org.springframework.boot.autoconfigure.AutoConfiguration;
import org.springframework.boot.autoconfigure.condition.ConditionalOnMissingBean;
import org.springframework.context.annotation.Bean;
import org.springframework.jdbc.core.simple.JdbcClient;

/**
 * Stand-ins for Seyoung's contracts (agency, artist, mail, notification) so production, release and the admin tools
 * run end to end before her implementations exist. Registered as an auto-configuration: each bean backs off as soon
 * as a real {@code @Component} of the same interface appears, so nothing here needs to be deleted by hand.
 * The rules follow docs/02-game-design/economy.md and the game_config keys seeded by Junsu's migration.
 */
@AutoConfiguration
public class InterimContracts {

    @Bean
    @ConditionalOnMissingBean
    ArtistLock interimArtistLock(JdbcClient jdbc) {
        return new ArtistLock() {
            @Override
            public boolean occupy(long artistId, WorkStatus status) {
                return jdbc.sql("UPDATE artist SET status = ? WHERE id = ? AND status = 'IDLE'")
                        .params(status.name(), artistId).update() == 1;
            }

            @Override
            public void free(long artistId) {
                jdbc.sql("UPDATE artist SET status = 'IDLE' WHERE id = ? AND status IN ('TRAINING', 'PRODUCING', 'ON_GIG')")
                        .param(artistId).update();
            }
        };
    }

    @Bean
    @ConditionalOnMissingBean
    ArtistGrowth interimArtistGrowth(JdbcClient jdbc, GameConfig config) {
        return new ArtistGrowth() {
            @Override
            public int rankOf(long artistId, long sessionId) {
                int exp = jdbc.sql("SELECT exp FROM artist_skill WHERE artist_id = ? AND session_id = ?")
                        .params(artistId, sessionId).query(Integer.class).optional().orElse(0);
                return rank(ints(config.get("artist.rank.exp")), exp);
            }

            @Override
            public void addExp(long artistId, long sessionId, int exp) {
                int[] steps = ints(config.get("artist.rank.exp"));
                record Skill(int exp, int limit) {}
                jdbc.sql("SELECT exp, limit_rank FROM artist_skill WHERE artist_id = ? AND session_id = ? FOR UPDATE")
                        .params(artistId, sessionId)
                        .query((rs, n) -> new Skill(rs.getInt("exp"), rs.getInt("limit_rank")))
                        .optional()
                        .ifPresent(skill -> {
                            // The hidden limit rank caps experience just below the next rank's threshold.
                            int next = skill.exp() + exp;
                            if (skill.limit() + 1 < steps.length)
                                next = Math.min(next, Math.max(skill.exp(), steps[skill.limit() + 1] - 1));
                            jdbc.sql("UPDATE artist_skill SET exp = ? WHERE artist_id = ? AND session_id = ?")
                                    .params(next, artistId, sessionId).update();
                        });
            }
        };
    }

    @Bean
    @ConditionalOnMissingBean
    AgencyGrowth interimAgencyGrowth(JdbcClient jdbc, GameConfig config) {
        return new AgencyGrowth() {
            @Override
            public void addExp(long agencyId, int exp) {
                jdbc.sql("UPDATE agency SET exp = exp + ? WHERE id = ?").params(exp, agencyId).update();
                int total = jdbc.sql("SELECT exp FROM agency WHERE id = ?").param(agencyId).query(Integer.class).single();
                int level = rank(ints(config.get("agency.level.exp")), total) + 1;
                jdbc.sql("UPDATE agency SET level = GREATEST(level, ?) WHERE id = ?").params(level, agencyId).update();
            }

            @Override
            public BigDecimal revenueMultiplier(long agencyId) {
                int level = jdbc.sql("SELECT level FROM agency WHERE id = ?").param(agencyId).query(Integer.class).single();
                return BigDecimal.ONE.add(config.getDecimal("agency.revenue.step").multiply(BigDecimal.valueOf(level - 1L)));
            }
        };
    }

    @Bean
    @ConditionalOnMissingBean
    FacilityQuery interimFacilityQuery(JdbcClient jdbc, GameConfig config) {
        return agencyId -> {
            int level = jdbc.sql("SELECT level FROM facility WHERE agency_id = ? AND type = 'STUDIO'")
                    .param(agencyId).query(Integer.class).optional().orElse(1);
            int index = Math.max(0, level - 1);
            int[] booths = ints(config.get("facility.studio.booths"));
            String[] times = config.get("facility.studio.time").split(",");
            return new FacilityQuery.Studio(booths[Math.min(index, booths.length - 1)],
                    new BigDecimal(times[Math.min(index, times.length - 1)].trim()));
        };
    }

    @Bean
    @ConditionalOnMissingBean
    BoothService interimBoothService(JdbcClient jdbc, FacilityQuery facilities, ProductionQuery productions) {
        return agencyId -> {
            long gigs = jdbc.sql("""
                            SELECT COUNT(*) FROM gig_assignment a JOIN gig g ON g.id = a.gig_id
                            WHERE a.agency_id = ? AND a.status = 'IN_PROGRESS' AND g.uses_booth = TRUE
                            """).param(agencyId).query(Long.class).single();
            return facilities.studio(agencyId).boothCount() > productions.countBoothUse(agencyId) + gigs;
        };
    }

    @Bean
    @ConditionalOnMissingBean
    MailService interimMailService(JdbcClient jdbc, GameClock clock, GameConfig config) {
        Map<MailService.MailType, String> titles = Map.of(
                MailService.MailType.AUCTION_REFUND, "경매 입찰금 반환",
                MailService.MailType.ADMIN_GRANT, "운영자 지급",
                MailService.MailType.REWARD, "보상");
        return new MailService() {
            @Override
            public void send(long agencyId, MailType type, long amount, String sourceType, long sourceId) {
                Instant expires = type == MailType.AUCTION_REFUND ? null
                        : clock.now().plus(Duration.ofDays(config.getInt("mail.expire.days")));
                jdbc.sql("""
                        INSERT INTO mail (agency_id, type, title, currency_amount, source_type, source_id, expires_at)
                        VALUES (?, ?, ?, ?, ?, ?, ?) ON DUPLICATE KEY UPDATE id = id
                        """).params(agencyId,type.name(),titles.get(type),amount,sourceType,sourceId,
                                expires == null ? null : Timestamp.from(expires)).update();
            }

            @Override
            public void sendItemRewards(java.util.List<ItemReward> rewards) {
                Instant expires=clock.now().plus(Duration.ofDays(config.getInt("mail.expire.days")));
                for (ItemReward reward : rewards) {
                    jdbc.sql("""
                            INSERT INTO mail(agency_id,type,title,item_id,item_qty,source_type,source_id,expires_at)
                            VALUES(?,'REWARD',?,?,?,?,?,?) ON DUPLICATE KEY UPDATE id=id
                            """).params(reward.agencyId(),reward.title(),reward.itemId(),reward.quantity(),
                                    reward.sourceType(),reward.sourceId(),Timestamp.from(expires)).update();
                }
            }
        };
    }

    @Bean
    @ConditionalOnMissingBean
    MailQuery interimMailQuery(JdbcClient jdbc) {
        return agencyId -> jdbc.sql("SELECT COUNT(*) FROM mail WHERE agency_id = ? AND claimed_at IS NULL")
                .param(agencyId).query(Long.class).single();
    }

    @Bean
    @ConditionalOnMissingBean
    NotificationService interimNotificationService(JdbcClient jdbc) {
        Map<String, String> messages = Map.of(
                "PRODUCTION_DONE", "곡 제작이 끝났어요. 녹음실에서 발매해 주세요.");
        return (agencyId, type, linkTarget) -> jdbc.sql(
                        "INSERT INTO notification (agency_id, type, message, link_target) VALUES (?, ?, ?, ?)")
                .params(agencyId, type, messages.getOrDefault(type, type), linkTarget)
                .update();
    }

    @Bean
    @ConditionalOnMissingBean
    NotificationQuery interimNotificationQuery(JdbcClient jdbc) {
        return (agencyId, time) -> jdbc.sql("""
                        SELECT COUNT(*) FROM notification WHERE agency_id = ? AND created_at > ?
                        AND type NOT IN ('AUCTION_NOTICE', 'AUCTION_OPEN')
                        """)
                .params(agencyId, Timestamp.from(time)).query(Long.class).single();
    }

    static int[] ints(String csv) {
        return Arrays.stream(csv.split(",")).map(String::trim).mapToInt(Integer::parseInt).toArray();
    }

    /** Index of the highest threshold reached: thresholds {0,120,480,1200} and 500 exp give 2. */
    static int rank(int[] thresholds, int exp) {
        int rank = 0;
        for (int i = 0; i < thresholds.length; i++) if (exp >= thresholds[i]) rank = i;
        return rank;
    }
}
