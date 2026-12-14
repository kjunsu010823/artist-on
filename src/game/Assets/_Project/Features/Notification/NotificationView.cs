using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Notification
{
    internal sealed class NotificationView
    {
        private static readonly Color Mint = new Color32(79, 209, 197, 255);
        private readonly ScreenKit kit = new();
        private readonly Text count, notice, placeholder;
        private readonly Button refresh, readAll;
        private readonly ScrollRect scroll;
        private readonly CanvasGroup list;
        private readonly Action more;
        private readonly Action<NotificationApi.Entry> select;

        public NotificationView(Transform root, Action refresh, Action more, Action readAll,
            Action<NotificationApi.Entry> select)
        {
            this.more = more;
            this.select = select;
            var dim = Surface(root, "Notification dim", new Color32(5, 6, 10, 185));
            Fill(dim);
            dim.GetComponent<Image>().raycastTarget = true;
            var page = Node(dim, "Notification page");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            var dock = page.gameObject.AddComponent<HorizontalLayoutGroup>();
            dock.padding = new RectOffset(12, 12, 12, 12);
            dock.childAlignment = TextAnchor.MiddleRight;
            dock.childControlWidth = dock.childControlHeight = true;
            dock.childForceExpandWidth = false;
            dock.childForceExpandHeight = true;

            var panel = Surface(page, "Notification inbox", Panel);
            var panelSize = panel.gameObject.AddComponent<LayoutElement>();
            panelSize.preferredWidth = 720;
            panelSize.flexibleWidth = 0;
            var layout = Column(panel);
            layout.padding = new RectOffset(16, 16, 14, 12);
            layout.spacing = 12;

            var header = kit.Row(panel, 54);
            kit.Label(header, "알림함", 28, Ink).gameObject.AddComponent<LayoutElement>().preferredWidth = 94;
            count = FlexibleLabel(header, "Unread count", 19);
            this.readAll = kit.Button(header, "모두 읽음", Selected, Accent, readAll.Invoke, 126);
            kit.Button(header, "뒤로", Control, Ink, () => UIRouter.Close(), 84);

            var viewport = Node(panel, "Notification list");
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = scroll.content = Node(viewport, "Notifications");
            content.anchorMin = content.pivot = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            Column(content).spacing = 8;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            list = content.gameObject.AddComponent<CanvasGroup>();
            placeholder = kit.Label(viewport, "", 22, Muted, TextAnchor.MiddleCenter);
            Fill(placeholder.rectTransform);

            var footer = kit.Row(panel, 52);
            notice = FlexibleLabel(footer, "Notification status", 18);
            this.refresh = kit.Button(footer, "새로고침", Control, Ink, refresh.Invoke, 128);
        }

        private static VerticalLayoutGroup Column(RectTransform parent)
        {
            var layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private Text FlexibleLabel(Transform parent, string name, int size)
        {
            var label = kit.Ui.Text(parent, name, "", size, Muted);
            label.supportRichText = false;
            var width = label.gameObject.AddComponent<LayoutElement>();
            width.preferredWidth = 0;
            width.flexibleWidth = 1;
            return label;
        }

        private void EnableReadAll(bool enabled)
        {
            readAll.interactable = enabled;
            readAll.image.color = enabled ? Selected : Control;
            readAll.GetComponentInChildren<Text>().color = enabled ? Accent : Muted;
        }

        public void Wait(string message)
        {
            refresh.interactable = list.interactable = false;
            EnableReadAll(false);
            bool empty = scroll.content.childCount == 0;
            placeholder.text = empty ? message : "";
            notice.color = Accent;
            notice.text = empty ? "" : message;
        }

        internal bool BrowsingHistory => scroll.content.anchoredPosition.y > 8;

        internal void NotifyChanges(long unreadCount)
        {
            count.text = $"읽지 않음 {unreadCount}개";
            count.color = unreadCount > 0 ? Accent : Muted;
            EnableReadAll(unreadCount > 0);
            notice.color = Accent;
            notice.text = "알림이 변경됐어요. 새로고침해 주세요.";
        }

        public void Draw(IReadOnlyList<NotificationApi.Entry> entries, long unreadCount,
            bool hasMore, string message, bool resetScroll)
        {
            ScreenKit.Clear(scroll.content);
            if (resetScroll)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            refresh.interactable = list.interactable = true;
            ScreenKit.SetCaption(refresh, entries == null ? "다시 시도" : "새로고침");
            EnableReadAll(entries != null && unreadCount > 0);
            count.text = entries == null ? "" : $"읽지 않음 {unreadCount}개";
            count.color = unreadCount > 0 ? Accent : Muted;
            notice.color = string.IsNullOrEmpty(message) ? Muted : Accent;
            notice.text = message;
            if (entries == null)
            {
                placeholder.text = "알림을 불러오지 못했어요.";
                return;
            }

            placeholder.text = entries.Count == 0 ? "알림이 없어요." : "";
            if (entries.Count > 0 && string.IsNullOrEmpty(message))
                notice.text = "읽은 알림도 이곳에서 다시 볼 수 있어요.";
            for (int i = 0; i < entries.Count; i++) AddRow(entries[i], i);
            if (hasMore) kit.Button(scroll.content, "더 보기", Control, Ink, more.Invoke, height: 56);
        }

        private void AddRow(NotificationApi.Entry entry, int index)
        {
            bool linked = !string.IsNullOrEmpty(NotificationDisplay.Target(entry));
            bool actionable = linked || !entry.read;
            var button = kit.Ui.Button(scroll.content, "Notification item " + index,
                entry.read ? CanvasColor : Control, () => select(entry));
            button.interactable = actionable;
            var row = button.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(14, 12, 12, 12);
            row.spacing = 12;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;

            var category = Node(button.transform, "Category");
            var categorySize = category.gameObject.AddComponent<LayoutElement>();
            categorySize.preferredWidth = 84;
            categorySize.flexibleWidth = 0;
            Column(category).spacing = 3;
            kit.Label(category, NotificationDisplay.Title(entry), 19, entry.read ? Muted : Mint);
            kit.Label(category, entry.read ? "읽음" : "안 읽음", 16, entry.read ? Muted : Accent);

            // Let wrapped messages, including long artist names, size the row.
            var details = Node(button.transform, "Details");
            var width = details.gameObject.AddComponent<LayoutElement>();
            width.preferredWidth = 0;
            width.flexibleWidth = 1;
            Column(details).spacing = 3;
            kit.Label(details, entry.message, 20, entry.read ? Muted : Ink);
            kit.Label(details, NotificationDisplay.TimeLabel(entry.createdAt), 16, Muted);

            if (!actionable) return;
            var action = Surface(button.transform, "Action", entry.read ? Control : CanvasColor);
            var size = action.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 110;
            size.preferredHeight = 54;
            var caption = kit.Ui.Text(action, "Caption", linked ? NotificationDisplay.ActionText(entry) : "읽기",
                19, entry.read ? Ink : Accent, TextAnchor.MiddleCenter);
            caption.supportRichText = false;
            Fill(caption.rectTransform);
        }
    }
}
