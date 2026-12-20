package com.musictycoon.ai;

import java.time.LocalDate;
import java.util.Arrays;
import java.util.List;
import java.util.Map;
import java.util.UUID;

import com.musictycoon.agency.hub.HubHudService;
import com.musictycoon.common.auth.AccessTokens;
import com.musictycoon.common.auth.CurrentAgency;
import com.musictycoon.common.config.GameConfig;
import com.musictycoon.common.error.ApiException;
import com.musictycoon.common.time.GameClock;
import com.musictycoon.ops.AiSwitch;
import io.micrometer.core.instrument.Counter;
import io.micrometer.core.instrument.MeterRegistry;
import io.micrometer.core.instrument.Timer;
import org.slf4j.Logger;
import org.slf4j.LoggerFactory;
import org.springframework.http.HttpStatus;
import org.springframework.stereotype.Service;

/**
 * FR-021 AI manager. The server owns the rules around the AI: input check, daily allowance, the read-only token, cost
 * accounting and the cost cap. The AI service only answers.
 */
@Service
public class AiService {
    private static final Logger log = LoggerFactory.getLogger(AiService.class);
    static final int MAX_CHARS = 200;

    public record Suggestions(List<String> questions, int remaining, int dailyLimit, String notice) {}

    public record Answer(String conversationId, String answer, String outcome, Map<String, String> action,
                         List<AiClient.Evidence> evidence, String traceId, int remaining) {}

    static final String NOTICE = "질문 글자는 답을 만들고 품질을 살피려고 30일 동안 보관해요. 개인 정보는 쓰지 말아 주세요.";

    private final CurrentAgency currentAgency;
    private final AccessTokens tokens;
    private final AiClient client;
    private final AiUsage usage;
    private final GameConfig config;
    private final GameClock clock;
    private final HubHudService hud;
    private final AiSwitch aiSwitch;
    private final MeterRegistry meters;
    private final Timer latency;
    private final Counter cost;

    AiService(CurrentAgency currentAgency, AccessTokens tokens, AiClient client, AiUsage usage, GameConfig config,
              GameClock clock, HubHudService hud, AiSwitch aiSwitch, MeterRegistry meters) {
        this.currentAgency = currentAgency;
        this.tokens = tokens;
        this.client = client;
        this.usage = usage;
        this.config = config;
        this.clock = clock;
        this.hud = hud;
        this.aiSwitch = aiSwitch;
        this.meters = meters;
        this.latency = Timer.builder("ai.latency").description("AI 매니저 응답 시간").publishPercentileHistogram()
                .register(meters);
        this.cost = Counter.builder("ai.cost.usd").description("AI 매니저 Claude 비용 누계 (USD)").register(meters);
    }

    public Suggestions suggestions() {
        long agencyId = currentAgency.id();
        HubHudService.Goal goal;
        try {
            goal = hud.read().goal();
        } catch (Exception e) {
            goal = null;
        }
        int limit = dailyLimit();
        return new Suggestions(AiSuggestions.forGoal(goal), Math.max(0, limit - usage.questions(agencyId, today())), limit,
                NOTICE);
    }

    public Answer chat(String conversationId, String rawMessage, String entry) {
        long agencyId = currentAgency.id();
        long userId = currentAgency.userId();
        String message = rawMessage == null ? "" : rawMessage.strip();
        if (message.isEmpty() || message.codePointCount(0, message.length()) > MAX_CHARS || banned(message))
            throw new ApiException(HttpStatus.BAD_REQUEST, "AI_MESSAGE_INVALID", "질문은 1~200자로, 바르게 써 주세요.");
        if (!client.configured())
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "AI_UNAVAILABLE", "AI 매니저를 준비하고 있어요.");
        LocalDate day = today();
        int limit = dailyLimit();
        if (!usage.reserve(agencyId, day, limit)) {
            count("limited");
            throw new ApiException(HttpStatus.TOO_MANY_REQUESTS, "AI_DAILY_LIMIT",
                    "오늘 질문을 모두 썼어요. 내일 다시 물어봐 주세요.");
        }
        String conversation = conversationId == null || conversationId.isBlank()
                ? UUID.randomUUID().toString() : conversationId.strip();
        AiClient.Reply reply;
        Timer.Sample sample = Timer.start(meters);
        try {
            String token = tokens.issueAiRead(userId).accessToken();
            reply = client.chat(new AiClient.Chat(conversation, message, token, Long.toString(agencyId),
                    entry == null ? "" : entry));
        } catch (AiClient.Unavailable e) {
            usage.release(agencyId, day);
            count("unavailable");
            throw new ApiException(HttpStatus.SERVICE_UNAVAILABLE, "AI_UNAVAILABLE",
                    "지금은 매니저가 잠시 자리를 비웠어요. 잠시 뒤에 다시 물어봐 주세요.");
        } finally {
            sample.stop(latency);
        }
        if ("unavailable".equals(reply.outcome())) usage.release(agencyId, day);
        AiClient.Usage u = reply.usage() == null ? new AiClient.Usage(0, 0, 0, 0, 0) : reply.usage();
        long micros = Math.round(u.costUsd() * 1_000_000);
        usage.addCost(agencyId, day, u.inputTokens(), u.outputTokens(), u.cacheReadTokens(), micros);
        cost.increment(u.costUsd());
        count(reply.outcome());
        checkCap(day);
        return new Answer(conversation, reply.answer(), reply.outcome(), reply.action(), reply.evidence() == null ? List.of() : reply.evidence(),
                reply.traceId(), Math.max(0, limit - usage.questions(agencyId, day)));
    }

    public void feedback(String traceId, int score, String reason) {
        if (score != 1 && score != -1)
            throw new ApiException(HttpStatus.BAD_REQUEST, "INVALID_REQUEST", "평가는 1 또는 -1이에요.");
        long agencyId = currentAgency.id();
        String why = reason == null || reason.isBlank() ? null : reason.strip();
        if (why != null && why.length() > 200) why = why.substring(0, 200);
        if (usage.feedback(agencyId, traceId, score, why)) {
            meters.counter("ai.feedback", "score", score > 0 ? "up" : "down").increment();
            client.feedback(traceId, score, why);
        }
    }

    private void checkCap(LocalDate day) {
        long capMicros = config.getDecimal("ai.daily.cost.usd").movePointRight(6).longValue();
        long spent = usage.dayCostMicros(day);
        if (spent >= capMicros && aiSwitch.lockForCost(String.format("오늘 비용 $%.2f / 상한 $%.2f", spent / 1e6, capMicros / 1e6)))
            log.warn("AI cost cap reached: {} / {} micros", spent, capMicros);
    }

    private boolean banned(String message) {
        String folded = message.toLowerCase().replace(" ", "");
        return config.find("agency.name.banned").map(v -> Arrays.stream(v.split(","))
                .map(String::strip).filter(w -> !w.isEmpty())
                .anyMatch(w -> folded.contains(w.toLowerCase()))).orElse(false);
    }

    private int dailyLimit() {
        return config.getInt("ai.daily.questions");
    }

    private LocalDate today() {
        return clock.today();
    }

    private void count(String outcome) {
        meters.counter("ai.questions", "outcome", outcome == null ? "unknown" : outcome).increment();
    }
}
