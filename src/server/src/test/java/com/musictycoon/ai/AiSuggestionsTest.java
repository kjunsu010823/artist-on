package com.musictycoon.ai;

import static org.assertj.core.api.Assertions.assertThat;

import com.musictycoon.agency.hub.HubHudService.Code;
import com.musictycoon.agency.hub.HubHudService.Goal;
import org.junit.jupiter.api.Test;

/** T-S09: chips come from the goal code alone, three per code, the first one about the goal itself. */
class AiSuggestionsTest {
    @Test
    void everyGoalCodeHasThreeDistinctChips() {
        for (Code code : Code.values()) {
            var chips = AiSuggestions.forGoal(new Goal(code, 0, 1, 100, "발라드", 2));
            assertThat(chips).as(code.name()).hasSize(3).doesNotHaveDuplicates().allMatch(c -> !c.isBlank() && c.length() <= 30);
        }
        assertThat(AiSuggestions.forGoal(null)).hasSize(3);
    }

    @Test
    void challengeNamesTheGenre() {
        assertThat(AiSuggestions.forGoal(new Goal(Code.CHALLENGE, 0, 0, 0, "R&B", 3)).get(0)).contains("R&B");
        assertThat(AiSuggestions.forGoal(new Goal(Code.EARN, 300, 600, 0, null, 0)).get(0)).contains("돈");
    }
}
