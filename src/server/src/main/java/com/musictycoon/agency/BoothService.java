package com.musictycoon.agency;

public interface BoothService {
    /**
     * 진행 중인 제작과 부스를 사용하는 납품 일감을 함께 집계해 빈 부스가 있는지 확인한다.
     * 작업 배정 시 호출자는 같은 기획사의 부스 배정을 직렬화한 트랜잭션에서 검사한다.
     */
    boolean hasFree(long agencyId);
}
