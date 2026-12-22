package com.musictycoon.ops;

/** Request counts in a fixed ring of time slots. Old slots are reused, so memory does not grow. */
final class RollingSeries {
    /** Totals over a window, or one slot. */
    static final class Totals {
        long count;
        long clientErrors;
        long serverErrors;
        long sql;
        double sqlMs;
        long bytesIn;
        long bytesOut;
        final long[] bins = new long[LatencyHistogram.BINS];

        double percentile(double p) {
            return LatencyHistogram.percentile(bins, p);
        }

        private void clear() {
            count = clientErrors = serverErrors = sql = bytesIn = bytesOut = 0;
            sqlMs = 0;
            java.util.Arrays.fill(bins, 0);
        }

        private void add(Totals other) {
            count += other.count;
            clientErrors += other.clientErrors;
            serverErrors += other.serverErrors;
            sql += other.sql;
            sqlMs += other.sqlMs;
            bytesIn += other.bytesIn;
            bytesOut += other.bytesOut;
            for (int i = 0; i < bins.length; i++) bins[i] += other.bins[i];
        }
    }

    final int slotSeconds;
    private final Totals[] slots;
    private final long[] stamps;

    RollingSeries(int slotSeconds, int size) {
        this.slotSeconds = slotSeconds;
        this.slots = new Totals[size];
        this.stamps = new long[size];
        for (int i = 0; i < size; i++) slots[i] = new Totals();
    }

    synchronized void record(long epochSecond, int status, double ms, int sql, double sqlMs, long bytesIn, long bytesOut) {
        record(epochSecond, status, ms, sql, sqlMs, bytesIn, bytesOut, true);
    }

    /** @param timed false counts the request and its errors but leaves its time out of the percentiles */
    synchronized void record(long epochSecond, int status, double ms, int sql, double sqlMs, long bytesIn, long bytesOut,
                             boolean timed) {
        long stamp = epochSecond / slotSeconds;
        int i = (int) (stamp % slots.length);
        if (stamps[i] != stamp) {
            stamps[i] = stamp;
            slots[i].clear();
        }
        Totals slot = slots[i];
        slot.count++;
        if (status >= 500) slot.serverErrors++;
        else if (status >= 400) slot.clientErrors++;
        slot.sql += sql;
        slot.sqlMs += sqlMs;
        slot.bytesIn += bytesIn;
        slot.bytesOut += bytesOut;
        if (timed) slot.bins[LatencyHistogram.bin(ms)]++;
    }

    /** Everything in the last {@code seconds}, ending with the slot that contains now. */
    synchronized Totals window(long epochSecond, int seconds) {
        Totals total = new Totals();
        long last = epochSecond / slotSeconds;
        long first = last - Math.min(slots.length, Math.max(1, seconds / slotSeconds)) + 1;
        for (int i = 0; i < slots.length; i++)
            if (stamps[i] >= first && stamps[i] <= last) total.add(slots[i]);
        return total;
    }

    /** One slot by its stamp (epoch second / slotSeconds); zeros when nothing happened then. */
    synchronized Totals slot(long stamp) {
        Totals copy = new Totals();
        int i = (int) (stamp % slots.length);
        if (stamps[i] == stamp) copy.add(slots[i]);
        return copy;
    }

    int size() {
        return slots.length;
    }
}
