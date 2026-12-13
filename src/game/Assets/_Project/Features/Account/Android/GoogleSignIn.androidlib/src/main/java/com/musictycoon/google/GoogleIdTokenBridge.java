package com.musictycoon.google;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetGoogleIdOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

import java.util.concurrent.Executor;
import java.util.concurrent.Executors;

/**
 * Called from Unity (GoogleSignInAndroid.cs). Shows the Google account sheet and hands back an ID token for our web
 * OAuth client; the game server verifies the token itself. Callbacks run on a background thread.
 */
public final class GoogleIdTokenBridge {
    public interface Callback {
        void onToken(String idToken);

        void onError(String message);
    }

    private static final Executor EXECUTOR = Executors.newSingleThreadExecutor();

    private GoogleIdTokenBridge() {
    }

    public static void request(final Activity activity, final String webClientId, final Callback callback) {
        GetGoogleIdOption option = new GetGoogleIdOption.Builder()
                .setServerClientId(webClientId)
                .setFilterByAuthorizedAccounts(false)
                .setAutoSelectEnabled(false)
                .build();
        GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
        CredentialManager.create(activity).getCredentialAsync(activity, request, new CancellationSignal(), EXECUTOR,
                new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override
                    public void onResult(GetCredentialResponse response) {
                        Credential credential = response.getCredential();
                        if (credential instanceof CustomCredential
                                && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
                            try {
                                callback.onToken(GoogleIdTokenCredential.createFrom(credential.getData()).getIdToken());
                            } catch (Exception e) {
                                callback.onError("Google 응답을 읽지 못했어요.");
                            }
                        } else {
                            callback.onError("Google 계정 정보를 받지 못했어요.");
                        }
                    }

                    @Override
                    public void onError(GetCredentialException e) {
                        if (e instanceof GetCredentialCancellationException) callback.onError("Google 로그인을 취소했어요.");
                        else if (e instanceof NoCredentialException) callback.onError("기기에 Google 계정이 없어요. 설정에서 계정을 추가해 주세요.");
                        else callback.onError("Google 로그인에 실패했어요. (" + e.getType() + ")");
                    }
                });
    }
}
