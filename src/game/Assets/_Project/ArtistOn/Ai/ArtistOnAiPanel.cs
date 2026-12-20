#if ARTIST_ON_AI
using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn.Ai
{
    /// <summary>
    /// The AI manager button and panel for ARTIST ON (AI build only). Its own canvas above the app, so nothing in the app's
    /// screens changes. Opens with the current screen as the entry and sends a fresh snapshot with every question.
    /// </summary>
    internal sealed class ArtistOnAiPanel : MonoBehaviour
    {
        const int MaxChars = 200;
        ArtistOnApp app;
        readonly ArtistOnAiClient client = new ArtistOnAiClient();
        RectTransform root, panel;
        Rect lastSafe;
        float lastScale;
        int lastWidth;
        bool lastManualZoom;
        InputField input;
        Text answer, remaining;
        Button open, send, go, up, down;
        Text goLabel, thanks;
        string target, trace;
        bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if (FindFirstObjectByType<ArtistOnAiPanel>() != null) return;
            var host = new GameObject("ARTIST ON AI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            DontDestroyOnLoad(host);
            host.AddComponent<ArtistOnAiPanel>();
        }

        void Start()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600; // above the app (500)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = .5f;
            root = Ui.Fill(Ui.Node(transform, "Root"));
            open = Ui.Button(root, "Open AI", ButtonKind.Primary, "AI", click: Toggle, width: 120, height: 120);
            var r = (RectTransform)open.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-32, 220);
            r.sizeDelta = new Vector2(120, 120);
            BuildPanel();
            panel.gameObject.SetActive(false);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!app) app = FindFirstObjectByType<ArtistOnApp>();
            bool allowed = app && app.AiButtonVisible;
            if (!allowed && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            // 같은 버튼으로 패널을 닫는다.
            if (open.gameObject.activeSelf != allowed) open.gameObject.SetActive(allowed);
            if (!allowed) return;
            // 가로 사옥에서는 오른쪽 바로가기 아래의 안전 영역에 맞춘다.
            var safe = Screen.safeArea;
            float scale = Mathf.Max(.01f, root.lossyScale.x);
            bool manualZoom=app.AiManualZoom;
            if (lastSafe == safe && lastWidth == Screen.width && Mathf.Approximately(lastScale, scale) && lastManualZoom==manualZoom) return;
            lastManualZoom=manualZoom;
            lastSafe = safe;
            lastScale = scale;
            lastWidth = Screen.width;
            float right = (Screen.width - safe.xMax) / scale + 32;
            float bottom = safe.yMin / scale + (manualZoom || Screen.width > Screen.height ? 24 : 220);
            ((RectTransform)open.transform).anchoredPosition = new Vector2(-right, bottom);
            float panelBottom = bottom + 140;
            panel.offsetMin = new Vector2(safe.xMin / scale + 24, panelBottom);
            panel.offsetMax = new Vector2(8 - right, Mathf.Min(panelBottom + 900, safe.yMax / scale - 20));
        }

        void BuildPanel()
        {
            panel = Ui.Card(root, "AI Panel", radius: 24);
            panel.anchorMin = new Vector2(0, 0);
            panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(.5f, 0);
            panel.offsetMin = new Vector2(24, 360);
            panel.offsetMax = new Vector2(-24, 360 + 900);
            panel.sizeDelta = new Vector2(-48, 900);
            Ui.Place(Ui.Label(panel, "AI 매니저", Theme.Heading, Theme.Ink, true).rectTransform, 32, 24, 600, 56);
            remaining = Ui.Label(panel, "", Theme.Caption, Theme.Muted, align: TextAnchor.MiddleRight);
            var rr = remaining.rectTransform;
            rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1, 1);
            rr.anchoredPosition = new Vector2(-32, -24);
            rr.sizeDelta = new Vector2(420, 56);
            answer = Ui.Label(panel, "게임 규칙이나 지금 상태를 물어보세요.\n예) 다음 발라드 해금하려면 뭐가 부족해?", Theme.Body, Theme.Ink,
                align: TextAnchor.UpperLeft);
            var ar = answer.rectTransform;
            ar.anchorMin = new Vector2(0, 0);
            ar.anchorMax = new Vector2(1, 1);
            ar.offsetMin = new Vector2(32, 260);
            ar.offsetMax = new Vector2(-32, -100);
            go = Ui.Button(panel, "Go", ButtonKind.Secondary, "", click: () => { if (target != null) { app?.AiOpen(target); Toggle(); } },
                height: 72);
            goLabel = go.GetComponentInChildren<Text>();
            Bottom((RectTransform)go.transform, 32, 170, 360, 72);
            go.gameObject.SetActive(false);
            up = Ui.Button(panel, "Good", ButtonKind.Secondary, "좋아요", click: () => Rate(1), height: 72);
            down = Ui.Button(panel, "Bad", ButtonKind.Secondary, "아쉬워요", click: () => Rate(-1), height: 72);
            Right((RectTransform)up.transform, 32 + 190 + 16, 170, 190, 72);
            Right((RectTransform)down.transform, 32, 170, 190, 72);
            thanks = Ui.Label(panel, "의견 고마워요", Theme.Caption, Theme.Muted, align: TextAnchor.MiddleRight);
            Right(thanks.rectTransform, 32, 170, 396, 72);
            ShowRating(false);
            var field = Ui.Shape(panel, "Input", null, Theme.Raised, Image.Type.Simple);
            field.raycastTarget = true;
            Bottom(field.rectTransform, 32, 40, -240, 100);
            input = field.gameObject.AddComponent<InputField>();
            input.characterLimit = MaxChars;
            input.lineType = InputField.LineType.SingleLine;
            var text = Ui.Label(field.transform, "", Theme.Body, Theme.Ink);
            Ui.Fill(text.rectTransform, 20, 8, 20, 8);
            var hint = Ui.Label(field.transform, "질문을 입력하세요", Theme.Body, Theme.Muted);
            Ui.Fill(hint.rectTransform, 20, 8, 20, 8);
            input.textComponent = text;
            input.placeholder = hint;
            send = Ui.Button(panel, "Send", ButtonKind.Primary, "보내기", click: Send, height: 100);
            var sr = (RectTransform)send.transform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1, 0);
            sr.anchoredPosition = new Vector2(-32, 40);
            sr.sizeDelta = new Vector2(190, 100);
        }

        static void Bottom(RectTransform r, float left, float bottom, float width, float height)
        {
            r.anchorMin = new Vector2(0, 0);
            r.anchorMax = width < 0 ? new Vector2(1, 0) : new Vector2(0, 0);
            r.pivot = new Vector2(0, 0);
            r.anchoredPosition = new Vector2(left, bottom);
            r.sizeDelta = width < 0 ? new Vector2(width - left, height) : new Vector2(width, height);
        }

        static void Right(RectTransform r, float right, float bottom, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-right, bottom);
            r.sizeDelta = new Vector2(width, height);
        }

        void ShowRating(bool open, bool rated = false)
        {
            up.gameObject.SetActive(open && !rated);
            down.gameObject.SetActive(open && !rated);
            thanks.gameObject.SetActive(rated);
        }

        void Rate(int score)
        {
            if (trace == null) return;
            StartCoroutine(client.Feedback(trace, score));
            trace = null;
            ShowRating(false, true);
        }

        void Toggle()
        {
            panel.gameObject.SetActive(!panel.gameObject.activeSelf);
            if (panel.gameObject.activeSelf) ShowRemaining();
        }

        void ShowRemaining() =>
            remaining.text = client.Remaining >= 0 ? $"오늘 남은 질문 {client.Remaining}개" : "";

        void Send()
        {
            string message = (input.text ?? "").Trim();
            if (busy || message.Length == 0) return;
            app ??= FindFirstObjectByType<ArtistOnApp>();
            var agency = app?.AiAgency;
            string snapshot = null;
            try
            {
                if (agency != null) snapshot = AiSnapshot.Build(agency, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            }
            catch (Exception e)
            {
                Debug.LogException(e); // a broken snapshot still lets rule questions through
            }
            busy = true;
            send.interactable = false;
            answer.text = "생각하는 중이에요…";
            go.gameObject.SetActive(false);
            ShowRating(false);
            StartCoroutine(client.Ask(message, app?.AiPage ?? "", snapshot, (reply, error) =>
            {
                busy = false;
                send.interactable = true;
                if (error != null) { answer.text = error; return; }
                input.text = "";
                answer.text = reply.answer;
                trace = reply.outcome == "answered" && !string.IsNullOrEmpty(reply.traceId) ? reply.traceId : null;
                ShowRating(trace != null);
                target = reply.action != null && !string.IsNullOrEmpty(reply.action.target) ? reply.action.target : null;
                if (target != null)
                {
                    goLabel.text = string.IsNullOrEmpty(reply.action.label) ? "바로 가기" : reply.action.label;
                    go.gameObject.SetActive(true);
                }
                ShowRemaining();
            }));
        }
    }
}
#endif
