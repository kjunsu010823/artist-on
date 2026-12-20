using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.AiManager.AiManagerApi;

namespace MusicTycoon.Features.AiManager
{
    /// <summary>
    /// Bottom sheet with the conversation, starter questions and one input row. The input row survives redraws, so a
    /// half-typed question is never lost when an answer arrives.
    /// </summary>
    internal sealed class AiManagerView
    {
        private const float Header = 96, InputHeight = 72;
        private readonly RectTransform layer, page;
        private readonly Action<string> ask;
        private readonly Action<AiManagerScreen.Turn, int> rate;
        private readonly Action<string> go;
        private readonly UnityAction close;
        private IReadOnlyList<AiManagerScreen.Turn> turns = Array.Empty<AiManagerScreen.Turn>();
        private Suggestions suggestions;
        private int remaining = -1;
        private string notice, draft = "";
        private bool loading, sending, dirty = true, follow;
        private Vector2 lastSize;
        private RectTransform panel, body;
        private InputField field;
        private Button send;
        private ScrollRect scroll;
        private float width, height;

        internal AiManagerView(Transform root, Action<string> ask, Action<AiManagerScreen.Turn, int> rate, Action<string> go,
            UnityAction close)
        {
            this.ask = ask;
            this.rate = rate;
            this.go = go;
            this.close = close;
            layer = Ui.Fill(Ui.Node(root, "AI layer"));
            var canvas = Ui.Isolate(layer).GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = canvas.rootCanvas.sortingOrder + 1;
            layer.gameObject.AddComponent<GraphicRaycaster>();
            var outside = Ui.Touch(Ui.Fill(Ui.Node(layer, "AI dim")), close);
            outside.image.color = Theme.Alpha(Theme.Bg, .77f);
            page = Ui.Fill(Ui.Node(layer, "AI page"));
            page.gameObject.AddComponent<SafePage>();
        }

        internal void Draw(IReadOnlyList<AiManagerScreen.Turn> turns, Suggestions suggestions, int remaining, string notice,
            bool loading, bool sending)
        {
            follow |= turns.Count != this.turns.Count || sending != this.sending;
            this.turns = turns;
            this.suggestions = suggestions;
            this.remaining = remaining;
            this.notice = notice;
            this.loading = loading;
            this.sending = sending;
            dirty = true;
        }

        internal void ClearDraft() => SetDraft("");

        internal void SetDraft(string text)
        {
            draft = text ?? "";
            if (field != null) field.SetTextWithoutNotify(draft);
        }

        internal void Layout()
        {
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (size != lastSize)
            {
                lastSize = size;
                Chrome(size);
                dirty = true;
            }
            if (!dirty) return;
            dirty = false;
            Body();
        }

        // Panel, title, close button and the input row: rebuilt only when the screen size changes.
        private void Chrome(Vector2 size)
        {
            if (Application.isPlaying) ScreenKit.Clear(page);
            else while (page.childCount > 0) UnityEngine.Object.DestroyImmediate(page.GetChild(0).gameObject);
            bool wide = size.x > size.y;
            width = wide ? Mathf.Min(680, size.x) : size.x;
            height = wide ? size.y : size.y - Mathf.Min(120, size.y * .14f);
            panel = Ui.Place(Ui.Card(page, "AI manager", radius: 26), size.x - width, size.y - height, width, height);
            panel.Find("Face").GetComponent<Image>().raycastTarget = true;
            Ui.Icon(panel, "mic", 32, Theme.Amber, 23, 36);
            Ui.Line(panel, "AI 매니저", Theme.Heading, Theme.Ink, 67, 16, width - 180, 72, true);
            var dismiss = Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close", click: close, width: 64, height: 64);
            dismiss.image.raycastPadding = new Vector4(-9, -9, -9, -9);
            Ui.Place(dismiss, width - 88, 21, 64, 64);

            float y = height - InputHeight - 21;
            var box = Ui.Place(Ui.Node(panel, "Question"), 23, y, width - 46 - 84, InputHeight);
            field = Field(box);
            field.SetTextWithoutNotify(draft);
            field.onValueChanged.AddListener(text => draft = text);
            field.onSubmit.AddListener(text => ask(text));
            send = Ui.Button(panel, "보내기", ButtonKind.Primary, null, "send", click: () => ask(field.text), width: 72,
                height: InputHeight);
            Ui.Place(send, width - 23 - 72, y, 72, InputHeight);
            body = Ui.Place(Ui.Node(panel, "AI body"), 0, Header, width, y - Header - 12);
        }

