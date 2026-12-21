package com.musictycoon.market;

import static org.mockito.Mockito.*;

import java.time.LocalDate;
import java.util.Optional;

import com.musictycoon.market.MarketAggregation.Kind;
import org.junit.jupiter.api.Test;

class MarketSchedulerTest {
    private final MarketAggregation aggregation = mock(MarketAggregation.class);
    private final MarketBatch batch = mock(MarketBatch.class);
    private final MarketScheduler scheduler = new MarketScheduler(aggregation, batch);

    @Test
    void startsWithLatestPeriodAndSkipsAlreadyCompletedPeriod() {
        LocalDate day = LocalDate.of(2026, 12, 20);
        when(aggregation.latestClosed(Kind.DAILY)).thenReturn(day);
        when(aggregation.lastCompleted(Kind.DAILY)).thenReturn(Optional.empty()).thenReturn(Optional.of(day));
        scheduler.daily();
        scheduler.daily();
        verify(batch, times(1)).aggregate(Kind.DAILY, day);
    }

    @Test
    void catchesUpSevenMissedWeeksPerTick() {
        when(aggregation.weeklyEnabled()).thenReturn(true);
        LocalDate monday = LocalDate.of(2026, 10, 5);
        when(aggregation.latestClosed(Kind.WEEKLY)).thenReturn(monday.plusWeeks(9));
        when(aggregation.lastCompleted(Kind.WEEKLY)).thenReturn(Optional.of(monday));
        scheduler.weekly();
        for (int i = 1; i <= 7; i++) verify(batch).aggregate(Kind.WEEKLY, monday.plusWeeks(i));
        verify(batch, never()).aggregate(Kind.WEEKLY, monday.plusWeeks(8));
    }

    @Test
    void retriesFailedPeriodOnNextTickWithoutSkipping() {
        LocalDate day = LocalDate.of(2026, 12, 20);
        when(aggregation.latestClosed(Kind.DAILY)).thenReturn(day);
        when(aggregation.lastCompleted(Kind.DAILY)).thenReturn(Optional.of(day.minusDays(2)));
        doThrow(new IllegalStateException("database unavailable")).doNothing()
                .when(batch).aggregate(Kind.DAILY, day.minusDays(1));
        org.assertj.core.api.Assertions.assertThatThrownBy(scheduler::daily).isInstanceOf(IllegalStateException.class);
        verify(batch, never()).aggregate(Kind.DAILY, day);
        scheduler.daily();
        verify(batch, times(2)).aggregate(Kind.DAILY, day.minusDays(1));
        verify(batch).aggregate(Kind.DAILY, day);
    }
}
