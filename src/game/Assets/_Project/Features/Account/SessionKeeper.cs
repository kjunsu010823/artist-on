using System;
using System.Collections;
using MusicTycoon.Core.Net;
using UnityEngine;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Keeps the player logged in: renews the access token a few minutes before it expires, and once more when a call
    /// comes back 401. Guests renew with the stored guest key; Google players with a silent Google sign-in (the
    /// account already used with this app, no sheet). When neither works the login screen opens. Lives for the whole run.
    /// </summary>
    public sealed class SessionKeeper : MonoBehaviour
    {
        private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);
        private static SessionKeeper instance;
        private bool renewing;
        private float nextCheck;

#if !ARTIST_ON_LOCAL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
#endif
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("Session keeper");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SessionKeeper>();
        }

        private static bool CanRenew =>
            (GameSession.ViaGuestKey && !string.IsNullOrEmpty(GameSession.StoredGuestKey))
            || (GameSession.ViaGoogle && GoogleSignIn.SilentProvider != null);

        /// <summary>Called on a 401: renew without asking when possible, otherwise show the login screen.</summary>
        public static void RenewOrLogin()
        {
            if (instance != null && CanRenew)
                instance.Renew(failToLogin: true);
            else
            {
                GameSession.SignOut();
                LoginOverlay.Open();
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + 10;
            if (GameSession.IsLoggedIn && CanRenew && !renewing
                && GameSession.ExpiresAt - DateTimeOffset.UtcNow < RenewBefore)
                Renew(failToLogin: false);
        }

        private void Renew(bool failToLogin)
        {
            if (renewing) return;
            renewing = true;
            int version = GameSession.Version;
            if (GameSession.ViaGuestKey)
            {
                StartCoroutine(AuthApi.LoginGuest(GameSession.StoredGuestKey, Renewed, error => Refused(error, failToLogin)));
                return;
            }
            GoogleSignIn.RequestIdTokenSilently(
                token => StartCoroutine(GoogleLogin(token, version, failToLogin)),
                _ =>
                {
                    // No silent account any more (removed or access revoked): the player picks one again.
                    renewing = false;
                    GameSession.ForgetGoogle();
                    if (failToLogin || GameSession.ExpiresAt <= DateTimeOffset.UtcNow) End();
                });
        }

        private IEnumerator GoogleLogin(string token, int version, bool failToLogin)
        {
            if (version != GameSession.Version) { renewing = false; yield break; }
            yield return AuthApi.LoginGoogle(token, Renewed, error => Refused(error, failToLogin));
        }

        private void Renewed(AuthApi.SessionResponse session)
        {
            renewing = false;
            GameSession.Renew(session);
        }

        // A network blip keeps the old token; a refused login (ban, suspension, unknown key) ends the session.
        private void Refused(ApiError error, bool failToLogin)
        {
            renewing = false;
            if (failToLogin || error.status == 401 || error.status == 403) End();
        }

        private static void End()
        {
            GameSession.SignOut();
            LoginOverlay.Open();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => instance = null;
    }
}
