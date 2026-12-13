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
    /// The away summary (FR-019, SCR-027): what finished since the last visit, each with a shortcut, closed with
    /// [모두 확인]. The server counts from the previous login time, so the same news is not shown twice.
    /// Nothing new means nothing is shown.
    /// </summary>
    public sealed class SummaryOverlay : MonoBehaviour
    {
        [Serializable] public sealed class Item { public string kind; public string label; public long count; public string linkTarget; }
        [Serializable] public sealed class Data { public bool show; public string since; public Item[] items; }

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
            column.padding = new RectOffset(40, 40, 60, 40);
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            var card = HubWidgets.Surface(page, "Card", HubWidgets.Panel);
            var list = card.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset(20, 20, 18, 18);
            list.spacing = 10;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;

            kit.Label(card, "자리를 비운 사이", 28, HubWidgets.Accent).gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            foreach (var item in data.items ?? Array.Empty<Item>())
            {
                var row = kit.Row(card, 52);
                kit.Label(row, $"{item.label}  {item.count}건", 22, HubWidgets.Ink)
                    .gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
                var target = item.linkTarget;
                kit.Button(row, "바로가기", HubWidgets.Control, HubWidgets.Ink, () =>
                {
                    Close();
                    UIRouter.Open(target);
                }, 140);
            }
            var footer = kit.Row(card, 56);
            kit.Button(footer, "모두 확인", HubWidgets.Accent, HubWidgets.CanvasColor, Close);
        }

        private void Close() => Destroy(gameObject);
    }
}
