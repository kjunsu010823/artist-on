package com.musictycoon.ops;

/** Request counts by latency bin. Merging two histograms is adding the arrays, so any time window gives percentiles. */
final class LatencyHistogram {
    /** Upper edge of each bin in milliseconds; the last bin has no upper edge. */
    static final double[] EDGES = {1, 2, 3, 5, 7, 10, 15, 20, 30, 50, 70, 100, 150, 200, 300, 500, 700, 1000, 1500,
            2000, 3000, 5000, 10000};
    static final int BINS = EDGES.length + 1;

    private LatencyHistogram() {}

    static int bin(double ms) {
        for (int i = 0; i < EDGES.length; i++) if (ms <= EDGES[i]) return i;
        return EDGES.length;
    }

    /** Linear inside the bin that contains the rank; the open last bin answers its lower edge. */
    static double percentile(long[] bins, double p) {
        long total = 0;
        for (long n : bins) total += n;
        if (total == 0) return 0;
        double rank = p * total;
        double seen = 0;
        for (int i = 0; i < bins.length; i++) {
            if (bins[i] == 0) continue;
            if (seen + bins[i] >= rank) {
                double low = i == 0 ? 0 : EDGES[i - 1];
                if (i == EDGES.length) return low;
                return low + (EDGES[i] - low) * Math.clamp((rank - seen) / bins[i], 0, 1);
            }
            seen += bins[i];
        }
        return EDGES[EDGES.length - 1];
    }
}
