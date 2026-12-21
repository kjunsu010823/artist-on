using System;
using MusicTycoon.Features.Hub;
using UnityEngine;

namespace MusicTycoon.Core.Net
{
    /// <summary>
    /// The logged-in player. The access token lives only in memory; the guest key is kept on the device so the
    /// same guest can log in again (the server stores only its hash).
    /// </summary>
    public static class GameSession
    {
        private static readonly string GuestKeyPref = "musictycoon.guestKey" + QaProfileSuffix();
        private const string ServerPref = "musictycoon.server";
        private static readonly string GooglePref = "musictycoon.google" + QaProfileSuffix();

        /// <summary>
        /// Development builds started with <c>-qaProfile N</c> keep their own guest, so several Windows QA clients on one
        /// PC play as different players (qa-test-plan TW-05). Everything else, and every release build, uses one guest.
        /// </summary>
        private static string QaProfileSuffix()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-qaProfile");
            if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int profile) && profile is > 0 and < 100)
                return ".qa" + profile;
#endif
            return "";
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Development: the local API through `adb reverse tcp:8080 tcp:8080` on a USB phone.
        private const string FallbackServer = "http://127.0.0.1:8080/";
#else
        // Release builds need the deployed HTTPS address (set when deployment is decided).
        private const string FallbackServer = "https://api.musictycoon.invalid/";
