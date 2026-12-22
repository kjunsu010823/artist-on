package com.musictycoon.auction;

import java.math.BigInteger;

final class AuctionRules {
    static final int WINDOW_SECONDS=20;
    static final int PERCENT=5;
    static final long PRICE_UNIT=10_000;
    private static final BigInteger UNIT=BigInteger.valueOf(PRICE_UNIT);
    private static final BigInteger DENOMINATOR=BigInteger.valueOf(100).multiply(UNIT);

    private AuctionRules() {}

    /** The next offer is 105% of the current price, rounded up to a full 만원. */
    static long nextOffer(long current) {
        BigInteger next=BigInteger.valueOf(current).multiply(BigInteger.valueOf(100+PERCENT))
                .add(DENOMINATOR.subtract(BigInteger.ONE)).divide(DENOMINATOR).multiply(UNIT);
        // A bid above the representable balance cannot be made.
        return next.compareTo(BigInteger.valueOf(Long.MAX_VALUE))>0?0:next.longValueExact();
    }
}
