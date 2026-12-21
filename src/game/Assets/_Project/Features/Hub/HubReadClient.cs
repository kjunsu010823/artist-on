using System;
using System.Collections;
using MusicTycoon.Core.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace MusicTycoon.Features.Hub
{
    [Serializable] public sealed class HubRecruitCandidate
    {
        public long id;
        public string name;
        public long cost;
        public int requiredLevel;
    }

    [Serializable] public sealed class HubProductionGenre
    {
        public long id;
        public string name;
        public string[] sessions;
    }

    public static class HubReadClient
    {
        [Serializable] private sealed class Candidates { public HubRecruitCandidate[] items; }
        [Serializable] private sealed class Genres { public HubProductionGenre[] items; }
        [Serializable] private sealed class Hud
        {
            public long balance = -1;
            public long unclaimedMail = -1;
            public long notifications = -1;
            public string agencyName;
            public int agencyLevel;
            // FromJsonOverwrite preserves these sentinels. Zero is valid for a new agency.
            public int agencyExp = -1;
            public int levelStartExp = -1;
            public int nextLevelExp;
            public int artistCount = -1;
            public int artistCapacity;
            public HubActivity[] activities;
            public HubGoal goal;

            // The server omits nextLevelExp at the top level and goal during the first guide.
            internal HubHudSnapshot Snapshot() => new(balance, unclaimedMail, notifications,
                agencyName, agencyLevel, agencyExp, levelStartExp, nextLevelExp > 0 ? nextLevelExp : null,
                artistCount, artistCapacity, activities, goal);
        }

        private static Uri server;
        private static string bearer;
        private static int sessionVersion;
        public static bool HasSession => server != null;
        public static bool IsPreviewSession { get; private set; }
        public static event Action SessionChanged;

        // Called by the account owner on login or token renewal. Never persist the bearer in Unity.
        public static void BindSession(string baseUrl, string accessToken)
        {
            bool secure = Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            // Development only: the local API server over `adb reverse` (http://127.0.0.1:8080). Added by Junsu.
            secure |= uri != null && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
#endif
            if (!secure || uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw new ArgumentException("An HTTPS API base URL is required.", nameof(baseUrl));
            if (!ValidToken(accessToken)) throw new ArgumentException("An access token is required.", nameof(accessToken));
            ReplaceSession(new Uri(uri.AbsoluteUri.TrimEnd('/') + "/"), accessToken, false);
        }

        public static void ClearSession()
        {
            ReplaceSession(null, null, false);
        }

        private static bool ValidToken(string value) => !string.IsNullOrWhiteSpace(value)
            && value.IndexOf('\r') < 0 && value.IndexOf('\n') < 0;

        private static void ReplaceSession(Uri endpoint, string token, bool preview)
        {
            sessionVersion++;
            server = endpoint;
            bearer = token;
            IsPreviewSession = preview;
            HubHudState.Set(null);
            SessionChanged?.Invoke();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        [Serializable] private sealed class PreviewLogin { public string accessToken; }
        private static readonly Uri PreviewServer = new("http://127.0.0.1:18786/");
        internal static void BeginPreview()
        {
            if (!GameSession.IsLoggedIn) ReplaceSession(null, null, true);
        }

        internal static IEnumerator ConnectPreview()
        {
            if (!IsPreviewSession || HasSession) yield break;
            int version = sessionVersion;
            using var request = Request(new Uri(PreviewServer, "dev/session"));
            yield return request.SendWebRequest();
            if (version != sessionVersion || request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
                yield break;
            var login = Parse<PreviewLogin>(request.downloadHandler.text);
            if (ValidToken(login?.accessToken)) ReplaceSession(PreviewServer, login.accessToken, true);
        }
#endif

        internal static IEnumerator GetHud(Action<HubHudSnapshot> success, Action<string> failure) =>
            GetHud(success, (ApiError error) => failure(error.message));

        // The error keeps its code so the HUD can tell maintenance (MAINTENANCE, operator text with the end time)
        // from a lost connection (QA-D-008).
        internal static IEnumerator GetHud(Action<HubHudSnapshot> success, Action<ApiError> failure) =>
            Get("hud", (Hud data) =>
            {
                if (data.balance < 0 || data.unclaimedMail < 0 || data.notifications < 0)
                    failure(Invalid());
                else
                    success(data.Snapshot());
            }, failure);

        public static IEnumerator GetRecruitCandidates(Action<HubRecruitCandidate[]> success, Action<string> failure) =>
            Get("recruit-candidates", (Candidates data) =>
            {
                if (data.items == null || Array.Exists(data.items, c => c == null || c.id <= 0 ||
                        string.IsNullOrWhiteSpace(c.name) || c.cost < 0 || c.requiredLevel < 1))
                    failure(InvalidResponse);
                else success(data.items);
            }, (ApiError error) => failure(error.message));

        public static IEnumerator GetProductionGenres(Action<HubProductionGenre[]> success, Action<string> failure) =>
            Get("production-genres", (Genres data) =>
            {
                if (data.items == null || Array.Exists(data.items, g => g == null || g.id <= 0 ||
                        string.IsNullOrWhiteSpace(g.name) || g.sessions == null || Array.Exists(g.sessions, string.IsNullOrWhiteSpace)))
                    failure(InvalidResponse);
                else success(data.items);
            }, (ApiError error) => failure(error.message));

        private const string InvalidResponse = "서버 응답을 확인할 수 없습니다.";
        private static ApiError Invalid() => new() { code = "INVALID_RESPONSE", message = InvalidResponse };
        private static ApiError Failed(string message, long status) => new() { code = "NETWORK", message = message, status = status };

        private static UnityWebRequest Request(Uri uri)
        {
            var request = UnityWebRequest.Get(uri);
            request.timeout = 6;
            request.redirectLimit = 0;
            request.SetRequestHeader("Accept", "application/json");
            return request;
        }

        private static T Parse<T>(string json) where T : class, new()
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                var data = new T();
                JsonUtility.FromJsonOverwrite(json, data);
                return data;
            }
            catch (ArgumentException) { return null; }
        }

        private static IEnumerator Get<T>(string path, Action<T> success, Action<ApiError> failure) where T : class, new()
        {
            if (!HasSession)
            {
                failure(Failed("로그인 연결을 기다리고 있습니다.", 0));
                yield break;
            }
            int version = sessionVersion;
            // Share renewal and account restrictions with all other authenticated screens.
            if (!IsPreviewSession && GameSession.IsLoggedIn)
            {
                yield return ApiClient.Get<T>("api/v1/hub/" + path,
                    value => { if (version == sessionVersion) success(value); },
                    error => { if (version == sessionVersion) failure(error); });
                yield break;
            }
            using var request = Request(new Uri(server, "api/v1/hub/" + path));
            request.SetRequestHeader("Authorization", "Bearer " + bearer);
            yield return request.SendWebRequest();
            if (version != sessionVersion) yield break;
            if (request.responseCode == 401)
            {
                ReplaceSession(null, null, IsPreviewSession);
                yield break;
            }
            if (request.result != UnityWebRequest.Result.Success || request.responseCode != 200)
            {
                failure(Failed("서버에 연결할 수 없습니다. 잠시 후 다시 시도해 주세요.", request.responseCode));
                yield break;
            }
            T data = Parse<T>(request.downloadHandler.text);
            if (data == null) failure(Invalid());
            else success(data);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            server = null;
            bearer = null;
            sessionVersion = 0;
            IsPreviewSession = false;
            SessionChanged = null;
        }
    }
}
