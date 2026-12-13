using System;

namespace MusicTycoon.Features.Account
{
    /// <summary>
    /// Where the Google ID token comes from. The Android plugin (Credential Manager) is not in the project yet; when it
    /// is added it sets <see cref="Provider"/> at start-up and the login and settings buttons start working.
    /// The server checks the token itself (POST /api/v1/auth/google).
    /// </summary>
    public static class GoogleSignIn
    {
        /// <summary>Calls back with an ID token for our OAuth client, or with a Korean error message.</summary>
        public static Action<Action<string>, Action<string>> Provider;

        public static bool Available => Provider != null;

        public static void RequestIdToken(Action<string> ok, Action<string> fail)
        {
            if (Provider == null) fail?.Invoke("Google 로그인 연결을 준비하고 있어요.");
            else Provider(ok, fail);
        }

        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Provider = null;
    }
}
