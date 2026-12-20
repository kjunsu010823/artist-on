using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.AiManager
{
    /// <summary>SCR-030 AI manager (FR-021): /api/v1/ai. The server keeps the quota and the Claude key.</summary>
    public static class AiManagerApi
    {
        private const string Path = "api/v1/ai";
        // The server gives the AI service 25 seconds. Wait a little longer than that.
        internal const int ChatTimeoutSeconds = 30;
        internal const int MaxChars = 200;

        [Serializable] public sealed class Suggestions
        {
            public string[] questions;
            public int remaining, dailyLimit;
            public string notice;
        }

        [Serializable] public sealed class Link
        {
            public string label, target;
        }

        [Serializable] public sealed class Source
        {
            public string id, section;
        }

        [Serializable] public sealed class Answer
        {
            public string conversationId, answer, outcome, traceId;
            public Link action;
            public Source[] evidence;
            public int remaining;

            public bool Valid => !string.IsNullOrWhiteSpace(answer) && remaining >= 0;
            public bool HasAction => action != null && !string.IsNullOrEmpty(action.target) && !string.IsNullOrEmpty(action.label);
        }

        [Serializable] private sealed class ChatRequest
        {
            public string conversationId, message, entry;
        }

        [Serializable] private sealed class FeedbackRequest
        {
            public string traceId, reason;
            public int score;
        }

        [Serializable] public sealed class Empty {}

        public static IEnumerator GetSuggestions(Action<Suggestions> done, Action<ApiError> fail) =>
            ApiClient.Get(Path + "/suggestions", done, fail);

        public static IEnumerator Chat(string conversationId, string message, string entry, Action<Answer> done,
            Action<ApiError> fail) =>
            ApiClient.Post(Path + "/chat", new ChatRequest { conversationId = conversationId ?? "", message = message, entry = entry ?? "" },
                done, fail, ChatTimeoutSeconds);

        public static IEnumerator Feedback(string traceId, int score, Action<Empty> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/feedback", new FeedbackRequest { traceId = traceId, score = score, reason = "" }, done, fail);
    }
}
