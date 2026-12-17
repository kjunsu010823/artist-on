using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    internal sealed class NotificationView
    {
        private readonly RectTransform page, panel, chip;
        private readonly Text count, notice, placeholder, subtitle, readCaption;
        private readonly Button close, refresh, readAll;
        private readonly ScrollRect scroll;
        private readonly CanvasGroup list, controls;
        private readonly Action more;
        private readonly Action<Entry> select;
        private readonly List<(Text label, string createdAt)> times = new();
        private IReadOnlyList<Entry> entries = Array.Empty<Entry>();
        private Vector2 size;
        private float openedAt, updateTimesAt;
        private bool waiting, hasMore, requestingMore, retryMore;

        public NotificationView(Transform root, Action refresh, Action more, Action readAll, Action<Entry> select)
        {
            this.more = more;
            this.select = select;
            var dim = Ui.Shape(root, "Notification dim", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple);
            dim.raycastTarget = true;
            // Cover the HUD while keeping this sheet on the normal Android Back stack.
            var canvas = Ui.Isolate(Ui.Fill(dim.rectTransform)).GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = canvas.rootCanvas.sortingOrder + 20;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            page = Ui.Fill(Ui.Node(dim.transform, "Notification page"));
            page.gameObject.AddComponent<SafePage>();
            panel = Ui.Card(page, "Notification inbox", radius: 26);
            panel.Find("Face").GetComponent<Image>().color = Theme.Hex(0x1A1D27);
            controls = panel.gameObject.AddComponent<CanvasGroup>();
            Ui.Line(panel, "알림", 32, Theme.Ink, 23, 21, 68, 72, true);
            chip = Ui.Chip(panel, "", Theme.Teal);
            chip.name = "New notifications";
            count = chip.GetComponentInChildren<Text>();
            count.name = "Unread count";
            SetCount(0);
            close = Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close",
                click: () => UIRouter.Close(), width: 64, height: 64);
            close.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);
            this.refresh = Ui.Button(panel, "새로고침", ButtonKind.Quiet, null, "replay",
                click: refresh.Invoke, width: 64, height: 64);
            this.refresh.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);
            this.readAll = Ui.Touch(Ui.Node(panel, "모두 읽음"), readAll.Invoke);
            this.readAll.GetComponent<Image>().raycastPadding = new Vector4(0, -5, 0, -5);
            readCaption = Ui.Label(this.readAll.transform, "모두 읽음", 20, Theme.Muted, true, TextAnchor.MiddleCenter);
            Ui.Fill(readCaption.rectTransform);
            EnableReadAll(false);

            var viewport = Ui.Node(panel, "Notification list");
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = scroll.content = Ui.Node(viewport, "Notifications");
            content.anchorMin = content.pivot = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.sizeDelta = Vector2.zero;
            list = content.gameObject.AddComponent<CanvasGroup>();
            placeholder = Ui.Label(viewport, "", 26, Theme.Ink, true, TextAnchor.MiddleCenter);
            subtitle = Ui.Label(viewport, "", 20, Theme.Muted, false, TextAnchor.MiddleCenter);
            notice = Ui.Label(panel, "", 20, Theme.Teal, false, TextAnchor.MiddleCenter);
            notice.name = "Notification status";
            Open();
        }

        internal void Open()
        {
            openedAt = Time.unscaledTime;
            controls.interactable = !Application.isPlaying;
        }

        private void SetCount(long value)
        {
            chip.gameObject.SetActive(value > 0);
            if (value <= 0) return;
            count.text = $"새 알림 {value:N0}";
            float width = Mathf.Ceil(count.preferredWidth) + 1;
            Ui.Place(count, 14, 0, width, 40);
            Ui.Place(chip, 92, 37, width + 28, 40);
        }

        private void EnableReadAll(bool unread)
        {
            readAll.gameObject.SetActive(unread);
            readAll.interactable = unread && !waiting;
            readCaption.color = readAll.interactable ? Theme.Muted : Theme.Disabled;
        }

        public void Wait(string message)
        {
            waiting = true;
            refresh.interactable = list.interactable = false;
            EnableReadAll(chip.gameObject.activeSelf);
            bool empty = entries.Count == 0;
            placeholder.text = empty ? message : "";
            subtitle.text = "";
            Status(empty ? null : message, Theme.Teal);
        }

        internal bool BrowsingHistory => scroll.content.anchoredPosition.y > 8;

        internal void NotifyChanges(long unreadCount)
        {
            SetCount(unreadCount);
            EnableReadAll(unreadCount > 0);
            Status("알림이 변경됐어요. 새로고침해 주세요.", Theme.Teal);
        }

        public void Draw(IReadOnlyList<Entry> entries, long unreadCount, bool hasMore, string message, bool resetScroll)
        {
            this.entries = entries ?? Array.Empty<Entry>();
            this.hasMore = hasMore;
            retryMore = requestingMore && hasMore && !string.IsNullOrEmpty(message);
            requestingMore = waiting = false;
            refresh.interactable = list.interactable = true;
            SetCount(entries == null ? 0 : unreadCount);
            EnableReadAll(entries != null && unreadCount > 0);
            if (resetScroll)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            bool empty = this.entries.Count == 0;
            placeholder.text = entries == null ? "알림을 불러오지 못했어요." : empty ? "새 소식이 없어요" : "";
            subtitle.text = empty && entries != null
                ? (MusicTycoon.Core.Net.GameSession.Offline ? "녹음, 훈련, 일감 소식이 이곳에 와요." : "녹음, 훈련, 경매 소식이 이곳에 와요.") : "";
            Status(message, entries == null || retryMore ? Theme.Coral : Theme.Teal);
            Arrange();
        }

        private void Status(string message, Color color)
        {
            notice.text = message ?? "";
            notice.color = color;
            if (size.x > 0) ListBounds();
        }

        private void ListBounds()
        {
            float w = panel.rect.width - 46;
            float h = panel.rect.height - 125 - (string.IsNullOrEmpty(notice.text) ? 0 : 52);
            Ui.Place(scroll.viewport, 23, 105, w, h);
            Ui.Place(placeholder, 0, h / 2 - 66, w, 52);
            Ui.Place(subtitle, 0, h / 2 - 12, w, 68);
            Ui.Place(notice, 23, panel.rect.height - 62, w, 54);
        }

        private void Arrange()
        {
            size = page.rect.size;
            if (size.x < 1 || size.y < 1) return;
            bool wide = size.x > size.y;
            float width = wide ? Mathf.Min(640, size.x) : size.x;
            float top = wide ? 0 : Mathf.Min(120, size.y * .1f);
            Ui.Place(panel, size.x - width, top, width, size.y - top);
            Ui.Place(close, width - 87, 25, 64, 64);
            Ui.Place(readAll, width - 191, 21, 92, 72);
            Ui.Place(refresh, width - 273, 25, 64, 64);
            ListBounds();

            if (Application.isPlaying) ScreenKit.Clear(scroll.content);
            else while (scroll.content.childCount > 0)
                UnityEngine.Object.DestroyImmediate(scroll.content.GetChild(0).gameObject);
            times.Clear();
            float y = 0;
            float inner = width - 46;
            for (int i = 0; i < entries.Count; i++)
                y += AddRow(entries[i], i, y, inner) + 12;
            if (retryMore)
            {
                Ui.Place(Ui.Button(scroll.content, "더 보기", ButtonKind.Secondary, "다시 불러오기", "replay",
                    click: LoadMore), 0, y + 5, inner, 72);
                y += 94;
            }
            scroll.content.sizeDelta = new Vector2(0, Mathf.Max(0, y - 12));
            updateTimesAt = Time.unscaledTime + 10;
            Slide();
        }

        private void Slide()
        {
            float t = Application.isPlaying ? Mathf.Clamp01((Time.unscaledTime - openedAt) / .2f) : 1;
            float remaining = 1 - Mathf.SmoothStep(0, 1, t);
            bool wide = size.x > size.y;
            float x = size.x - panel.rect.width, top = size.y - panel.rect.height;
            panel.anchoredPosition = wide ? new Vector2(x + remaining * panel.rect.width, 0)
                : new Vector2(0, -top - remaining * panel.rect.height);
            controls.interactable = t >= 1;
        }

        internal void Update()
        {
            if (size != page.rect.size) Arrange();
            if (!controls.interactable) Slide();
            if (Time.unscaledTime >= updateTimesAt)
            {
                // The feed can reset while this route is covered. Each label belongs to its rendered entry.
                foreach (var (label, createdAt) in times)
                    label.text = NotificationDisplay.TimeLabel(createdAt);
                updateTimesAt = Time.unscaledTime + 10;
            }
            if (controls.interactable && !waiting && hasMore && !retryMore &&
                scroll.content.rect.height > scroll.viewport.rect.height && scroll.verticalNormalizedPosition <= .001f)
                LoadMore();
        }

        private void LoadMore()
        {
            if (waiting || requestingMore || !hasMore) return;
            requestingMore = true;
            more();
        }

        private float AddRow(Entry entry, int index, float top, float width)
        {
            bool linked = NotificationDisplay.Target(entry) != null;
            var row = Ui.Node(scroll.content, "Notification item " + index);
            var button = Ui.Touch(row, () => select(entry));
            button.interactable = linked || !entry.read;
            if (!entry.read) Ui.Fill(Ui.Shape(row, "Accent", Shapes.Fill(17), Theme.Teal).rectTransform);
            Ui.Fill(Ui.Shape(row, "Face", Shapes.Fill(16), Theme.Hex(0x1A1D27)).rectTransform, entry.read ? 0 : 5);
            Ui.Fill(Ui.Shape(row, "Line", Shapes.Ring(17, 1), Theme.Line).rectTransform);
            var badge = NotificationDisplay.Badge(row, entry);
            if (entry.read) badge.gameObject.AddComponent<CanvasGroup>().alpha = .64f;
            var (heading, detail) = NotificationDisplay.Copy(entry);
            float textWidth = width - 224;
            var title = Ui.Line(row, heading, 24, entry.read ? Theme.Muted : Theme.Ink, 94, 0, textWidth, 0, !entry.read);
            title.name = "Message";
            var body = Ui.Line(row, detail, 20, entry.read ? Theme.Disabled : Theme.Muted, 94, 0, textWidth, 0);
            body.name = "Details";
            float titleH = Mathf.Ceil(title.preferredHeight);
            float detailH = Mathf.Ceil(body.preferredHeight);
            float height = Mathf.Max(85, titleH + detailH + 20);
            float start = (height - titleH - detailH) / 2;
            Ui.Place(row, 0, top, width, height);
            Ui.Place(badge, 22, (height - 56) / 2, 56, 56);
            Ui.Place(title, 94, start, textWidth, titleH);
            Ui.Place(body, 94, start + titleH, textWidth, detailH);
            var stamp = Ui.Line(row, NotificationDisplay.TimeLabel(entry.createdAt), 20,
                entry.read ? Theme.Disabled : Theme.Muted, width - 126, 0, 76, height, false, TextAnchor.MiddleRight);
            stamp.name = "Time";
            times.Add((stamp, entry.createdAt));
            if (linked) NotificationDisplay.Arrow(row, Theme.Muted, width - 36, (height - 22) / 2);
            return height;
        }
    }
}
