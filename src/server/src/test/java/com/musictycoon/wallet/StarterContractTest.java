package com.musictycoon.wallet;

import static org.assertj.core.api.Assertions.assertThat;
import static org.assertj.core.api.Assertions.assertThatThrownBy;

import java.util.Random;

import com.musictycoon.wallet.StarterContract.Result;
import com.musictycoon.wallet.StarterContract.State;
import org.junit.jupiter.api.Test;

class StarterContractTest {
    @Test
    void debutLeavesOneHundredStaminaAndTheLastRecoveryTickDoesNotPay() {
        State debut = new State(25, 0, 2_880, 0);
        Result shift = StarterContract.apply(debut, true, 125, 0);
        assertThat(shift.earned()).isEqualTo(125L * 279);
        assertThat(shift.state().restTicks()).isEqualTo(8);
        Result recovered = StarterContract.apply(shift.state(), true, 8, shift.balance());
        assertThat(recovered.earned()).isZero();
        assertThat(recovered.state().restTicks()).isZero();
        Result next = StarterContract.apply(recovered.state(), true, 150, recovered.balance());
        assertThat(next.earned()).isEqualTo(150L * 279);
        assertThat(next.state().restTicks()).isEqualTo(8);
    }

    @Test
    void payrollSupportEndsAfterOneDayEvenWhenWorkIsPaused() {
        State initial = new State(0, 8, 2_880, 0);
        assertThat(initial.dailyBill()).isEqualTo(100_000);
        Result first = StarterContract.apply(initial, false, 2_880, 500_000);
        assertThat(first).isEqualTo(new Result(new State(0, 0, 0, 0), 0, 100_000, 400_000));
        assertThat(first.state().dailyBill()).isEqualTo(190_000);
        Result next = StarterContract.apply(first.state(), false, 2_880, first.balance());
        assertThat(next.paid()).isEqualTo(190_000);
        assertThat(next.balance()).isEqualTo(210_000);
    }

    @Test
    void anUnpaidRestBillCannotConsumeLaterEarnings() {
        Result result = StarterContract.apply(new State(0, 1, 1, 0), true, 2, 2);
        // First tick can collect just 2 of 34. Next tick collects 66 including the fraction.
        assertThat(result).isEqualTo(new Result(new State(1, 0, 0, 2_000), 279, 68, 213));
    }

    @Test
    void splittingAWindowPreservesBalanceStaminaAndFractionalBills() {
        State initial = new State(149, 0, 6, 2_879);
        Result full = StarterContract.apply(initial, true, 86_400, 0);
        Result first = StarterContract.apply(initial, true, 5, 0);
        Result rest = StarterContract.apply(first.state(), true, 86_395, first.balance());
        assertThat(full).isEqualTo(new Result(rest.state(), first.earned() + rest.earned(),
                first.paid() + rest.paid(), rest.balance()));
        assertThat(StarterContract.apply(initial, true, 31 * 2_880, 0)).isEqualTo(full);
        assertThat(StarterContract.apply(full.state(), true, 0, full.balance()))
                .isEqualTo(new Result(full.state(), 0, 0, full.balance()));
    }

    @Test
    void bulkSettlementMatchesIndividualTicksIncludingLowBalancesAndIdlePeriods() {
        Random random = new Random(20261220);
        for (int i = 0; i < 80; i++) {
            int rest = random.nextInt(9);
            State state = new State(rest == 0 ? random.nextInt(150) : 0, rest,
                    random.nextInt(2_881), random.nextInt(2_880));
            boolean working = random.nextBoolean();
            int ticks = random.nextInt(86_401);
            long balance = random.nextInt(300);
            assertThat(StarterContract.apply(state, working, ticks, balance))
                    .as("case %s, %s, working=%s, ticks=%s", i, state, working, ticks)
                    .isEqualTo(replay(state, working, ticks, balance));
        }
    }

    private static Result replay(State state, boolean working, int ticks, long balance) {
        int work = state.workTicks(), rest = state.restTicks();
        int support = state.supportTicks(), carry = state.billCarry();
        long earned = 0, paid = 0;
        for (int tick = 0; tick < ticks; tick++) {
            if (rest > 0) {
                rest--;
            } else if (working) {
                earned += 279;
                balance += 279;
                if (++work == 150) {
                    work = 0;
                    rest = 8;
                }
            }
            carry += support > 0 ? 100_000 : 190_000;
            if (support > 0) support--;
            long cost = Math.min(balance, carry / 2_880);
            balance -= cost;
            paid += cost;
            carry %= 2_880;
        }
        return new Result(new State(work, rest, support, carry), earned, paid, balance);
    }

    @Test
    void rejectsCorruptedProgressNegativeInputsAndLedgerOverflow() {
        assertThatThrownBy(() -> new State(150, 0, 0, 0)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> new State(1, 1, 0, 0)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> new State(0, 0, 0, 2_880)).isInstanceOf(IllegalArgumentException.class);
        State state = new State(0, 0, 0, 0);
        assertThatThrownBy(() -> StarterContract.apply(state, true, -1, 0)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> StarterContract.apply(state, true, 1, -1)).isInstanceOf(IllegalArgumentException.class);
        assertThatThrownBy(() -> StarterContract.apply(state, true, 1, Long.MAX_VALUE))
                .isInstanceOf(ArithmeticException.class);
    }
}
