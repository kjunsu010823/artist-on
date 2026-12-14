package com.musictycoon.agency;

import java.math.BigDecimal;

public interface PracticeQuery {
    /** Training captures this multiplier at the start of a session. */
    record Practice(int level, int seats, BigDecimal efficiency) {}

    Practice practice(long agencyId);
}
