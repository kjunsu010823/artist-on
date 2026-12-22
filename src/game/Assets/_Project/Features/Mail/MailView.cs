using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Mail.MailApi;

namespace MusicTycoon.Features.Mail
{
    internal sealed class MailView
    {
        internal const long UrgentSeconds = 3 * 86400;
        private readonly RectTransform layer, page;
        private readonly Button outside;
        private readonly UnityAction reload, close;
        private readonly Action<bool> tab;
        private readonly Action<Letter> claim;
        private Board board;
        private bool items, dirty, reset, busy, sending;
        private string notice;
        private Vector2 lastSize;
        private CanvasGroup controls;
        private Button dismiss;
        private ScrollRect scroll;
        private RectTransform coin;
        private Vector3 flightFrom, flightTo;
        private float flightStart;
        internal Vector3 ClaimOrigin { get; private set; }

        internal MailView(Transform root, UnityAction reload, Action<bool> tab, Action<Letter> claim, UnityAction close)
        {
            this.reload = reload;
            this.tab = tab;
            this.claim = claim;
            this.close = close;
            // Cover the persistent HUD too. The sheet and its backdrop are siblings so a blank
            // area inside the sheet cannot bubble up to the outside-close handler.
            layer = Ui.Fill(Ui.Node(root, "Mail layer"));
            var canvas = Ui.Isolate(layer).GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = canvas.rootCanvas.sortingOrder + 1;
            layer.gameObject.AddComponent<GraphicRaycaster>();
            outside = Ui.Touch(Ui.Fill(Ui.Node(layer, "Mail dim")), close);
            outside.image.color = Theme.Alpha(Theme.Bg, .77f);
            page = Ui.Fill(Ui.Node(layer, "Mail page"));
            page.gameObject.AddComponent<SafePage>();
        }

        internal void Reading() => Lock("우편함을 확인하고 있어요.", false);
        internal void Wait(string text) => Lock(text, true);

        private void Lock(string text, bool posting)
        {
            sending = posting;
            busy = dirty = true;
            notice = text;
            // The click handler must lock this frame's controls before any rows can be reordered.
            if (controls != null) controls.interactable = false;
            outside.interactable = !posting;
            if (dismiss != null) dismiss.interactable = !posting;
        }

        internal void Draw(Board data, bool inventory, string message, bool resetScroll)
        {
            board = data;
            items = inventory;
            notice = message;
            reset |= resetScroll;
            dirty = outside.interactable = true;
            busy = sending = false;
        }