        private static InputField Field(RectTransform box)
        {
            var face = box.gameObject.AddComponent<Image>();
            face.sprite = Shapes.Fill(14);
            face.type = Image.Type.Sliced;
            face.color = Theme.Bg;
            Ui.Fill(Ui.Shape(box, "Line", Shapes.Ring(14, 1.5f), Theme.LineStrong).rectTransform);
            Text Inner(string name, string copy, Color color)
            {
                var text = Ui.Label(box, copy, Theme.Body, color);
                text.name = name;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Fill(text.rectTransform, 20, 4, 20, 4);
                return text;
            }
            var field = box.gameObject.AddComponent<InputField>();
            field.transition = Selectable.Transition.None;
            field.placeholder = Inner("Placeholder", "매니저에게 물어보세요", Theme.Disabled);
            field.textComponent = Inner("Text", "", Theme.Ink);
            field.characterLimit = MaxChars;
            field.lineType = InputField.LineType.SingleLine;
            field.targetGraphic = face;
            field.customCaretColor = true;
            field.caretColor = Theme.Amber;
            field.caretWidth = 3;
            field.selectionColor = Theme.Alpha(Theme.Amber, .35f);
            return field;
        }

        // Status line, starter questions or the conversation: rebuilt whenever the screen hands over new state.
        private void Body()
        {
            float offset = scroll != null ? scroll.content.anchoredPosition.y : 0;
            ScreenKit.Clear(body);
            scroll = null;
            bool ready = !loading && !sending && suggestions != null && remaining != 0;
            field.interactable = ready;
            send.interactable = ready;

            float w = width - 46, h = body.rect.height, y = 0;
            string status = notice ?? (loading ? "매니저를 부르고 있어요." :
                remaining >= 0 && suggestions != null ? $"오늘 {remaining}번 더 물어볼 수 있어요 · 하루 {suggestions.dailyLimit}번" : null);
            if (!string.IsNullOrEmpty(status))
            {
                var line = Ui.Label(body, status, Theme.Caption, notice != null ? Theme.Coral : Theme.Muted);
                line.name = "AI status";
                y += PlaceText(line, 23, 0, w, 32) + 8;
            }

            var viewport = Ui.Place(Ui.Node(body, "AI list"), 23, y, w, h - y);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = scroll.content = Ui.Node(viewport, "Turns");

            float cursor = turns.Count == 0 ? Intro(content, w) : 0;
            foreach (var turn in turns) cursor += TurnRow(content, turn, w, cursor) + 16;
            float total = Mathf.Max(h - y, cursor);
            float max = total - (h - y);
            Ui.Place(content, 0, -(follow ? max : Mathf.Clamp(offset, 0, max)), w, total);
            follow = false;
        }

        private float Intro(Transform parent, float w)
        {
            float y = 0;
            var hello = Ui.Label(parent, "게임 규칙이나 지금 우리 회사 상황을 물어보세요. 답은 조언이고, 실제 행동은 해당 화면에서 해요.",
                Theme.Body, Theme.Ink);
            y += PlaceText(hello, 0, y, w, 36) + 16;
            if (suggestions?.questions != null && suggestions.questions.Length > 0)
            {
                Ui.Line(parent, "이렇게 물어볼 수 있어요", Theme.Caption, Theme.Muted, 0, y, w, 30, true);
                y += 38;
                foreach (var question in suggestions.questions)
                {
                    if (string.IsNullOrWhiteSpace(question)) continue;
                    var card = Ui.Card(parent, "Suggestion");
                    var label = Ui.Label(card, question, Theme.Body, Theme.Ink);
                    float lh = PlaceText(label, 20, 14, w - 40, 36);
                    Ui.Place(card, 0, y, w, lh + 28);
                    var button = Ui.Touch(card, () => ask(question));
                    button.interactable = !loading && !sending && remaining != 0;
                    y += lh + 28 + 10;
                }
                y += 6;
            }
            if (!string.IsNullOrEmpty(suggestions?.notice))
            {
                var note = Ui.Label(parent, suggestions.notice, Theme.Caption, Theme.Muted);
                y += PlaceText(note, 0, y, w, 30) + 16;
            }
            return y;
        }

