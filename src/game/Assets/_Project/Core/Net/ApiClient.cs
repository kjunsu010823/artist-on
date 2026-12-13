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
            string token = withToken ? GameSession.AccessToken : null;
            using var request = new UnityWebRequest(new Uri(GameSession.Server, path.TrimStart('/')), method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = TimeoutSeconds,
                redirectLimit = 0
            };
            request.SetRequestHeader("Accept", "application/json");
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(JsonUtility.ToJson(body)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            if (!string.IsNullOrEmpty(token))
                request.SetRequestHeader("Authorization", "Bearer " + token);

            yield return request.SendWebRequest();
            if (version != GameSession.Version)
                yield break; // logged out or switched account meanwhile

            string text = request.downloadHandler?.text;
            if (request.result == UnityWebRequest.Result.ConnectionError || request.responseCode == 0)
            {
                fail?.Invoke(ApiError.Network());
                yield break;
            }
            if (request.responseCode < 200 || request.responseCode >= 300)
            {
                var error = Parse<ApiError>(text) ?? new ApiError();
                error.status = request.responseCode;
                // An expired token, or an account an operator restricted meanwhile: log in again (that shows why).
                if (!string.IsNullOrEmpty(token)
                    && (request.responseCode == 401 || (request.responseCode == 403 && error.code == "ACCOUNT_RESTRICTED")))
                    Unauthorized?.Invoke();
                if (string.IsNullOrEmpty(error.message))
                    error.message = request.responseCode == 401 ? "다시 로그인해 주세요." : "요청을 처리하지 못했습니다.";
                fail?.Invoke(error);
                yield break;
            }
            T data = string.IsNullOrWhiteSpace(text) ? new T() : Parse<T>(text);
            if (data == null) fail?.Invoke(new ApiError { code = "BAD_RESPONSE", message = "서버 응답을 확인할 수 없습니다." });
            else ok?.Invoke(data);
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
        private static void Reset() => Unauthorized = null;
    }
}