        internal void Layout()
        {
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (Application.isPlaying && coin != null && coin.gameObject.activeSelf)
                Animate(Time.unscaledTime - flightStart);
            if (!dirty && size == lastSize) return;
            float offset = !reset && scroll != null ? scroll.content.anchoredPosition.y : 0;
            reset = dirty = false;
            lastSize = size;
            if (Application.isPlaying) ScreenKit.Clear(page);
            else while (page.childCount > 0) UnityEngine.Object.DestroyImmediate(page.GetChild(0).gameObject);
            scroll = null;

            bool wide = size.x > size.y;
            float width = wide ? Mathf.Min(640, size.x) : size.x;
            float height = wide ? size.y : size.y - Mathf.Min(120, size.y * .14f);
            var panel = Ui.Place(Ui.Card(page, "Mailbox", radius: 26), size.x - width, size.y - height, width, height);
            panel.Find("Face").GetComponent<Image>().raycastTarget = true;
            var body = Ui.Fill(Ui.Node(panel, "Mail controls"));
            controls = body.gameObject.AddComponent<CanvasGroup>();
            controls.interactable = !busy;
            Ui.Line(body, "우편함", 32, Theme.Ink, 23, 16, 118, 72, true);
            IconButton(body, "새로고침", "replay", width - 176, reload);
            dismiss = IconButton(panel, "닫기", "close", width - 88, close);
            dismiss.interactable = !sending;

            float w = width - 46;
            Tabs(body, w);
            float y = 183;
            if (!string.IsNullOrEmpty(notice))
            {
                bool inline = notice.Length * 20 <= width - 332;
                bool success = notice.EndsWith("수령 완료") || notice == "받을 우편이 없어요";
                var status = Ui.Label(body, notice, 20, busy ? Theme.Muted : success ? Theme.Teal : Theme.Coral,
                    true, TextAnchor.MiddleCenter);
                status.name = "Mail notice";
                if (inline) Ui.Place(status, 144, 16, width - 332, 72);
                else y += PlaceText(status, 23, y, w, 32) + 8;
            }
            if (board == null) return;

            bool collect = !items && board.unclaimedCount > 0;
            float h = height - y - (collect ? 105 : 21);
            if (collect) ClaimAllButton(body, w, height - 93);
            if (items ? board.inventory.Length == 0 : board.mails.Length == 0)
            {
                Empty(body, 23, y, w, h);
                return;
            }

            var viewport = Ui.Place(Ui.Node(body, "Mail list"), 23, y, w, h);
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = scroll.content = Ui.Node(viewport, "Letters");
            float cursor = 0;
            if (items)
            {
                foreach (var item in board.inventory) cursor += HoldingRow(content, item, w, cursor) + 12;
            }
            else
            {
                // Preserve the response index in button names while keeping receipts below live mail.
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < board.mails.Length; i++)
                        if (board.mails[i].claimed == (pass == 1))
                            cursor += LetterRow(content, board.mails[i], i, w, cursor) + 12;
            }
            float total = Mathf.Max(h, cursor - 12);
            Ui.Place(content, 0, -Mathf.Clamp(offset, 0, total - h), w, total);
        }

        private static Button IconButton(Transform parent, string name, string icon, float x, UnityAction action)
        {
            var button = Ui.Button(parent, name, ButtonKind.Secondary, null, icon, click: action, width: 64, height: 64);
            button.image.raycastPadding = new Vector4(-9, -9, -9, -9);
            Ui.Place(button, x, 21, 64, 64);
            return button;
        }

        private void Tabs(RectTransform body, float w)
        {
            var track = Ui.Place(Ui.Card(body, "Mail tabs"), 23, 96, w, 76);
            float width = (w - 20) / 2;
            Tab(false, "우편 목록", "받은 우편", "mail", 7);
            Tab(true, "보유 아이템", "보유 아이템", "gift", w / 2 + 3);

            void Tab(bool holding, string name, string title, string icon, float x)
            {
                var node = Ui.Place(Ui.Node(track, name), x, 8, width, 60);
                var button = Ui.Touch(node, () => tab(holding));
                button.image.raycastPadding = new Vector4(0, -8, 0, -8);
                button.interactable = board != null;
                bool on = holding == items;
                if (on)
                {
                    Ui.Fill(Ui.Shape(node, "Underline", Shapes.Fill(12), Theme.Amber).rectTransform);
                    Ui.Fill(Ui.Shape(node, "Selected", Shapes.Fill(12), Theme.Raised).rectTransform, 0, 0, 0, 4);
                }
                bool badge = !holding && board?.unclaimedCount > 0;
                var ink = on ? Theme.Ink : Theme.Muted;
                var label = Ui.Label(node, title, 24, ink, true, TextAnchor.MiddleCenter);
                float textWidth = Mathf.Ceil(label.preferredWidth) + 4;
                float left = (width - textWidth - 34 - (badge ? 46 : 0)) / 2;
                Ui.Icon(node, icon, 24, ink, left, 17);
                Ui.Place(label, left + 34, 0, textWidth, 58);
                if (!badge) return;
                var pill = Ui.Place(Ui.Shape(node, "Badge", Shapes.Fill(13), Theme.Alert),
                    left + 42 + textWidth, 16, board.unclaimedCount > 9 ? 38 : 26, 26);
                Ui.Fill(Ui.Label(pill, board.unclaimedCount > 99 ? "99+" : board.unclaimedCount.ToString(),
                    18, Theme.Ink, true, TextAnchor.MiddleCenter).rectTransform).name = "Mail badge";
            }
        }