        private float TurnRow(Transform parent, AiManagerScreen.Turn turn, float w, float y)
        {
            float start = y;
            // The player's question, right aligned.
            float qw = Mathf.Min(w * .82f, w - 40);
            var question = Ui.Label(parent, turn.question, Theme.Body, Theme.AmberInk);
            question.name = "Question text";
            float qh = Mathf.Max(36, Mathf.Ceil(Measure(question, qw - 40)));
            float bubble = Mathf.Min(qw, Mathf.Ceil(question.preferredWidth) + 41);
            var qcard = Ui.Place(Ui.Shape(parent, "Question", Shapes.Fill(18), Theme.Amber), w - bubble, y, bubble, qh + 28);
            question.transform.SetParent(qcard, false);
            Ui.Place(question, 20, 14, bubble - 40, qh);
            y += qh + 28 + 10;

            // The answer, left aligned. A failed question explains why instead.
            var card = Ui.Card(parent, turn.failed ? "Failed answer" : "Answer");
            string copy = turn.pending ? "매니저가 답을 찾고 있어요…" : turn.answer ?? "";
            var answer = Ui.Label(card, copy, Theme.Body, turn.pending ? Theme.Muted : turn.failed ? Theme.Coral : Theme.Ink);
            answer.name = "Answer text";
            float inner = w - 40;
            float ah = PlaceText(answer, 20, 16, inner, 36);
            float ch = ah + 32;
            if (!turn.pending && !turn.failed)
            {
                if (turn.action != null)
                {
                    var link = Ui.Button(card, "바로 가기", ButtonKind.Secondary, turn.action.label, "pointer",
                        click: () => go(turn.action.target));
                    Ui.Place(link, 20, ch, inner, 64);
                    ch += 64 + 12;
                }
                if (!string.IsNullOrEmpty(turn.traceId)) ch += Rating(card, turn, inner, ch) + 4;
            }
            Ui.Place(card, 0, y, w, ch);
            y += ch;
            return y - start;
        }

        private float Rating(Transform card, AiManagerScreen.Turn turn, float inner, float y)
        {
            if (turn.score != 0)
            {
                Ui.Line(card, turn.score > 0 ? "도움이 됐다고 알려 주셨어요." : "아쉬웠다고 알려 주셨어요. 더 나아질게요.",
                    Theme.Caption, Theme.Muted, 20, y, inner, 44);
                return 48;
            }
            Ui.Line(card, "이 답이 도움이 됐나요?", Theme.Caption, Theme.Muted, 20, y, inner - 260, 56);
            var good = Ui.Button(card, "도움됐어요", ButtonKind.Quiet, "좋아요", "check", click: () => rate(turn, 1), width: 124,
                height: 56);
            Ui.Place(good, 20 + inner - 256, y, 124, 56);
            var bad = Ui.Button(card, "아쉬워요", ButtonKind.Quiet, "아쉬워요", "close", click: () => rate(turn, -1), width: 124,
                height: 56);
            Ui.Place(bad, 20 + inner - 124, y, 124, 56);
            return 60;
        }

        private static float Measure(Text label, float width)
        {
            var settings = label.GetGenerationSettings(new Vector2(width, 0));
            return label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) / label.pixelsPerUnit;
        }

        private static float PlaceText(Text label, float x, float y, float width, float minHeight)
        {
            Ui.Place(label, x, y, width, minHeight);
            float h = Mathf.Max(minHeight, Mathf.Ceil(label.preferredHeight));
            label.rectTransform.sizeDelta = new Vector2(width, h);
            return h;
        }
    }
}
