package com.musictycoon.production;

import static org.assertj.core.api.Assertions.assertThat;

import java.util.ArrayList;
import java.util.HashSet;
import java.util.List;
import java.util.Random;
import java.util.Set;

import org.junit.jupiter.api.Test;

/** T-S01: the remembered lineup is the true optimum. Compared with trying every assignment, 1,000 seeded states. */
class ProductionAdviceAssignTest {
    private static final int[] PART_SCORES = {15, 18, 21, 25}; // base 15 + rank bonus 0 · 3 · 6 · 10

    @Test
    void bitmaskDpMatchesExhaustiveSearchAndReturnsALineupWithThatScore() {
        Random random = new Random(20261220L);
        for (int round = 0; round < 1_000; round++) {
            int count = 1 + random.nextInt(8);
            List<int[]> members = new ArrayList<>();
            for (int m = 0; m < count; m++) {
                int[] scores = new int[ProductionAdvice.PARTS];
                for (int p = 0; p < scores.length; p++) scores[p] = PART_SCORES[random.nextInt(PART_SCORES.length)];
                members.add(scores);
            }
            ProductionAdvice.Assignment best = ProductionAdvice.assign(members, ProductionAdvice.PARTS);
            assertThat(best.score()).as("round %d", round).isEqualTo(brute(members, 0, 0));

            int sum = 0;
            Set<Integer> used = new HashSet<>();
            for (int p = 0; p < ProductionAdvice.PARTS; p++) {
                int m = best.memberOfPart()[p];
                if (m < 0) continue;
                assertThat(used.add(m)).as("member placed twice").isTrue();
                sum += members.get(m)[p];
            }
            assertThat(sum).isEqualTo(best.score());
            assertThat(used).hasSize(Math.min(count, ProductionAdvice.PARTS));
        }
    }

    @Test
    void emptyRosterGivesEmptyLineup() {
        ProductionAdvice.Assignment best = ProductionAdvice.assign(List.of(), ProductionAdvice.PARTS);
        assertThat(best.score()).isZero();
        assertThat(best.memberOfPart()).containsOnly(-1);
    }

    private static int brute(List<int[]> members, int index, int filled) {
        if (index == members.size()) return 0;
        int best = brute(members, index + 1, filled);
        for (int p = 0; p < ProductionAdvice.PARTS; p++)
            if ((filled & 1 << p) == 0)
                best = Math.max(best, members.get(index)[p] + brute(members, index + 1, filled | 1 << p));
        return best;
    }
}
