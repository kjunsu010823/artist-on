package com.musictycoon.wallet;

import com.musictycoon.common.error.ApiException;
import org.springframework.http.HttpStatus;

public class InsufficientCurrencyException extends ApiException {
    public InsufficientCurrencyException() {
        super(HttpStatus.CONFLICT, "INSUFFICIENT_CURRENCY", "재화가 부족합니다.");
    }
}