#endif
        /// <summary>Resources name of the address a build was made for (-apiServer on the build command).</summary>
        public const string ServerAddressResource = "ServerAddress";

        public static Uri Server { get; private set; } = new(FallbackServer);
        public static string AccessToken { get; private set; }
        public static long UserId { get; private set; }
        public static bool HasAgency { get; private set; }
        /// <summary>Last visit before this login (ISO-8601), empty on the first one. Feeds the away summary.</summary>
        public static string PreviousLoginAt { get; private set; }
        public static bool IsLoggedIn => !string.IsNullOrEmpty(AccessToken);
        /// <summary>
        /// When the access token stops working, on this device's clock: the moment it arrived plus the token's own
        /// lifetime. Comparing the server's expiry with a device clock that runs ahead made every fresh token look
        /// expired and renewed it every check (QA-D-010).
        /// </summary>
        public static DateTimeOffset ExpiresAt { get; private set; }
        /// <summary>Logged in with the stored guest key, so the token can be renewed without asking the player.</summary>
        public static bool ViaGuestKey { get; private set; }
        /// <summary>Logged in with Google, so the token is renewed by a silent Google sign-in.</summary>
        public static bool ViaGoogle { get; private set; }
        /// <summary>This device last logged in with Google: start-up tries a silent Google sign-in first.</summary>
        public static bool RemembersGoogle => PlayerPrefs.GetInt(GooglePref, 0) == 1;
        /// <summary>Changes on every login and logout so late responses of an old session are dropped.</summary>
        public static int Version { get; private set; }

        public static event Action SignedIn;
        public static event Action SignedOut;

        public static string StoredGuestKey => PlayerPrefs.GetString(GuestKeyPref, "");

        /// <summary>HTTPS, or HTTP to this device itself. The Hub reads (HubReadClient) refuse anything else too.</summary>
        public static bool IsAllowedServer(string baseUrl) =>
            Uri.TryCreate(baseUrl?.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            && uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0;

        private static Uri SavedServer()
        {
            string saved = PlayerPrefs.GetString(ServerPref, "");
            if (IsAllowedServer(saved)) return new Uri(saved);
            var built = Resources.Load<TextAsset>(ServerAddressResource);
            return new Uri(built != null && IsAllowedServer(built.text) ? built.text.Trim() : FallbackServer);
        }

        /// <summary>Overrides the API address on this device (for example a test server). Empty restores the default.</summary>
        public static void SetServer(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl)) PlayerPrefs.DeleteKey(ServerPref);
            else PlayerPrefs.SetString(ServerPref, baseUrl.Trim().TrimEnd('/') + "/");
            PlayerPrefs.Save();
            Server = SavedServer();
        }

        internal static void Begin(AuthApi.SessionResponse session, bool viaGuestKey, bool viaGoogle = false)
        {
            Version++;
            ViaGuestKey = viaGuestKey;
            ViaGoogle = viaGoogle;
            if (viaGoogle) RememberGoogle();
            ExpiresAt = LocalExpiry(session);
            AccessToken = session.accessToken;
            UserId = session.userId;
            HasAgency = session.hasAgency;
            PreviousLoginAt = session.previousLoginAt ?? "";
            if (!string.IsNullOrEmpty(session.guestKey))
            {
                PlayerPrefs.SetString(GuestKeyPref, session.guestKey);
                PlayerPrefs.Save();
            }
            // Seyoung's Hub HUD reads with the same token.
            try { HubReadClient.BindSession(Server.AbsoluteUri, AccessToken); }
            catch (ArgumentException e) { Debug.LogWarning("Hub session not bound: " + e.Message); }
            SignedIn?.Invoke();
        }

        /// <summary>A fresh token for the same player (guest key renewal): no SignedIn, so no second summary.</summary>
        internal static void Renew(AuthApi.SessionResponse session)
        {
            Version++;
            AccessToken = session.accessToken;
            ExpiresAt = LocalExpiry(session);
            try { HubReadClient.BindSession(Server.AbsoluteUri, AccessToken); }
            catch (ArgumentException e) { Debug.LogWarning("Hub session not bound: " + e.Message); }
        }

        [Serializable] private sealed class TokenTimes { public long iat; public long exp; }

        /// <summary>
        /// Now (device clock) plus the token's lifetime. The lifetime is exp − iat from the token itself, both in
        /// server time, so a wrong device clock cancels out. Falls back to the server's expiresAt, then to 55 minutes.
        /// </summary>
        internal static DateTimeOffset LocalExpiry(AuthApi.SessionResponse session)
        {
            var now = DateTimeOffset.UtcNow;
            var lifetime = TokenLifetime(session.accessToken);
            if (lifetime > TimeSpan.Zero) return now + lifetime;
            return DateTimeOffset.TryParse(session.expiresAt, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var t) ? t : now.AddMinutes(55);
        }

        internal static TimeSpan TokenLifetime(string jwt)
        {
            try
            {
                var parts = jwt?.Split('.');
                if (parts == null || parts.Length != 3) return TimeSpan.Zero;
                string payload = parts[1].Replace('-', '+').Replace('_', '/');
                payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
                var times = JsonUtility.FromJson<TokenTimes>(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(payload)));
                long seconds = times.exp - times.iat;
                return times.iat > 0 && seconds > 0 && seconds <= 86400 * 30 ? TimeSpan.FromSeconds(seconds) : TimeSpan.Zero;
            }
            catch (Exception) { return TimeSpan.Zero; }
        }

        /// <summary>Linking to Google retires the guest key; the next login goes through Google.</summary>
        internal static void ForgetGuestKey()
        {
            ViaGuestKey = false;
            PlayerPrefs.DeleteKey(GuestKeyPref);
            PlayerPrefs.Save();
        }

        /// <summary>After a Google login or link: this session and later start-ups renew through Google.</summary>
        internal static void RememberGoogle()
        {
            ViaGoogle = true;
            PlayerPrefs.SetInt(GooglePref, 1);
            PlayerPrefs.Save();
        }

        /// <summary>The silent Google sign-in no longer works (account removed, access revoked): show the buttons.</summary>
        internal static void ForgetGoogle()
        {
            ViaGoogle = false;
            PlayerPrefs.DeleteKey(GooglePref);
            PlayerPrefs.Save();
        }

        internal static void MarkAgencyCreated() => HasAgency = true;

        public static void SignOut()
        {
            Version++;
            AccessToken = null;
            UserId = 0;
            HasAgency = false;
            ViaGuestKey = false;
            ViaGoogle = false;
            PreviousLoginAt = "";
            HubReadClient.ClearSession();
            SignedOut?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Server = SavedServer();
            AccessToken = null;
            UserId = 0;
            HasAgency = false;
            PreviousLoginAt = "";
            Version = 0;
            ViaGuestKey = false;
            ViaGoogle = false;
            SignedIn = null;
            SignedOut = null;
        }
    }
}
