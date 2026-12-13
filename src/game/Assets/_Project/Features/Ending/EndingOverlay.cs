using System;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Ending
{
    /// <summary>
    /// The true ending (FR-010, SCR-015). Its content is not made yet, so it says "커밍순". Play continues afterwards.
    /// Shown right after the release that unlocks the last song, and again from the showcase.
    /// </summary>
    public sealed class EndingOverlay : MonoBehaviour
    {
        private Action closed;

        public static void Show(Action onClosed)
        {
            var root = ScreenKit.OverlayCanvas("True ending", 950);
            root.gameObject.AddComponent<EndingOverlay>().Build(onClosed);
        }

        private void Build(Action onClosed)
        {
            closed = onClosed;
            var kit = new ScreenKit();
            var background = HubWidgets.Surface(transform, "Ending background", new Color32(8, 9, 14, 250));
            HubWidgets.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            var page = HubWidgets.Node(background, "Ending page");
            page.gameObject.AddComponent<SafePage>();
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(32, 32, 40, 32);
            column.spacing = 18;
            column.childAlignment = TextAnchor.MiddleCenter;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            var spacer = HubWidgets.Node(page, "Spacer");
            spacer.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            kit.Label(page, "모든 곡을 해금했어요", 34, HubWidgets.Accent, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
            kit.Label(page, "진엔딩  ·  커밍순", 28, HubWidgets.Ink, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            kit.Label(page, "엔딩 이야기는 준비 중이에요. 기획사는 계속 운영할 수 있어요.", 21, HubWidgets.Muted,
                TextAnchor.MiddleCenter).gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
            var after = HubWidgets.Node(page, "Spacer");
            after.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var footer = kit.Row(page, 58);
            kit.Button(footer, "계속 플레이", HubWidgets.Accent, HubWidgets.CanvasColor, Close);
        }

        private void Close()
        {
            var callback = closed;
            closed = null;
            Destroy(gameObject);
            callback?.Invoke();
        }
    }
}
