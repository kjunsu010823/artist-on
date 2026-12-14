using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Summary
{
    /// <summary>
    /// The away summary (FR-019, SCR-027): what finished since the last visit, one line each with its shortcut, what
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

        public static IEnumerator ShowIfAny(string since)
        {
            string query = string.IsNullOrEmpty(since) ? "" : "?since=" + Uri.EscapeDataString(since);
            Data data = null;
            yield return ApiClient.Get<Data>("api/v1/summary" + query, d => data = d, _ => { });
            if (data == null || !data.show) yield break;
            var root = ScreenKit.OverlayCanvas("Away summary", 800);
            root.gameObject.AddComponent<SummaryOverlay>().Build(data);
        }

        private void Build(Data data)
        {
            var kit = new ScreenKit();
            var dim = HubWidgets.Surface(transform, "Dim", new Color32(0, 0, 0, 170));
            HubWidgets.Fill(dim);
            dim.GetComponent<Image>().raycastTarget = true;
            var page = HubWidgets.Node(dim, "Summary page");
            page.gameObject.AddComponent<SafePage>();
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(40, 40, 40, 40);
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            var card = HubWidgets.Surface(page, "Card", HubWidgets.Panel);
            var list = card.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset(20, 20, 18, 18);
            list.spacing = 8;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;

            kit.Label(card, "자리 비운 사이", 28, HubWidgets.Accent).gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
            if (data.awayMinutes > 0)
                kit.Label(card, Away(data.awayMinutes) + " 동안 이런 일이 있었어요", 19, HubWidgets.Muted)
                    .gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            foreach (var item in data.items ?? Array.Empty<Item>())
            {
                // An outbid notice wraps onto a second detail line on a phone.
                bool longAuctionNote = item.linkTarget == "Auction" && (item.detail?.Length ?? 0) > 22;
                var row = kit.Row(card, longAuctionNote ? 88 : 58);
                kit.Label(row, item.label + "\n" + item.detail, 20, HubWidgets.Ink)
                    .gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                var target = item.linkTarget;
                kit.Button(row, string.IsNullOrEmpty(item.action) ? "보기" : item.action, HubWidgets.Control, HubWidgets.Ink, () =>
                {
                    Close();
                    UIRouter.Open(target);
                }, 130);
            }
            if (!string.IsNullOrEmpty(data.inProgress))
                kit.Label(card, data.inProgress, 18, HubWidgets.Muted).gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
            var footer = kit.Row(card, 56);
            kit.Button(footer, "모두 확인", HubWidgets.Accent, HubWidgets.CanvasColor, Close);
        }

        private static string Away(long minutes) =>
            minutes >= 60 ? $"{minutes / 60}시간 {minutes % 60}분" : $"{minutes}분";

        private void Close() => Destroy(gameObject);
    }
}
