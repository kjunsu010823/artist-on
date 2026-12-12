package com.musictycoon.agency;

import java.math.BigDecimal;

public interface AgencyGrowth {
    /** 기획사에 경험치를 더하고 승급 기준에 도달하면 레벨도 함께 반영한다. */
    void addExp(long agencyId, int exp);

    /** 현재 기획사 레벨의 매출 배율을 반환한다. 예를 들어 1.05는 5% 증가다. */
    BigDecimal revenueMultiplier(long agencyId);
}
