package com.musictycoon.wallet;

import java.util.Objects;

/** The C-grade founding agency, with its one equipped starter contract and level-one rooms. */
public final class StarterContract {
    // Starting board: base 500 + 500 * 2/25, multiplied by 1 + 0.08 * 3/7, rounded down.
    public static final int RATE = 558;
    private static final int TICKS_PER_DAY = 2_880;
    public static final int MAX_TICKS = 30 * TICKS_PER_DAY;
    private static final int WORK_TICKS = 150; // 120 stamina at 4/5 per tick
    private static final int REST_TICKS = 8;   // four minutes
    private static final int FULL_BILL = 190_000; // four salaries, rent and five rooms
    private static final int SUPPORTED_BILL = FULL_BILL - 3 * 30_000;

    private StarterContract() {}

    /** workTicks counts stamina already used since full recovery, even during a pause in work. */
    public record State(int workTicks, int restTicks, int supportTicks, int billCarry) {
        public State {
            if (workTicks < 0 || workTicks >= WORK_TICKS || restTicks < 0 || restTicks > REST_TICKS
                    || (restTicks > 0 && workTicks != 0) || supportTicks < 0 || supportTicks > TICKS_PER_DAY
                    || billCarry < 0 || billCarry >= TICKS_PER_DAY) {
                throw new IllegalArgumentException("Invalid starter contract state");
            }
        }

        public int dailyBill() {
            return supportTicks > 0 ? SUPPORTED_BILL : FULL_BILL;
        }
    }

    public record Result(State state, long earned, long paid, long balance) {}

    /** Settle completed half-minutes under the previous assignment. The caller owns the time cursor. */
    public static Result apply(State state, boolean working, int ticks, long balance) {
        Objects.requireNonNull(state);
        if (ticks < 0 || balance < 0) throw new IllegalArgumentException("Negative time or balance");
        int remaining = Math.min(ticks, MAX_TICKS);
        int work = state.workTicks();
        int rest = state.restTicks();
        int support = state.supportTicks();
        int carry = state.billCarry();
        long earned = 0;
        long paid = 0;

        while (remaining > 0) {
            // Each work tick earns more than the largest bill. In a rest or idle run no money
            // comes in. Within either kind of run a single balance cap is therefore exact.
            int run = remaining;
            if (rest > 0) {
                run = Math.min(run, rest);
                rest -= run;
            } else if (working) {
                run = Math.min(run, WORK_TICKS - work);
                earned += (long) run * (RATE / 2);
                work += run;
                if (work == WORK_TICKS) {
                    work = 0;
                    rest = REST_TICKS;
                }
            }

            int subsidized = Math.min(support, run);
            long bill = carry + (long) subsidized * SUPPORTED_BILL + (long) (run - subsidized) * FULL_BILL;
            support -= subsidized;
            carry = (int) (bill % TICKS_PER_DAY);
            // The ledger posts gross earnings first, then the costs actually collected.
            long available = Math.addExact(balance, earned) - paid;
            paid += Math.min(available, bill / TICKS_PER_DAY);
            remaining -= run;
        }
        return new Result(new State(work, rest, support, carry), earned, paid, balance + earned - paid);
    }
}
