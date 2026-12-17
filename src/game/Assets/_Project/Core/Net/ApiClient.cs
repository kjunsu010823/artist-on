using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace MusicTycoon.Core.Net
{
    /// <summary>Error body of every API: {"code", "message"}. message is Korean text the screen can show.</summary>
    [Serializable]
    public sealed class ApiError
    {
        public string code;
        public string message;
        [NonSerialized] public long status;

        public static ApiError Network() => new()
            { code = "NETWORK", message = "연결이 불안정합니다. 다시 시도해 주세요.", status = 0 };
    }

    /// <summary>
    /// JSON over HTTP for Junsu's features (account, production, songs, summary, settings).
    /// Coroutines: <c>yield return ApiClient.Get&lt;T&gt;(...)</c>. The bearer comes from <see cref="GameSession"/>.
    /// </summary>
    public static class ApiClient
    {
        private const int TimeoutSeconds = 8;

        /// <summary>Raised when the server answers 401 to a logged-in call: the token is gone or expired.</summary>
        public static event Action Unauthorized;

        /// <summary>Every finished call: method, path, status (0: no connection), milliseconds waited, error code.</summary>
        internal static event Action<string, string, long, double, string> Answered;

        /// <summary>Names the app and its version on every call, so the console can tell versions apart.</summary>
        private static string App =>
            (Application.platform switch
            {
                RuntimePlatform.Android => "android",
                RuntimePlatform.IPhonePlayer => "ios",
                _ => "editor"
            }) + "/" + Application.version;

        public static IEnumerator Get<T>(string path, Action<T> ok, Action<ApiError> fail) where T : class, new() =>
            Send("GET", path, null, ok, fail);

        public static IEnumerator Post<T>(string path, object body, Action<T> ok, Action<ApiError> fail)
            where T : class, new() => Send("POST", path, body, ok, fail);

        /// <summary>Login calls: never send the (maybe expired) bearer, or the server refuses before logging in.</summary>
        public static IEnumerator PostAnonymous<T>(string path, object body, Action<T> ok, Action<ApiError> fail)
            where T : class, new() => Send("POST", path, body, ok, fail, withToken: false);

        public static IEnumerator Put<T>(string path, object body, Action<T> ok, Action<ApiError> fail)
            where T : class, new() => Send("PUT", path, body, ok, fail);

        private static IEnumerator Send<T>(string method, string path, object body, Action<T> ok, Action<ApiError> fail,
            bool withToken = true) where T : class, new()
        {
            int version = GameSession.Version;
#if MUSIC_OFFLINE || UNITY_EDITOR
            if (GameSession.Offline)
            {
                // Let the calling screen finish mounting before delivering the local result.
                yield return null;
                if (version != GameSession.Version) yield break;
                T dataLocal = null;
                ApiError localError = null;
                try { dataLocal = OfflineGame.Call<T>(method, path, body); }
                catch (OfflineGame.GameError e)
                {
                    localError = new ApiError { code = e.Code, message = e.Message, status = 409 };
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    localError = new ApiError { code = "LOCAL_SAVE", message = "기기 저장 공간과 게임 기록을 확인해 주세요." };
                }
                if (localError == null) ok?.Invoke(dataLocal);
                else fail?.Invoke(localError);
                yield break;
            }
#endif
            string token = withToken ? GameSession.AccessToken : null;
            using var request = Request(method, path, body, token);
            double sentAt = Time.realtimeSinceStartupAsDouble;
            yield return request.SendWebRequest();
            double waited = (Time.realtimeSinceStartupAsDouble - sentAt) * 1000;
            if (version != GameSession.Version)
                yield break; // logged out or switched account meanwhile

            string text = request.downloadHandler?.text;
            if (request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0)
            {
                Answered?.Invoke(method, path, 0, waited, "NETWORK");
                fail?.Invoke(ApiError.Network());
                yield break;
            }
            if (request.responseCode < 200 || request.responseCode >= 300)
            {
                var error = Parse<ApiError>(text) ?? new ApiError();
                error.status = request.responseCode;
                Answered?.Invoke(method, path, error.status, waited, error.code);
                // An expired token, or an account an operator restricted meanwhile: log in again (that shows why).
                if (!string.IsNullOrEmpty(token)
                    && (request.responseCode == 401 || (request.responseCode == 403 && error.code == "ACCOUNT_RESTRICTED")))
                    Unauthorized?.Invoke();
                if (string.IsNullOrEmpty(error.message))
                    error.message = request.responseCode == 401 ? "다시 로그인해 주세요." : "요청을 처리하지 못했습니다.";
                fail?.Invoke(error);
                yield break;
            }
            Answered?.Invoke(method, path, request.responseCode, waited, "");
            T data = string.IsNullOrWhiteSpace(text) ? new T() : Parse<T>(text);
            if (data == null) fail?.Invoke(new ApiError { code = "BAD_RESPONSE", message = "서버 응답을 확인할 수 없습니다." });
            else ok?.Invoke(data);
        }

        /// <summary>
        /// For PlayTracker only: sends in the background and answers with the status. It never opens the login screen and
        /// does not count as a call of the game. 0 when there was no answer.
        /// </summary>
        internal static IEnumerator Report(string path, object body, Action<long> done)
        {
            if (GameSession.Offline) { done(0); yield break; }
            using var request = Request("POST", path, body, GameSession.AccessToken);
            yield return request.SendWebRequest();
            done(request.result == UnityWebRequest.Result.ConnectionError ? 0 : request.responseCode);
        }

        private static UnityWebRequest Request(string method, string path, object body, string token)
        {
            var request = new UnityWebRequest(new Uri(GameSession.Server, path.TrimStart('/')), method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
                redirectLimit = 0
            };
            request.SetRequestHeader("Accept", "application/json");
            request.SetRequestHeader("X-App", App);
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (!string.IsNullOrEmpty(token))
                request.SetRequestHeader("Authorization", "Bearer " + token);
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Unauthorized = null;
            Answered = null;
        }
    }
}
