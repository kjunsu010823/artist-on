using System;
using System.Collections;

namespace MusicTycoon.Core.Net
{
    /// <summary>/api/v1/auth: guest start and return, Google login and guest-to-Google link.</summary>
    public static class AuthApi
    {
        [Serializable]
        public sealed class SessionResponse
        {
            public long userId;
            public string accessToken;
            public string expiresAt;
            public string guestKey;
            public string previousLoginAt;
            public bool hasAgency;
        }

        [Serializable] private sealed class GuestLogin { public string guestKey; }
        [Serializable] private sealed class GoogleLogin { public string idToken; }
        [Serializable] public sealed class Linked { public bool linked; }

        public static IEnumerator CreateGuest(Action<SessionResponse> ok, Action<ApiError> fail) =>
            ApiClient.PostAnonymous<SessionResponse>("api/v1/auth/guest", null, ok, fail);

        public static IEnumerator LoginGuest(string guestKey, Action<SessionResponse> ok, Action<ApiError> fail) =>
            ApiClient.PostAnonymous<SessionResponse>("api/v1/auth/guest/session", new GuestLogin { guestKey = guestKey }, ok, fail);

        public static IEnumerator LoginGoogle(string idToken, Action<SessionResponse> ok, Action<ApiError> fail) =>
            ApiClient.PostAnonymous<SessionResponse>("api/v1/auth/google", new GoogleLogin { idToken = idToken }, ok, fail);

        public static IEnumerator LinkGoogle(string idToken, Action<Linked> ok, Action<ApiError> fail) =>
            ApiClient.Post<Linked>("api/v1/auth/google/link", new GoogleLogin { idToken = idToken }, ok, fail);
    }
}
