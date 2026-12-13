using System;
using MusicTycoon.Core.Net;
using UnityEngine;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Keeps a guest logged in: renews the access token with the stored guest key a few minutes before it expires,
    /// and once more when a call comes back 401. Google sessions cannot renew silently, so those go back to the login
    /// screen. Lives for the whole run.
    /// </summary>
    public sealed class SessionKeeper : MonoBehaviour
    {
        private static readonly TimeSpan RenewBefore = TimeSpan.FromMinutes(5);
        private static SessionKeeper instance;
        private bool renewing;
        private float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (instance != null) return;
            var go = new GameObject("Session keeper");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<SessionKeeper>();
        }

        /// <summary>Called on a 401: renew silently for guests, otherwise show the login screen.</summary>
        public static void RenewOrLogin()
        {
            if (instance != null && GameSession.ViaGuestKey && !string.IsNullOrEmpty(GameSession.StoredGuestKey))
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
            if (GameSession.IsLoggedIn && GameSession.ViaGuestKey && !renewing
                && GameSession.ExpiresAt - DateTimeOffset.UtcNow < RenewBefore)
                Renew(failToLogin: false);
        }

        private void Renew(bool failToLogin)
        {
            if (renewing) return;
            renewing = true;
            StartCoroutine(AuthApi.LoginGuest(GameSession.StoredGuestKey, session =>
            {
                renewing = false;
                GameSession.Renew(session);
            }, error =>
            {
                renewing = false;
                // A network blip keeps the old token; a refused key (ban, suspension, unknown key) ends the session.
                if (failToLogin || error.status == 401 || error.status == 403)
                {
                    GameSession.SignOut();
                    LoginOverlay.Open();
                }
            }));
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => instance = null;
    }
}