        private void ClaimAllButton(Transform parent, float w, float y)
        {
            decimal money = 0, quantity = 0;
            foreach (var letter in board.mails)
            {
                if (letter.claimed) continue;
                money += letter.currencyAmount;
                quantity += letter.itemQty;
            }
            string value = money > 0 ? $"+{money:N0}" : "";
            if (quantity > 0) value += (money > 0 ? " · " : "") + $"아이템 {quantity:N0}개";
            var button = Ui.Button(parent, "모두 받기", ButtonKind.Primary, "모두 받기", "gift", value);
            Ui.Place(button, 23, y, w, 72);
            button.onClick.AddListener(() => Collect(button, null));
        }

        private void Collect(Button button, Letter letter)
        {
            var rect = (RectTransform)button.transform;
            ClaimOrigin = rect.TransformPoint(rect.rect.center);
            claim(letter);
        }

        private void Empty(Transform body, float x, float y, float w, float h)
        {
            float center = y + h / 2;
            var circle = Ui.Place(Ui.Shape(body, "Empty", Shapes.Circle, Theme.Raised, Image.Type.Simple),
                x + w / 2 - 52, center - 85, 104, 104);
            Ui.Icon(circle, items ? "gift" : "mail", 52, Theme.Muted, 26, 26);
            Ui.Line(body, items ? "보유한 아이템이 없어요." : "받을 우편이 없어요", 26, Theme.Ink,
                x, center + 32, w, 40, true, TextAnchor.MiddleCenter);
            Ui.Line(body, items ? "우편으로 받은 아이템이 이곳에 쌓여요." : "경매 반환금과 운영자 선물이 이곳에 와요.",
                24, Theme.Muted, x, center + 80, w, 38, false, TextAnchor.MiddleCenter);
        }

        // Keep the normal row at 86 units. Long operator-defined names may wrap instead of clipping.
        private static float PlaceText(Text label, float x, float y, float width, float minHeight)
        {
            Ui.Place(label, x, y, width, minHeight);
            float h = Mathf.Max(minHeight, Mathf.Ceil(label.preferredHeight));
            label.rectTransform.sizeDelta = new Vector2(width, h);
            return h;
        }

        private static void Symbol(Transform parent, string type, float height)
        {
            var (icon, color) = type switch
            {
                "AUCTION_WON" => ("gavel", Theme.Amber),
                "AUCTION_REFUND" => ("gavel", Theme.Teal),
                "ADMIN_GRANT" => ("gift", Theme.Rnb),
                _ => ("award", Theme.Amber)
            };
            var box = Ui.Place(Ui.Shape(parent, "Kind", Shapes.Fill(14), Theme.Alpha(color, .26f)),
                16, (height - 60) / 2, 60, 60);
            Ui.Icon(box, icon, 32, Theme.Ink, 14, 14);
        }

