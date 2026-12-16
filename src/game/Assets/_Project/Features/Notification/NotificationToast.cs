using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    // Shares the HUD safe area so showing a toast never changes the back-button stack.
    internal sealed class NotificationToast
    {
        private const float SlideSeconds = .2f, HoldSeconds = 3;
        private readonly RectTransform safe, card, progress, arrow;
        private readonly Text title, text, action;
        private readonly Button button;
        private RectTransform badge;
        private Vector2 previousSize;
        private float startedAt, expiresAt;
        private float x, y;

        internal Entry Current { get; private set; }

        internal NotificationToast(RectTransform safe, HubWidgets ui, Action<Entry> select)
        {
            this.safe = safe;
            card = Ui.Card(safe, "Notification toast");
            card.Find("Face").GetComponent<Image>().color = Theme.Alpha(Theme.Bg, .97f);
            card.Find("Line").GetComponent<Image>().color = Theme.Teal;
            button = Ui.Touch(card, () => select(Current));
            title = Ui.Label(card, "", 24, Theme.Ink, true);
            title.name = "Message";
            text = Ui.Label(card, "", 20, Theme.Muted);
            text.name = "Category";
            action = Ui.Label(card, "", 24, Theme.Amber, true, TextAnchor.MiddleRight);
            action.name = "Action";
            arrow = Ui.Node(card, "Go");
            NotificationDisplay.Arrow(arrow, Theme.Amber, 0, 0);
            progress = Ui.Bar(card, 1, Theme.Teal, 5).rectTransform;
            progress.name = "Progress";
            Hide();
        }

        internal void Show(Entry entry)
        {
            if (badge != null)
            {
                badge.gameObject.SetActive(false);
                if (Application.isPlaying) UnityEngine.Object.Destroy(badge.gameObject);
                else UnityEngine.Object.DestroyImmediate(badge.gameObject);
            }
            Current = entry;
            badge = NotificationDisplay.Badge(card, entry);
            action.text = NotificationDisplay.ActionText(entry);
            previousSize = Vector2.zero;
            startedAt = Time.unscaledTime;
            expiresAt = startedAt + SlideSeconds + HoldSeconds;
            card.gameObject.SetActive(true);
            card.SetAsLastSibling();
            Sfx.Play("notice");
            Update();
        }

        internal void Hide()
        {
            Current = null;
            card.gameObject.SetActive(false);
        }

        private void Arrange(Vector2 size)
        {
            previousSize = size;
            long balance = HubHudState.Current?.Balance ?? 0;
            float wallet = Mathf.Max(127, 62 + balance.ToString("N0").Length * 14);
            float right = size.x - 260 - wallet;
            if (UIRouter.Top?.Id is "Facilities" or "Gig" or "Training") right -= 186;
            // Preserve the 290 inset on wide screens. On 16:9 the four-character
            // facilities title leaves room to keep the toast beside the level chip.
            float left = UIRouter.Top?.Id == "Facilities" && right - 290 < 420 ? 250 : 290;
            float available = right - left;
            bool inHud = size.x > size.y && available >= 420;
            float width = inHud ? Mathf.Min(700, available) : Mathf.Min(700, size.x - 40);
            float height = inHud ? 72 : 85;
            x = inHud ? left : (size.x - width) / 2;
            y = inHud ? 8 : Theme.Hud + 8;
            Ui.Place(card, x, y, width, height);
            button.GetComponent<Image>().raycastPadding = inHud ? new Vector4(0, -2, 0, -2) : Vector4.zero;
            Ui.Place(badge, 12, (height - 56) / 2, 56, 56);
            Ui.Place(action, width - 144, 0, 106, height);
            Ui.Place(arrow, width - 35, (height - 22) / 2, 22, 22);
            Ui.Place(progress, 20, height - 6, width - 40, 5);
            float start = (height - 64) / 2;
            Ui.Place(title, 84, start, width - 234, 34);
            Ui.Place(text, 84, start + 33, width - 234, 28);
            var copy = NotificationDisplay.Copy(Current);
            Fit(title, copy.title);
            Fit(text, copy.detail);
        }

        // The complete, wrapped copy remains available in the inbox.
        private static void Fit(Text label, string copy)
        {
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.text = copy;
            int length = copy.Length;
            while (length > 0 && label.preferredWidth > label.rectTransform.rect.width - 2)
                label.text = copy[..(--length)] + "…";
        }

        internal void Update()
        {
            if (Current == null) return;
            float now = Time.unscaledTime;
            if (now >= expiresAt) { Hide(); return; }
            if (safe.rect.size != previousSize) Arrange(safe.rect.size);
            float t = Application.isPlaying ? Mathf.Clamp01((now - startedAt) / SlideSeconds) : 1;
            button.interactable = t >= 1;
            card.anchoredPosition = new Vector2(x, Mathf.Lerp(card.rect.height, -y, Mathf.SmoothStep(0, 1, t)));
            ((RectTransform)progress.GetChild(0)).anchorMax = new Vector2(Mathf.Clamp01((expiresAt - now) / HoldSeconds), 1);
        }
    }
}
