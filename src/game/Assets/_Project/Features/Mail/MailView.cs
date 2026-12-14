using System;
using MusicTycoon.Core.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Mail.MailApi;

namespace MusicTycoon.Features.Mail
{
    internal sealed class MailView
    {
        private static readonly Color Mint = new Color32(79, 209, 197, 255);
        private readonly ScreenKit kit = new();
        private readonly Text count, notice;
        private readonly Button refresh, inbox, inventory, claimAll;
        private readonly ScrollRect scroll;
        private readonly CanvasGroup listControls;
        private readonly Action<Letter> claim;

        internal MailView(Transform root, UnityAction reload, Action<bool> tab, Action<Letter> claim)
        {
            this.claim = claim;
            var dim = Surface(root, "Mail dim", new Color32(5, 6, 10, 185));
            Fill(dim);
            dim.GetComponent<Image>().raycastTarget = true;
            var page = Node(dim, "Mail page");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            var dock = page.gameObject.AddComponent<HorizontalLayoutGroup>();
            dock.padding = new RectOffset(12, 12, 12, 12);
            dock.childAlignment = TextAnchor.MiddleRight;
            dock.childControlWidth = dock.childControlHeight = true;
            dock.childForceExpandWidth = false;
            dock.childForceExpandHeight = true;

            var panel = Surface(page, "Mailbox", Panel);
            var panelSize = panel.gameObject.AddComponent<LayoutElement>();
            panelSize.preferredWidth = 744;
            panelSize.flexibleWidth = 0;
            var layout = Column(panel);
            layout.padding = new RectOffset(16, 16, 14, 10);
            layout.spacing = 10;

            var header = kit.Row(panel, 52);
            kit.Label(header, "우편함", 28, Ink).gameObject.AddComponent<LayoutElement>().preferredWidth = 96;
            count = FlexibleLabel(header, 19);
            refresh = kit.Button(header, "새로고침", Control, Ink, reload, 116);
            kit.Button(header, "뒤로", Control, Ink, () => UIRouter.Close(), 84);

            var tabs = kit.Row(panel, 50);
            inbox = kit.Button(tabs, "우편 목록", Control, Ink, () => tab(false));
            inventory = kit.Button(tabs, "보유 아이템", Control, Ink, () => tab(true));
            claimAll = kit.Button(tabs, "모두 받기", Selected, Accent, () => claim(null), 148);

            var viewport = Node(panel, "Mail list");
            viewport.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            var content = scroll.content = Node(viewport, "Letters");
            content.anchorMin = content.pivot = new Vector2(0, 1);
            content.anchorMax = Vector2.one;
            content.offsetMin = content.offsetMax = Vector2.zero;
            Column(content).spacing = 10;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            listControls = content.gameObject.AddComponent<CanvasGroup>();
            notice = FlexibleLabel(kit.Row(panel, 44), 18);
        }

        private static VerticalLayoutGroup Column(RectTransform parent)
        {
            var layout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        private Text FlexibleLabel(Transform parent, int size)
        {
            var label = kit.Ui.Text(parent, "Label", "", size, Muted);
            label.supportRichText = false;
            var layout = label.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 0;
            layout.flexibleWidth = 1;
            return label;
        }

        internal void Wait(string text)
        {
            refresh.interactable = inbox.interactable = inventory.interactable = false;
            listControls.interactable = false;
            EnableClaimAll(false);
            notice.text = text;
            notice.color = Accent;
        }

        private void EnableClaimAll(bool available)
        {
            claimAll.interactable = available;
            claimAll.image.color = available ? Selected : Control;
            claimAll.GetComponentInChildren<Text>(true).color = available ? Accent : Muted;
        }

        internal void Draw(Board board, bool items, string message, bool resetScroll)
        {
            ScreenKit.Clear(scroll.content);
            if (resetScroll)
            {
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;
            }
            refresh.interactable = listControls.interactable = true;
            inbox.interactable = inventory.interactable = board != null;
            inbox.image.color = items ? Control : Selected;
            inventory.image.color = items ? Selected : Control;
            inbox.GetComponentInChildren<Text>().color = items ? Ink : Accent;
            inventory.GetComponentInChildren<Text>().color = items ? Accent : Ink;
            claimAll.gameObject.SetActive(!items);
            EnableClaimAll(!items && board?.unclaimedCount > 0);
            count.text = board == null ? "" : $"받지 않은 우편 {board.unclaimedCount}개";
            notice.color = message == null ? Muted : Accent;
            notice.text = message ?? (items ? "운영자가 지급한 아이템의 현재 보유량이에요."
                : "경매 반환금은 기한이 없어요. 일반 우편은 발송 후 30일 안에 받아 주세요.");
            if (board == null) return;

            if (items)
            {
                foreach (var item in board.inventory) HoldingRow(item);
                if (board.inventory.Length == 0) Empty("보유한 아이템이 없어요.");
                return;
            }
            for (int i = 0; i < board.mails.Length; i++) LetterRow(board.mails[i], i);
            if (board.mails.Length == 0) Empty("받을 우편이 없어요.");
        }

        private void Empty(string text) =>
            kit.Label(scroll.content, text, 22, Muted, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().minHeight = 112;

        private RectTransform Card(string name, out RectTransform details)
        {
            var card = Surface(scroll.content, name, Control);
            var row = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(16, 12, 12, 12);
            row.spacing = 12;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = row.childControlHeight = true;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            details = Node(card, "Details");
            var layout = details.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = 0;
            layout.flexibleWidth = 1;
            // Wrapped titles and operator-defined item names determine each card's height.
            Column(details).spacing = 3;
            return card;
        }

        private void LetterRow(Letter mail, int index)
        {
            var card = Card("Letter " + mail.mailId, out var details);
            string sender = mail.type switch
            {
                "AUCTION_REFUND" => "스토브리그 경매",
                "ADMIN_GRANT" => "운영자",
                _ => "보상"
            };
            string expiry = mail.remainingSeconds < 0 ? "기한 없음" : mail.expiresAt + "까지";
            kit.Label(details, $"{sender}  ·  {mail.createdAt}  ·  {expiry}", 17, Muted);
            bool standardGrant = mail.type == "ADMIN_GRANT" && mail.itemQty > 0 &&
                mail.title == "운영자 지급 · " + mail.itemName;
            kit.Label(details, standardGrant ? "운영자 지급" : mail.title, 21, Ink);
            if (mail.currencyAmount > 0) kit.Label(details, $"재화 {mail.currencyAmount:N0}", 21, Accent);
            if (mail.itemQty > 0) kit.Label(details, $"{mail.itemName} × {mail.itemQty:N0}", 21, Accent);
            if (mail.claimed)
                kit.Label(card, "받음", 21, Mint, TextAnchor.MiddleCenter)
                    .gameObject.AddComponent<LayoutElement>().preferredWidth = 106;
            else
                kit.Button(card, "받기", Accent, CanvasColor, () => claim(mail), 106, 56).name = "Mail claim " + index;
        }

        private void HoldingRow(Holding item)
        {
            var card = Card("Holding " + item.itemId, out var details);
            kit.Label(details, item.name, 22, Ink);
            var amount = kit.Label(card, $"{item.quantity:N0}개", 22, Accent, TextAnchor.MiddleRight);
            amount.horizontalOverflow = HorizontalWrapMode.Overflow;
            var layout = amount.gameObject.AddComponent<LayoutElement>();
            layout.minWidth = Mathf.Ceil(amount.preferredWidth) + 4;
            layout.minHeight = 44;
        }
    }
}
