using System.Collections.Generic;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using static MusicTycoon.Features.AiManager.AiManagerApi;

namespace MusicTycoon.Features.AiManager
{
    /// <summary>
    /// SCR-030. Questions about the rules and this agency, answered by the AI manager service through the game server.
    /// Answers are advice: the panel only links to the screen where the player acts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AiManagerScreen : MonoBehaviour
    {
        internal const string RouteId = "AiManager";

        internal sealed class Turn
        {
            public string question, answer, outcome, traceId;
            public Link action;
            public bool pending, failed;
            public int score;
        }

        /// <summary>Where the player opened the panel from (Hub, Production, Release). Sent with each question.</summary>
        private static string entry = "Hub";
        /// <summary>A question the entry point suggests. It only fills the input: the player still sends it.</summary>
        private static string seed;

        private readonly List<Turn> turns = new();
        private AiManagerView view;
        private Suggestions suggestions;
        private string conversationId;
        private string notice;
        private bool loading, sending;
        private int remaining = -1;

        public static bool Open(string from, string question = null)
        {
            entry = string.IsNullOrEmpty(from) ? "Hub" : from;
            seed = question;
            return UIRouter.Open(RouteId);
        }

        private void Awake() => view = new AiManagerView(transform, Ask, Rate, Go, Close);

        private void Close()
        {
            if (UIRouter.Current == gameObject) UIRouter.Close();
        }

        private void OnEnable()
        {
            AgencyHub.SetTitle("AI 매니저", Close);
            HubReadClient.SessionChanged += ResetSession;
            if (!string.IsNullOrEmpty(seed)) view.SetDraft(seed);
            seed = null;
            if (suggestions == null) ResetSession();
            else Redraw();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= ResetSession;
            StopAllCoroutines();
            // A question can finish on the server after the player leaves: the quota is already counted there.
            if (sending)
            {
                sending = false;
                turns.RemoveAll(t => t.pending);
            }
            loading = false;
        }

        private void ResetSession()
        {
            StopAllCoroutines();
            turns.Clear();
            conversationId = null;
            suggestions = null;
            remaining = -1;
            loading = sending = false;
            notice = null;
            LoadSuggestions();
        }

        private void LateUpdate() => view.Layout();

        private void Redraw() => view.Draw(turns, suggestions, remaining, notice, loading, sending);

        private void LoadSuggestions()
        {
            if (!GameSession.HasAgency || HubReadClient.IsPreviewSession)
            {
                notice = "로그인하면 매니저에게 물어볼 수 있어요.";
                Redraw();
                return;
            }
            loading = true;
            Redraw();
            StartCoroutine(GetSuggestions(data =>
            {
                loading = false;
                suggestions = data;
                remaining = data.remaining;
                notice = null;
                Redraw();
            }, error =>
            {
                loading = false;
                notice = Describe(error);
                Redraw();
            }));
        }

        private void Ask(string text)
        {
            string message = text?.Trim() ?? "";
            if (sending || loading || message.Length == 0) return;
            if (!GameSession.HasAgency || HubReadClient.IsPreviewSession) return;
            if (CodePoints(message) > MaxChars)
            {
                notice = $"질문은 {MaxChars}자까지 쓸 수 있어요.";
                Redraw();
                return;
            }
            if (remaining == 0)
            {
                notice = "오늘 질문을 모두 썼어요. 내일 다시 물어봐 주세요.";
                Redraw();
                return;
            }
            var turn = new Turn { question = message, pending = true };
            turns.Add(turn);
            sending = true;
            notice = null;
            view.ClearDraft();
            Redraw();
            StartCoroutine(Chat(conversationId, message, entry, data => Answered(turn, data), error => Failed(turn, error)));
        }

        private void Answered(Turn turn, Answer data)
        {
            sending = turn.pending = false;
            if (data == null || !data.Valid)
            {
                Failed(turn, new ApiError { code = "BAD_RESPONSE", message = "매니저 답을 확인할 수 없어요." });
                return;
            }
            if (!string.IsNullOrEmpty(data.conversationId)) conversationId = data.conversationId;
            turn.answer = data.answer;
            turn.outcome = data.outcome;
            turn.traceId = data.traceId;
            turn.action = data.HasAction ? data.action : null;
            remaining = data.remaining;
            Redraw();
        }

        private void Failed(Turn turn, ApiError error)
        {
            sending = turn.pending = false;
            turn.failed = true;
            turn.answer = Describe(error);
            if (error?.code == "AI_DAILY_LIMIT") remaining = 0;
            Redraw();
        }

        private static string Describe(ApiError error) => error?.code switch
        {
            "AI_DAILY_LIMIT" => "오늘 질문을 모두 썼어요. 내일 다시 물어봐 주세요.",
            "AI_UNAVAILABLE" => "지금은 매니저가 잠시 자리를 비웠어요. 잠시 뒤에 다시 물어봐 주세요.",
            "AI_MESSAGE_INVALID" => "질문은 1~200자로, 바르게 써 주세요.",
            "NETWORK" => "연결이 불안정해요. 다시 물어봐 주세요.",
            _ => string.IsNullOrEmpty(error?.message) ? "매니저에게 묻지 못했어요." : error.message
        };

        private void Rate(Turn turn, int score)
        {
            if (turn == null || turn.score != 0 || string.IsNullOrEmpty(turn.traceId) || score is not (1 or -1)) return;
            turn.score = score;
            Redraw();
            StartCoroutine(Feedback(turn.traceId, score, _ => { }, _ =>
            {
                turn.score = 0;
                Redraw();
            }));
        }

        private void Go(string target)
        {
            if (string.IsNullOrEmpty(target)) return;
            Close();
            UIRouter.Open(target);
        }

        private static int CodePoints(string text)
        {
            int count = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
                count++;
            }
            return count;
        }
    }
}
