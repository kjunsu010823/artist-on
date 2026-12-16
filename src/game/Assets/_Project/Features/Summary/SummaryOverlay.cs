using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.Telemetry;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Summary
{
    /// <summary>
    /// The away summary (FR-019, SCR-027): what finished since the last visit, one row each with its shortcut, what
    /// is still running, and [모두 확인] to close. The server counts from the previous login time, so the same news is
    /// not shown twice. Nothing new means nothing is shown.
    /// </summary>
    public sealed class SummaryOverlay : MonoBehaviour
    {
        [Serializable]
        public sealed class Item
        {
            public string kind;
            public string label;
            public string detail;
            public long count;
            public string linkTarget;
            public string action;
        }

        [Serializable]
        public sealed class Data
        {
            public bool show;
            public string since;
            public long awayMinutes;
            public Item[] items;
            public string inProgress;
        }

        private const float Gap = 6;
        // On a wide phone four and a half rows fit: the cut row shows that the list goes on. A tall one wraps details.
        private float RowHeight => size.y > size.x ? 98 : 80;
        private Data data;
        private AgencyHub hub;
        private KitSheet sheet;
        private Vector2 size;

        public static IEnumerator ShowIfAny(string since)
        {
            string query = string.IsNullOrEmpty(since) ? "" : "?since=" + Uri.EscapeDataString(since);
            Data data = null;
            yield return ApiClient.Get<Data>("api/v1/summary" + query, d => data = d, _ => { });
            var hub = FindAnyObjectByType<AgencyHub>();
            if (data == null || !data.show || hub == null) yield break;
            var overlay = new GameObject("Away summary owner").AddComponent<SummaryOverlay>();
            PlayTracker.Cover("Summary", overlay.gameObject);
            (overlay.data, overlay.hub) = (data, hub);
            overlay.Draw(true);
        }

        private void OnEnable() => GameSession.SignedOut += Close;
        private void OnDisable() => GameSession.SignedOut -= Close;

        private void Update()
        {
            if (Canvas() != size) Draw(false);
            sheet.Tick();
        }

        private Vector2 Canvas() => ((RectTransform)hub.transform).rect.size;

        private void Draw(bool animate)
        {
            size = Canvas();
            sheet?.Close();
            var items = data.items ?? Array.Empty<Item>();
            bool running = !string.IsNullOrEmpty(data.inProgress);
            const float top = 112;
            float bottom = 104 + (running ? 38 : 0), list = items.Length * (RowHeight + Gap) - Gap;
            float height = Mathf.Min(top + list + 16 + bottom, size.y > size.x ? size.y * .86f : size.y - 32);
            sheet = new KitSheet("Away summary", hub, 704, height, true, Close, animate, 800);
            var panel = sheet.Panel;
            float w = sheet.Width - 56;

            Ui.Place(Ui.Shape(panel, "Icon face", Shapes.Circle, Theme.Alpha(Theme.Amber, .16f), Image.Type.Simple), 28, 26, 64, 64);
            Ui.Icon(panel, "clock", 34, Theme.Amber, 43, 41);
            Ui.Line(panel, "다녀오셨어요?", Theme.Heading, Theme.Ink, 108, 20, w - 80, 42, true);
            Ui.Line(panel, data.awayMinutes > 0 ? Away(data.awayMinutes) + " 동안 이런 일이 있었어요" : "새 소식이 있어요",
                Theme.Caption, Theme.Muted, 108, 62, w - 80, 30);

            // A long list scrolls. The button under it always stays in view.
            var viewport = Ui.Place(Ui.Node(panel, "Viewport"), 28, top, w, sheet.Height - top - 16 - bottom);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var content = Ui.Place(Ui.Node(viewport, "Content"), 0, 0, w, list);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            (scroll.viewport, scroll.content, scroll.horizontal) = (viewport, content, false);
            scroll.movementType = ScrollRect.MovementType.Clamped;
            for (int i = 0; i < items.Length; i++) Row(content, items[i], i * (RowHeight + Gap), w);

            float y = sheet.Height - bottom;
            if (running) Ui.Line(panel, data.inProgress, Theme.Caption, Theme.Muted, 28, y - 2, w, 30, false, TextAnchor.MiddleCenter);
            Ui.Place(Ui.Button(panel, "모두 확인", ButtonKind.Primary, "모두 확인", "check", null, Close),
                28, sheet.Height - 100, w, Theme.ButtonHeight);
        }

        private void Row(Transform list, Item item, float y, float w)
        {
            var row = Ui.Place(Ui.Node(list, "News " + item.label), 0, y, w, RowHeight);
            Ui.Fill(Ui.Shape(row, "Face", Shapes.Fill(14), Theme.Alpha(Theme.Bg, .7f)).rectTransform);
            var (icon, button) = item.linkTarget switch
            {
                "Production" => ("mic", "녹음실"), "Training" => ("train", "연습실"), "Gig" => ("briefcase", "일감"),
                "Auction" => ("gavel", "경매"), "Mail" => ("mail", "받기"), "Artist" => ("award", "명단"), _ => ("bell", "알림함")
            };
            // The server only says 보기 for most news. Naming the place tells where the button leads.
            if (!string.IsNullOrEmpty(item.action) && item.action != "보기") button = item.action;
            Ui.Place(Ui.Shape(row, "Icon face", Shapes.Fill(12), Theme.Raised), 14, (RowHeight - 56) / 2, 56, 56);
            Ui.Icon(row, icon, 30, Theme.Teal, 27, (RowHeight - 30) / 2);
            Ui.Line(row, item.label, Theme.Body, Theme.Ink, 86, size.y > size.x ? 8 : 3, w - 226, 30, true);
            var detail = Ui.Line(row, item.detail, Theme.Caption, Theme.Muted, 86, size.y > size.x ? 40 : 32, w - 226, 46);
            detail.lineSpacing = .9f;
            string target = item.linkTarget;
            var go = Ui.Button(row, button, ButtonKind.Secondary, button, null, null, () =>
            {
                Close();
                UIRouter.Open(target);
            });
            go.GetComponentInChildren<Text>().fontSize = Theme.Caption;
            Ui.Place(go, w - 126, (RowHeight - 60) / 2, 112, 60);
        }

        private static string Away(long minutes) => minutes >= 1440 ? $"{minutes / 1440}일 {minutes % 1440 / 60}시간"
            : minutes >= 60 ? $"{minutes / 60}시간 {minutes % 60}분" : $"{minutes}분";

        private void Close()
        {
            sheet.Close();
            Destroy(gameObject);
        }
    }
}
