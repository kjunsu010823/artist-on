package com.musictycoon.ai;

import java.nio.charset.StandardCharsets;
import java.time.Instant;
import java.time.LocalDate;
import java.util.List;
import java.util.UUID;
import java.util.regex.Pattern;

import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.scheduling.annotation.Scheduled;
import org.springframework.stereotype.Service;
import tools.jackson.databind.JsonNode;
import tools.jackson.databind.json.JsonMapper;

/**
 * AI manager for ARTIST ON (docs/07-tech/ai-manager.md 15). Same rules as {@link AiService} with an install instead of
 * an agency: message check, daily allowance per install, cost accounting into the shared daily cap. The app's state
 * comes as a snapshot; this server only checks its size and shape, the AI service checks every field (AI-4).
 */
@Service
public class ArtistOnAiService {
    private static final Logger log = LoggerFactory.getLogger(ArtistOnAiService.class);
    static final int MAX_SNAPSHOT_BYTES = 8 * 1024;
    static final int SNAPSHOT_VERSION = 1;
    private static final Pattern INSTALL_ID = Pattern.compile("[0-9a-fA-F-]{32,36}");

    public record Session(String token, Instant expiresAt, int dailyLimit, int remaining, String notice) {}

    private final AiService ai;
    private final AiClient client;
    private final AiInstalls installs;
    private final AccessTokens tokens;
    private final GameConfig config;
    private final GameClock clock;
    private final JsonMapper json;
    private final MeterRegistry meters;
    private final Timer latency;
    private final Counter cost;

    ArtistOnAiService(AiService ai, AiClient client, AiInstalls installs, AccessTokens tokens, GameConfig config,
                      GameClock clock, JsonMapper json, MeterRegistry meters) {
        this.ai = ai;
        this.client = client;
        this.installs = installs;
        this.tokens = tokens;
        this.config = config;
        this.clock = clock;
        this.json = json;
        this.meters = meters;
        this.latency = Timer.builder("ai.artiston.latency").description("ARTIST ON AI 매니저 응답 시간")
                .publishPercentileHistogram().register(meters);
        this.cost = Counter.builder("ai.cost.usd").description("AI 매니저 Claude 비용 누계 (USD)").register(meters);
    }

    public Session session(String installId, String clientAddress) {
        String id = installId == null ? "" : installId.strip();
        if (!INSTALL_ID.matcher(id).matches())
            throw new ApiException(HttpStatus.BAD_REQUEST, "AI_INSTALL_INVALID", "앱을 다시 설치하거나 데이터를 확인해 주세요.");
        if (!installs.reserveIssue(clientAddress, clock.now(), clock.zone(), config.getInt("ai.artiston.session.per.ip.hour"))) {
            meters.counter("ai.artiston.sessions", "outcome", "limited").increment();
            throw new ApiException(HttpStatus.TOO_MANY_REQUESTS, "AI_SESSION_LIMIT", "잠시 뒤에 다시 시도해 주세요.");
        }
        long install = installs.upsert(id);
        AccessTokens.Issued issued = tokens.issueInstall(install);
        meters.counter("ai.artiston.sessions", "outcome", "issued").increment();
        int limit = dailyLimit();
        return new Session(issued.accessToken(), issued.expiresAt(), limit,
                Math.max(0, limit - installs.questions(install, clock.today())), AiService.NOTICE);
    }

