package com.musictycoon.artist;

import java.util.Arrays;

import com.musictycoon.common.config.GameConfig;

/** One live set of cutoffs for recruitment cards, production snapshots and experience awards. */
public record ArtistRanks(int practical, int skilled, int expert) {
    public static ArtistRanks load(GameConfig config) {
        int[] steps = Arrays.stream(config.get("artist.rank.exp").split(",", -1))
                .map(String::trim).mapToInt(Integer::parseInt).toArray();
        if (steps.length != 4 || steps[0] != 0 || steps[1] <= 0 || steps[2] <= steps[1] || steps[3] <= steps[2])
            throw new IllegalStateException("Invalid artist.rank.exp thresholds");
        return new ArtistRanks(steps[1], steps[2], steps[3]);
    }

    /** Public experience target. The top rank has no further threshold. */
    public int nextThreshold(int rank) {
        return switch (rank) {
            case 0 -> practical;
            case 1 -> skilled;
            case 2 -> expert;
            default -> 0;
        };
    }

    public int rankOf(int exp) {
        if (exp >= expert) return 3;
        if (exp >= skilled) return 2;
        if (exp >= practical) return 1;
        return 0;
    }
}
