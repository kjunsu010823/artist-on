package com.musictycoon.ops;

import java.util.ArrayList;
import java.util.List;
import java.util.Map;

import org.springframework.stereotype.Component;
import org.springframework.transaction.support.TransactionTemplate;

/**
 * Lets the AI manager lock its own channel when today's AI cost reaches the cap (D-83), exactly as an operator would
 * from the console, and tells the alert room once. Unlocking stays a person's decision in the console.
 */
@Component
public class AiSwitch {
    private final Gate gate;
    private final OpsAudit audit;
    private final AlertWebhook webhook;
    private final TransactionTemplate tx;

    AiSwitch(Gate gate, OpsAudit audit, AlertWebhook webhook, TransactionTemplate tx) {
        this.gate = gate;
        this.audit = audit;
        this.webhook = webhook;
        this.tx = tx;
    }

    /** Reads the switches again now instead of on the next 5 second tick. */
    public void reload() {
        gate.refresh();
    }

    public boolean locked() {
        return gate.locks().containsKey(Domain.AI);
    }

    /** @return true when this call locked it; false when it was already locked */
    public synchronized boolean lockForCost(String summary) {
        gate.refresh();
        if (locked()) return false;
        tx.executeWithoutResult(s -> {
            List<Gate.Lock> locks = new ArrayList<>();
            gate.locks().forEach((d, message) -> locks.add(new Gate.Lock(d, message)));
            locks.add(new Gate.Lock(Domain.AI, "오늘 AI 매니저 이용량이 많아 잠시 쉬어요. 내일 다시 이용해 주세요."));
            gate.save(Gate.LOCKS, new Gate.Locks(locks), null);
            audit.write(null, "CHANNEL_LOCK", "control", Domain.AI.name(), "AI 매니저 자동 잠금 (" + summary + ")", Map.of());
        });
        gate.refresh();
        webhook.send("[AI 매니저] 하루 비용 상한에 닿아 AI 질문을 잠갔습니다. " + summary);
        return true;
    }
}
