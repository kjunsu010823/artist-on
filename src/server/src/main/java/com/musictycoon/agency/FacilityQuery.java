package com.musictycoon.agency;

import java.math.BigDecimal;

public interface FacilityQuery {
    /** 현재 녹음실 단계에서 제공하는 전체 부스 수와 기본 제작 시간에 곱할 배율. */
    record Studio(int boothCount, BigDecimal productionTimeMultiplier) {}

    Studio studio(long agencyId);
}
