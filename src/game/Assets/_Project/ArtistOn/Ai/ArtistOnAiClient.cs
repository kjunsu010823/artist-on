#if ARTIST_ON_AI || UNITY_EDITOR
using System;
using System.Collections;
using System.Text;
using MusicTycoon.Core.Net;
using UnityEngine;
using UnityEngine.Networking;

namespace MusicTycoon.ArtistOn.Ai
{
    /// <summary>
    /// POST /api/v1/ai/artiston/session, /chat and /feedback (docs/07-tech/ai-manager.md 15.2 AI-5). The install id is a random UUID
    /// kept on this device only; the server stores its hash. The token lasts 30 days and is renewed on 401.
    /// </summary>
    internal sealed class ArtistOnAiClient
    {
        const string InstallPref = "artiston.ai.install", TokenPref = "artiston.ai.token", ExpiresPref = "artiston.ai.expires";

        [Serializable] class SessionBody { public string installId; }
        [Serializable] class Session { public string token; public string expiresAt; public int dailyLimit; public int remaining; public string notice; }
        [Serializable] public class Action { public string label; public string target; }
        [Serializable] public class Answer { public string conversationId; public string answer; public string outcome; public Action action; public int remaining; public string traceId; }
        [Serializable] class Error { public string code; public string message; }

        public int Remaining { get; private set; } = -1;
        public string Notice { get; private set; } = "";
        string conversation = "";

        static string InstallId
        {
            get
            {
                string id = PlayerPrefs.GetString(InstallPref, "");
                if (id.Length == 36) return id;
                id = Guid.NewGuid().ToString();
                PlayerPrefs.SetString(InstallPref, id);
                PlayerPrefs.Save();
                return id;
            }
        }

        static Uri Url(string path) => new Uri(GameSession.Server, "api/v1/ai/artiston/" + path);

        public IEnumerator Ask(string message, string entry, string snapshot, Action<Answer, string> done)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                string token = PlayerPrefs.GetString(TokenPref, "");
                if (token.Length == 0 || Expired())
                {
                    string error = null;
                    yield return Connect(e => error = e);
                    if (error != null) { done(null, error); yield break; }
                    token = PlayerPrefs.GetString(TokenPref, "");
                }
                var body = new StringBuilder("{\"message\":").Append(Quote(message)).Append(",\"entry\":").Append(Quote(entry))
                    .Append(",\"conversationId\":").Append(Quote(conversation));
                if (!string.IsNullOrEmpty(snapshot)) body.Append(",\"snapshot\":").Append(snapshot);
                body.Append('}');
                using var request = Post(Url("chat"), body.ToString(), token);
                yield return request.SendWebRequest();
                if (request.responseCode == 401 && attempt == 0) { PlayerPrefs.DeleteKey(TokenPref); continue; }
                if (request.result != UnityWebRequest.Result.Success) { done(null, Message(request)); yield break; }
                var answer = JsonUtility.FromJson<Answer>(request.downloadHandler.text);
                conversation = answer.conversationId ?? "";
                Remaining = answer.remaining;
                done(answer, null);
                yield break;
            }
            done(null, "AI 매니저에 연결하지 못했어요.");
        }

        public void NewConversation() => conversation = "";

        /// <summary>Thumbs up (1) or down (-1) on one answer (P-15). Best effort: an expired token or no network drops it.</summary>
        public IEnumerator Feedback(string traceId, int score)
        {
            string token = PlayerPrefs.GetString(TokenPref, "");
            if (string.IsNullOrEmpty(traceId) || token.Length == 0 || (score != 1 && score != -1)) yield break;
            using var request = Post(Url("feedback"), "{\"traceId\":" + Quote(traceId) + ",\"score\":" + score + "}", token);
            yield return request.SendWebRequest();
        }

        IEnumerator Connect(Action<string> failed)
        {
            using var request = Post(Url("session"), JsonUtility.ToJson(new SessionBody { installId = InstallId }), null);
            yield return request.SendWebRequest();
            if (request.result != UnityWebRequest.Result.Success) { failed(Message(request)); yield break; }
            var s = JsonUtility.FromJson<Session>(request.downloadHandler.text);
            PlayerPrefs.SetString(TokenPref, s.token);
            PlayerPrefs.SetString(ExpiresPref, s.expiresAt ?? "");
            PlayerPrefs.Save();
            Remaining = s.remaining;
            Notice = s.notice ?? "";
        }

        static bool Expired() =>
            !DateTimeOffset.TryParse(PlayerPrefs.GetString(ExpiresPref, ""), out var at) || at <= DateTimeOffset.UtcNow.AddMinutes(5);

        static UnityWebRequest Post(Uri url, string json, string token)
        {
            var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = 30,
            };
            request.SetRequestHeader("Content-Type", "application/json");
            if (token != null) request.SetRequestHeader("Authorization", "Bearer " + token);
            return request;
        }

        static string Message(UnityWebRequest request)
        {
            try
            {
                var e = JsonUtility.FromJson<Error>(request.downloadHandler?.text ?? "");
                if (e != null && !string.IsNullOrEmpty(e.message)) return e.message;
            }
            catch (ArgumentException) { }
            return "AI 매니저에 연결하지 못했어요. 인터넷 연결을 확인해 주세요.";
        }

        static string Quote(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '"' || c == '\\') sb.Append('\\').Append(c);
                else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }
    }
}
#endif
