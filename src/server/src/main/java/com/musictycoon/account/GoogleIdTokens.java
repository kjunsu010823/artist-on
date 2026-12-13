package com.musictycoon.account;

/** Checks a Google ID token from the client and returns the Google account id ("sub"). */
public interface GoogleIdTokens {
    /**
     * @throws com.musictycoon.common.error.ApiException 401 GOOGLE_TOKEN_INVALID for a bad token,
     *         503 GOOGLE_NOT_CONFIGURED when no client id is set
     */
    String verify(String idToken);
}