    public AiService.Answer chat(long installId, String conversationId, String rawMessage, String entry, JsonNode snapshot) {
        String message = rawMessage == null ? "" : rawMessage.strip();
        if (message.isEmpty() || message.codePointCount(0, message.length()) > AiService.MAX_CHARS || ai.banned(message))
            throw new ApiException(HttpStatus.BAD_REQUEST, "AI_MESSAGE_INVALID", "질문은 1~200자로, 바르게 써 주세요.");
        Object shot = checkSnapshot(snapshot);
        if (!client.configured())
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "AI_UNAVAILABLE", "AI 매니저를 준비하고 있어요.");
        if (!installs.touch(installId))
            throw new ApiException(HttpStatus.UNAUTHORIZED, "AI_SESSION_EXPIRED", "AI 매니저를 다시 연결해 주세요.");
        LocalDate day = clock.today();
        int limit = dailyLimit();
        if (!installs.reserve(installId, day, limit)) {
            count("limited");
            throw new ApiException(HttpStatus.TOO_MANY_REQUESTS, "AI_DAILY_LIMIT",
                    "오늘 질문을 모두 썼어요. 내일 다시 물어봐 주세요.");
        }
        String conversation = conversationId == null || conversationId.isBlank()
                ? UUID.randomUUID().toString() : conversationId.strip();
        AiClient.Reply reply;
        Timer.Sample sample = Timer.start(meters);
        try {
            reply = client.chat(new AiClient.Chat(conversation, message, "", "ao-" + installId,
                    entry == null ? "" : entry, "artiston", shot));
        } catch (AiClient.Rejected e) {
            installs.release(installId, day);
            count("rejected");
            throw new ApiException(HttpStatus.BAD_REQUEST, "AI_SNAPSHOT_INVALID", "게임 상태를 읽지 못했어요. 앱을 다시 열어 주세요.");
        } catch (AiClient.Unavailable e) {
            installs.release(installId, day);
            count("unavailable");
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "AI_UNAVAILABLE",
                    "지금은 매니저가 잠시 자리를 비웠어요. 잠시 뒤에 다시 물어봐 주세요.");
        } finally {
            sample.stop(latency);
        }
        if ("unavailable".equals(reply.outcome())) installs.release(installId, day);
        AiClient.Usage u = reply.usage() == null ? new AiClient.Usage(0, 0, 0, 0, 0) : reply.usage();
        installs.addCost(installId, day, u.inputTokens(), u.outputTokens(), u.cacheReadTokens(),
                Math.round(u.costUsd() * 1_000_000));
        cost.increment(u.costUsd());
        count(reply.outcome());
        ai.checkCap(day);
        return new AiService.Answer(conversation, reply.answer(), reply.outcome(), reply.action(),
                reply.evidence() == null ? List.of() : reply.evidence(), reply.traceId(),
                Math.max(0, limit - installs.questions(installId, day)));
    }

    /** Size and version only; null means "no snapshot" (rule questions still work). */
    private Object checkSnapshot(JsonNode snapshot) {
        if (snapshot == null || snapshot.isNull()) return null;
        boolean ok = snapshot.isObject() && snapshot.path("v").isInt() && snapshot.path("v").asInt() == SNAPSHOT_VERSION
                && json.writeValueAsString(snapshot).getBytes(StandardCharsets.UTF_8).length <= MAX_SNAPSHOT_BYTES;
        if (!ok)
            throw new ApiException(HttpStatus.BAD_REQUEST, "AI_SNAPSHOT_INVALID", "게임 상태를 읽지 못했어요. 앱을 다시 열어 주세요.");
        return snapshot;
    }

    /** Thumbs up / down on one answer (P-15). Counted once per install and answer; the AI service gets it for its trace. */
    public void feedback(long installId, String traceId, int score, String reason) {
        if (score != 1 && score != -1)
            throw new ApiException(HttpStatus.BAD_REQUEST, "INVALID_REQUEST", "평가는 1 또는 -1이에요.");
        String why = reason == null || reason.isBlank() ? null : reason.strip();
        if (why != null && why.length() > 200) why = why.substring(0, 200);
        if (installs.feedback(installId, traceId, score, why)) {
            meters.counter("ai.artiston.feedback", "score", score > 0 ? "up" : "down").increment();
            client.feedback(traceId, score, why);
        }
    }

    /** ADR-027 retention. Daily at 04:30 game time; tests call it directly. */
    @Scheduled(cron = "${musictycoon.jobs.ai-install-cleanup-cron:0 30 4 * * *}", zone = "${musictycoon.zone:Asia/Seoul}")
    public void cleanup() {
        int[] n = installs.cleanup(clock.now(), clock.today(), clock.zone());
        if (n[0] + n[1] + n[2] > 0) log.info("ai install cleanup: installs={} usage={} issues={}", n[0], n[1], n[2]);
    }

    private int dailyLimit() {
        return config.getInt("ai.artiston.daily.questions");
    }

    private void count(String outcome) {
        meters.counter("ai.artiston.questions", "outcome", outcome == null ? "unknown" : outcome).increment();
    }
}
