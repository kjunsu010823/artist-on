using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Auction
{
    internal sealed class AuctionView
    {
        private const float Gap = 12;
        private static readonly Color Mint = new Color32(79, 209, 197, 255);
        private static readonly Color Coral = new Color32(255, 155, 143, 255);
        private static readonly Color Lilac = new Color32(186, 190, 245, 255);
        private readonly HubWidgets ui = new ScreenKit().Ui;
        private readonly RectTransform page;
        private Text timer, dialogClock;
        private readonly UnityAction refresh, held, refunds, toggle;
        private readonly Action<int> bid;

        internal AuctionView(RectTransform page, UnityAction refresh, UnityAction held, UnityAction refunds,
            UnityAction toggle, Action<int> bid)
        {
            this.page = page;
            this.refresh = refresh;
            this.held = held;
            this.refunds = refunds;
            this.toggle = toggle;
            this.bid = bid;
        }

        private Text Label(Transform parent, string value, int size, Color color, float x, float y, float w, float h,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = ui.Text(parent, "Label", value, size, color, align);
            text.supportRichText = false;
            Place(text.rectTransform, x, y, w, h);
            return text;
        }

        private Button Button(Transform parent, string name, string caption, UnityAction click, float x, float y,
            float w, float h, bool enabled = true, bool primary = false)
        {
            var button = ui.CaptionButton(parent, name, caption, primary && enabled ? Accent : Control,
                !enabled ? Muted : primary ? CanvasColor : Ink, click, out var text);
            text.supportRichText = false;
            button.interactable = enabled;
            Place((RectTransform)button.transform, x, y, w, h);
            return button;
        }

        internal void Tick(bool open, int left)
        {
            if (timer == null) return;
            timer.color = open && left <= 60 ? Coral : open ? Mint : Accent;
            timer.text = left <= 0 ? "회차 확인 중" : open
                ? $"마감까지   {left / 60:00}:{left % 60:00}"
                : $"다음 개장까지   {left / 3600:00}:{left / 60 % 60:00}:{left % 60:00}";
            if (dialogClock != null)
            {
                dialogClock.color = timer.color;
                dialogClock.text = timer.text;
            }
        }

        internal void Draw(Vector2 size, Board board, string notice, bool busy, bool showResults)
        {
            timer = null;
            float w = size.x - 2 * Gap, h = size.y - 2 * Gap;
            Label(page, "스토브리그 경매", 30, Ink, Gap, Gap, w - 226, 52);
            Button(page, "뒤로", "뒤로", () => UIRouter.Close(), Gap + w - 85, Gap, 85, 52);
            if (board == null)
            {
                Label(page, notice ?? "경매 정보를 확인하고 있어요.", 23, Ink, Gap, h / 2 - 60, w, 64, TextAnchor.MiddleCenter);
                if (!busy) Button(page, "다시 확인", "다시 확인", refresh, (size.x - 216) / 2, h / 2 + 25, 216, 56);
                return;
            }

            Button(page, "새로고침", "새로고침", refresh, Gap + w - 212, Gap, 115, 52, !busy);
            bool open = board.Open;
            var strip = Surface(page, "Auction round", Panel);
            Place(strip, Gap, Gap + 62, w, 64);
            timer = Label(strip, "", 26, Ink, 14, 0, w * .54f - 14, 64);
            timer.name = "Auction clock";
            string schedule = open ? $"진행 중    ·    연장  {board.extendCount} / 5" : $"다음 회차   {board.nextOpen}";
            Label(strip, schedule, 21, Muted, w * .54f, 0, w * .46f - 14, 64, TextAnchor.MiddleRight);

            float barY = Gap + 138;
            bool hasPreview = !open && board.preview?.Length > 0;
            bool preview = hasPreview && !showResults;
            if (hasPreview && board.lots.Length > 0)
                Button(page, "Auction results", preview ? "지난 결과" : "다음 출품", toggle, Gap, barY, w * .27f - 10, 50);
            else
                Label(page, board.held > 0 ? $"정원 {board.ownedCount}/{board.capacity} · 1석 예약" : $"정원   {board.ownedCount} / {board.capacity}",
                    21, Muted, Gap, barY, w * .27f - 4, 50);
            Button(page, "Auction held", $"묶인 재화   {board.held:N0}", held, Gap + w * .27f, barY,
                w * .38f - 6, 50, board.held > 0 && !busy);
            Button(page, "Auction refunds", $"반환 우편   {board.refunds.Length}", refunds, Gap + w * .65f + 6,
                barY, w * .35f - 6, 50, board.refunds.Length > 0 && !busy, board.refunds.Length > 0);

            float top = Gap + 200, bodyH = h - 246;
            var lots = preview ? board.preview : board.lots;
            if (lots.Length == 0)
                Closed(top, w, bodyH);
            else
            {
                bool wide = w >= 900 || bodyH < 540;
                float cw = wide ? (w - 2 * Gap) / 3 : w;
                float ch = wide ? bodyH : (bodyH - 2 * Gap) / 3;
                for (int i = 0; i < lots.Length; i++)
                    Card(lots[i], i, Gap + (wide ? (cw + Gap) * i : 0), top + (wide ? 0 : (ch + Gap) * i),
                        cw, ch, busy, preview);
            }

            string tip = open ? "최고 입찰은 한 명만 가능해요. 더 높은 입찰이 들어오면 우편으로 돌려드려요."
                : board.firstWinGuest ? GoogleSignIn.Available
                    ? "첫 낙찰 성공! 설정에서 Google 계정을 연결해 기록을 보호하세요."
                    : "첫 낙찰 성공! Google 계정 연동이 열리면 설정에서 기록을 보호하세요."
                : "매일  00시  ·  09시  ·  14시  ·  19시   개장  (한국 시간)";
            Label(page, notice ?? tip, 20, notice != null || board.firstWinGuest ? Accent : Muted,
                Gap, top + bodyH + 3, w, 43, TextAnchor.MiddleCenter);
        }

        private void Closed(float top, float width, float height)
        {
            var panel = Surface(page, "Market closed", Panel);
            Place(panel, Gap, top, width, height);
            float y = height / 2;
            Label(panel, "지금은 경매 준비 중입니다", 30, Ink, Gap, y - 93, width - 2 * Gap, 58, TextAnchor.MiddleCenter);
            Label(panel, "한 회차에 아티스트 세 명이 10분간 출품돼요.", 22, Muted,
                Gap, y - 28, width - 2 * Gap, 48, TextAnchor.MiddleCenter);
            Label(panel, "마지막 30초에 입찰하면 30초씩 최대 5번 연장돼요.", 22, Muted,
                Gap, y + 24, width - 2 * Gap, 48, TextAnchor.MiddleCenter);
        }

        private void Card(Lot item, int index, float x, float y, float w, float h, bool busy, bool preview)
        {
            var card = Surface(page, "Auction lot " + index, Panel);
            Place(card, x, y, w, h);
            bool open = item.status == "OPEN";
            Color grade = item.potentialGrade switch { "S" => Accent, "A" => Mint, _ => Lilac };
            Color color = item.mine ? Mint : item.outbid ? Coral : Muted;
            Place(Surface(card, "Status", item.mine || item.outbid ? color : Control), 0, 0, w, 4);

            float pad = Mathf.Min(18, w * .045f);
            float identity = Mathf.Min(124, h * .32f);
            float avatar = Mathf.Min(w * .21f, identity - 14);
            float center = identity / 2 + 6;
            var icon = Surface(card, "Initial", Control);
            Place(icon, pad, center - avatar / 2, avatar, avatar);
            Label(icon, item.name.Substring(0, 1), 34, grade, 0, 0, avatar, avatar, TextAnchor.MiddleCenter);
            float nameX = pad + avatar + 10;
            Label(card, item.name, 27, Ink, nameX, center - 32, w - nameX - pad - 52, 34);
            Label(card, item.Specialty, 20, Muted, nameX, center + 2, w - nameX - pad - 48, 30);
            Label(card, item.potentialGrade, 32, grade, w - pad - 45, center - 27, 45, 54, TextAnchor.MiddleCenter);

            float buttonH = Mathf.Min(60, h * .20f);
            float actionY = h - buttonH - Mathf.Min(14, h * .05f);
            float line = Mathf.Min(42, (actionY - identity - 10) / 3);
            float first = identity + 8 + Mathf.Max(0, (actionY - identity - 8 - line * 3) / 2);
            void Price(float top, string name, long value, Color ink)
            {
                Label(card, name, 19, Muted, pad, top, 73, line);
                Label(card, value.ToString("N0"), 25, ink, 78, top, w - pad - 78, line, TextAnchor.MiddleRight);
            }
            if (preview)
            {
                Price(first + line / 2, "시작가", item.startPrice, Accent);
                Label(card, "다음 회차 출품 예정", 21, Muted, pad, actionY, w - 2 * pad, buttonH, TextAnchor.MiddleCenter);
                return;
            }
            Price(first, "시작가", item.startPrice, Muted);
            Price(first + line, open ? "현재가" : item.status == "SOLD" ? "낙찰가" : "최종가",
                item.hasBid ? item.currentPrice : item.startPrice, Accent);
            string state = open ? item.mine ? "내가 최고가" : item.outbid ? "상회됨  ·  우편 반환" :
                item.hasBid ? "입찰 진행 중" : "첫 입찰 대기"
                : item.mine ? "내 기획사 낙찰" : item.status == "SOLD" ? "낙찰 완료" : "유찰";
            if (open && item.hasBid)
                state += $"    ·    최소 {item.minimumBid:N0}";
            Label(card, state, 20, color, pad, first + 2 * line, w - 2 * pad, line, TextAnchor.MiddleCenter);
            if (!open)
            {
                Label(card, "지난 회차 결과", 19, Muted, pad, actionY, w - 2 * pad, buttonH, TextAnchor.MiddleCenter);
                return;
            }
            string action = !item.CanBid ? item.blockedReason : item.mine ? "올리기" : item.outbid ? "다시 입찰" : "입찰";
            Button(card, "Auction bid " + index, action, () => bid(index), pad, actionY, w - 2 * pad, buttonH,
                !busy && item.CanBid, item.mine || item.outbid);
        }

        private static RectTransform Dialog(string title, float height, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Surface(overlay, "Backdrop", new Color32(7, 11, 19, 220));
            Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            panel = Surface(shade, "Dialog", Panel);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(530, height);
            return overlay;
        }

        internal RectTransform Confirm(Lot lot, long currency, UnityAction close, Action<long> submit)
        {
            var overlay = Dialog("입찰 확인", 488, out var panel);
            Label(panel, "입찰 확인", 29, Ink, 24, 14, 192, 44);
            dialogClock = Label(panel, timer.text, 21, timer.color, 222, 14, 284, 44, TextAnchor.MiddleRight);
            Label(panel, $"{lot.name}   ·   {lot.potentialGrade}등급   ·   {lot.Specialty}", 23, Ink, 24, 62, 482, 40);
            Label(panel, lot.hasBid ? $"현재가   {lot.currentPrice:N0}" : $"시작가   {lot.startPrice:N0}",
                21, Muted, 24, 105, 232, 38);
            Label(panel, $"최소 입찰가   {lot.minimumBid:N0}", 21, Muted, 260, 105, 246, 38, TextAnchor.MiddleRight);

            long amount = lot.minimumBid;
            long step = Math.Max(50, lot.minimumBid - lot.currentPrice);
            var value = Label(panel, "", 32, Accent, 120, 157, 290, 60, TextAnchor.MiddleCenter);
            var cost = Label(panel, "", 22, Ink, 24, 236, 482, 36);
            var remaining = Label(panel, "", 22, Mint, 24, 274, 482, 36);
            Label(panel, "최고 입찰 중에는 한 자리가 예약돼요.\n더 높은 입찰이 들어오면 전액을 우편으로 돌려드려요.",
                20, Muted, 24, 318, 482, 70);
            var down = Button(panel, "Auction decrease", "-", null, 24, 157, 86, 60);
            var up = Button(panel, "Auction increase", "+", null, 420, 157, 86, 60);
            Button(panel, "취소", "취소", close, 24, 408, 180, 58);
            var accept = Button(panel, "입찰 확정", "입찰 확정", () => submit(amount), 216, 408, 290, 58, true, true);
            down.onClick.AddListener(() => Change(-step));
            up.onClick.AddListener(() => Change(step));
            Change(0);
            return overlay;

            void Change(long delta)
            {
                amount = Math.Max(lot.minimumBid, amount + delta);
                long hold = amount - lot.Held;
                long after = currency - hold;
                value.text = amount.ToString("N0");
                down.interactable = amount > lot.minimumBid;
                up.interactable = after >= 0 && amount <= long.MaxValue - step;
                accept.interactable = after >= 0;
                cost.text = lot.mine ? $"기존 입찰   {lot.Held:N0}    ·    추가 차액   {hold:N0}"
                                     : $"사용 가능   {currency:N0}    ·    묶이는 재화   {hold:N0}";
                remaining.text = after < 0 ? $"재화가 {-after:N0} 부족해요." : $"입찰 후 사용 가능   {after:N0}";
                remaining.color = after < 0 ? Coral : Mint;
            }
        }

        internal RectTransform Holding(Lot lot, UnityAction close)
        {
            var overlay = Dialog("내 입찰", 302, out var panel);
            Label(panel, $"내가 최고가   ·   {lot.name}", 27, Ink, 24, 18, 482, 48);
            Label(panel, $"묶인 재화   {lot.Held:N0}   ·   한 자리 예약 중", 23, Accent, 24, 74, 482, 46);
            Label(panel, "같은 아티스트에게 다시 입찰하면 차액만 묶여요.\n상회되면 자리가 풀리고 전액이 우편으로 돌아와요.",
                20, Muted, 24, 130, 482, 72);
            Button(panel, "닫기", "닫기", close, 24, 222, 482, 58);
            return overlay;
        }

        internal RectTransform Refunds(Refund[] items, UnityAction close, Action<Refund> claim)
        {
            const int pageSize = 4;
            int start = 0;
            var overlay = Dialog("반환 우편", 490, out var panel);
            Label(panel, $"경매 반환 우편   {items.Length}건", 26, Ink, 24, 12, 482, 48);
            Label(panel, "수령 기한이 없어요. 받으면 바로 입찰할 수 있어요.", 20, Muted, 24, 64, 482, 38);
            var list = Node(panel, "Refund list");
            Place(list, 24, 116, 482, 288);
            var previous = Button(panel, "이전", "이전", null, 24, 412, 100, 56);
            var next = Button(panel, "다음", "다음", null, 134, 412, 100, 56);
            previous.onClick.AddListener(() => Show(start - pageSize));
            next.onClick.AddListener(() => Show(start + pageSize));
            Button(panel, "닫기", "닫기", close, 246, 412, 260, 56);
            Show(0);
            return overlay;

            void Show(int offset)
            {
                start = offset;
                previous.interactable = offset > 0;
                next.interactable = offset + pageSize < items.Length;
                ScreenKit.Clear(list);
                for (int i = offset; i < Math.Min(items.Length, offset + pageSize); i++)
                {
                    var item = items[i];
                    float y = (i - offset) * 72;
                    Label(list, item.name, 22, Ink, 0, y, 214, 58);
                    Label(list, $"+{item.amount:N0}", 23, Mint, 218, y, 124, 58, TextAnchor.MiddleRight);
                    Button(list, "Auction claim " + i, "받기", () => claim(item), 354, y, 128, 58, true, true);
                }
            }
        }

        internal RectTransform Sending(string message)
        {
            var overlay = Dialog("경매 처리", 136, out var panel);
            Label(panel, message, 24, Ink, 24, 16, 482, 104, TextAnchor.MiddleCenter);
            return overlay;
        }
    }
}
