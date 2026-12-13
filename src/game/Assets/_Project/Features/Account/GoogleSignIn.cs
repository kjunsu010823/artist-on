using System;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Where the Google ID token comes from. On Android, GoogleSignInAndroid sets the providers at start-up from the
    /// Credential Manager bridge; elsewhere (the editor) they stay empty and the Google buttons say "준비 중".
    /// The server checks the token itself (POST /api/v1/auth/google).
    /// </summary>
    public static class GoogleSignIn
    {
        /// <summary>Shows the account sheet; calls back with an ID token for our OAuth client, or a Korean message.</summary>
        public static Action<Action<string>, Action<string>> Provider;

        /// <summary>Same, without asking: only the Google account already used with this app (start-up, renewal).</summary>
        public static Action<Action<string>, Action<string>> SilentProvider;

        public static bool Available => Provider != null;

        public static void RequestIdToken(Action<string> ok, Action<string> fail)
        {
            if (Provider == null) fail?.Invoke("Google 로그인 연결을 준비하고 있어요.");
            else Provider(ok, fail);
        }

        public static void RequestIdTokenSilently(Action<string> ok, Action<string> fail)
        {
            if (SilentProvider == null) fail?.Invoke("Google 로그인 연결을 준비하고 있어요.");
            else SilentProvider(ok, fail);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Provider = null;
            SilentProvider = null;
        }
    }
}
