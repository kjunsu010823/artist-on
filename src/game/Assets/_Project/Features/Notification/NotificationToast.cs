using System;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    // Shares the HUD safe area so an incoming message never changes the back-button stack.
    internal sealed class NotificationToast
    {
        private readonly RectTransform safe, card, stripe;
        private readonly Text title, text, action;
        private Vector2 previousSize;
        private float expiresAt;

        internal Entry Current { get; private set; }

        internal NotificationToast(RectTransform safe, Hub.HubWidgets ui, Action<Entry> select)
        {
            this.safe = safe;
            card = (RectTransform)ui.Button(safe, "Notification toast", new Color32(31, 38, 50, 255),
                () => select(Current)).transform;
            var shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectDistance = new Vector2(0, -4);
            stripe = Surface(card, "Accent", Accent);
            title = ui.Text(card, "Category", "", 17, Accent);
            text = ui.Text(card, "Message", "", 21, Ink);
            text.supportRichText = false;
            action = ui.Text(card, "Action", "", 19, Accent, TextAnchor.MiddleCenter);
            Hide();
        }

        internal void Show(Entry entry)
        {
            Current = entry;
            title.text = NotificationDisplay.Title(entry);
            text.text = entry.message;
            action.text = NotificationDisplay.ActionText(entry);
            expiresAt = Time.unscaledTime + 3f;
            card.gameObject.SetActive(true);
            Update();
        }

        internal void Hide()
        {
            Current = null;
            card.gameObject.SetActive(false);
        }

        internal void Update()
        {
            if (Time.unscaledTime >= expiresAt) { Hide(); return; }
            Vector2 size = safe.rect.size;
            if (size == previousSize) return;
            previousSize = size;
            float width = Mathf.Min(660, size.x - 24);
            float height = width < 500 ? 126 : 94;
            Place(card, (size.x - width) / 2, HudHeight(size.x >= size.y) + 12, width, height);
            Place(stripe, 0, 0, 5, height);
            Place(title.rectTransform, 19, 8, width - 120, 23);
            Place(text.rectTransform, 19, 31, width - 121, height - 39);
            Place(action.rectTransform, width - 100, 0, 94, height);
        }
    }
}
