package com.yalduz.duello.google;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;

import java.util.concurrent.Executor;
import java.util.concurrent.Executors;

/** Telefondaki Google hesaplarını seçtiren yerel pencere; seçilen hesabın kimlik jetonunu Unity'ye verir. */
public final class GoogleSignIn {
    public interface Callback { void onResult(String idToken, String error); }

    private static final Executor EXEC = Executors.newSingleThreadExecutor();

    public static void signIn(final Activity activity, final String webClientId, final Callback cb) {
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try {
                    GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(webClientId).build();
                    GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
                    CredentialManager.create(activity).getCredentialAsync(activity, request, new CancellationSignal(), EXEC,
                        new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                            @Override public void onResult(GetCredentialResponse response) {
                                Credential c = response.getCredential();
                                if (c instanceof CustomCredential && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(c.getType())) {
                                    try { cb.onResult(GoogleIdTokenCredential.createFrom(c.getData()).getIdToken(), null); }
                                    catch (Exception e) { cb.onResult(null, "parse: " + e); }
                                } else cb.onResult(null, "beklenmeyen kimlik: " + c.getType());
                            }
                            @Override public void onError(GetCredentialException e) {
                                cb.onResult(null, e.getClass().getSimpleName() + ": " + e.getMessage());
                            }
                        });
                } catch (Throwable t) { cb.onResult(null, t.toString()); }
            }
        });
    }
}