        private float LetterRow(Transform parent, Letter mail, int index, float w, float y)
        {
            var card = Ui.Card(parent, "Letter " + mail.mailId);
            bool refund = mail.type == "AUCTION_REFUND" || mail.type == "AUCTION_WON";
            string sender = refund ? "스토브리그 경매" : mail.type == "ADMIN_GRANT" ? "운영자" : "보상";
            string expiry = mail.remainingSeconds < 0 ? "기한 없음" : mail.expiresAt + "까지";
            bool urgent = !mail.claimed && mail.remainingSeconds >= 0 && mail.remainingSeconds <= UrgentSeconds;
            string title = mail.title;
            if (mail.itemQty > 0 && title == "운영자 지급 · " + mail.itemName) title = mail.itemName;
            string value = mail.type=="AUCTION_WON"?"아티스트":mail.currencyAmount > 0 ? $"+{mail.currencyAmount:N0}" : $"×{mail.itemQty:N0}";
            var amount = Ui.Label(card, value, 24, Theme.Amber, true, TextAnchor.MiddleRight);
            float amountWidth = Mathf.Ceil(amount.preferredWidth) + 4;
            float available = w - 92 - 110;
            bool separate = available - amountWidth < 232;
            float width = separate ? available : available - amountWidth - 14;
            float bottom = 10 + PlaceText(Ui.Label(card, title, 24, Theme.Ink, true), 92, 10, width, 36);
            if (mail.itemQty > 0 && title != mail.itemName)
            {
                string item = mail.itemName + (mail.currencyAmount > 0 ? $" × {mail.itemQty:N0}" : "");
                bottom += PlaceText(Ui.Label(card, item, 20, Theme.Amber), 92, bottom, width, 28);
            }
            string detail = mail.claimed ? $"{sender} · {mail.createdAt} 발송" : $"{sender} · {expiry}";
            var meta = Ui.Label(card, detail, 20, urgent ? Theme.Coral : Theme.Muted);
            meta.name = "Mail expiry";
            bottom += PlaceText(meta, 92, bottom, width, 30);
            if (separate)
            {
                amount.alignment = TextAnchor.MiddleLeft;
                bottom += PlaceText(amount, 92, bottom, available, 34);
            }
            float h = bottom + 10;
            Ui.Place(card, 0, y, w, h);
            Symbol(card, mail.type, h);
            if (!separate) Ui.Place(amount, w - 110 - amountWidth, (h - 38) / 2, amountWidth, 38);
            if (mail.claimed)
            {
                card.Find("Face").GetComponent<Image>().color = Theme.Alpha(Theme.Bg, .55f);
                Ui.Icon(card, "check", 22, Theme.Teal, w - 81, h / 2 - 11);
                Ui.Line(card, "받음", 20, Theme.Teal, w - 56, h / 2 - 17, 50, 34, true);
            }
            else
            {
                var button = Ui.Button(card, "Mail claim " + index, ButtonKind.Secondary, "받기", width: 79, height: 60);
                button.image.raycastPadding = new Vector4(-2, -11, -2, -11);
                button.GetComponentInChildren<Text>().fontSize = 20;
                Ui.Place(button, w - 96, (h - 60) / 2, 79, 60);
                button.onClick.AddListener(() => Collect(button, mail));
            }
            return h;
        }

        private static float HoldingRow(Transform parent, Holding item, float w, float y)
        {
            var card = Ui.Card(parent, "Holding " + item.itemId);
            var count = Ui.Label(card, $"{item.quantity:N0}개", 22, Theme.Teal, true, TextAnchor.MiddleRight);
            float width = Mathf.Ceil(count.preferredWidth) + 8;
            float h = PlaceText(Ui.Label(card, item.name, 24, Theme.Ink, true), 92, 10, w - width - 130, 66) + 20;
            Ui.Place(count, w - width - 20, 0, width, h);
            Ui.Place(card, 0, y, w, h);
            Symbol(card, "ADMIN_GRANT", h);
            return h;
        }

        internal void FlyCoin(Vector3 origin)
        {
            var balance = GameObject.Find("Balance")?.transform as RectTransform;
            if (balance == null) return;
            if (coin == null)
            {
                coin = Ui.Shape(layer, "Mail coin", Shapes.Circle, Theme.Amber, Image.Type.Simple).rectTransform;
                coin.sizeDelta = new Vector2(42, 42);
                Ui.Fill(Ui.Icon(coin, "coin", 30, Theme.AmberInk).rectTransform, 5, 5, 5, 5);
            }
            flightStart = Time.unscaledTime;
            flightFrom = origin;
            flightTo = balance.TransformPoint(balance.rect.center);
            coin.gameObject.SetActive(true);
            Animate(0);
        }

        internal void Animate(float elapsed)
        {
            if (coin == null) return;
            float t = Mathf.Clamp01(elapsed / .4f);
            coin.position = Vector3.Lerp(flightFrom, flightTo, t) + layer.TransformVector(Vector3.up * (230 * t * (1 - t)));
            coin.localScale = Vector3.one * (1 - t * .45f);
            if (t >= 1) coin.gameObject.SetActive(false);
        }
    }
}
