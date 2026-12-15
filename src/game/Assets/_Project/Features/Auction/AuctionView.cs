using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Facilities;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.Features.Auction
{
    internal sealed class AuctionView
    {
        private readonly RectTransform page;
        private readonly UnityAction refresh, held, refunds, toggle;
        private readonly Action<int> bid;
        private readonly HashSet<long> changed = new();
        private readonly List<Text> prices = new();
        private Text timer, dialogClock;
        private RectTransform progress, sheet;
        private Image glow;
        private bool urgent, wideSheet;
        internal long Amount { get; private set; }
        private float priceAt, wonAt, sheetAt;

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

        internal void Changed(Board old, Board data)
        {
            changed.Clear();
            if (data.Open && old?.roundId == data.roundId)
                foreach (var lot in data.lots)
                    if (Array.Exists(old.lots, l => l.id == lot.id && l.currentPrice != lot.currentPrice))
                        changed.Add(lot.id);
            priceAt = Time.unscaledTime;
            if (!data.Open && old?.Open != false) wonAt = Time.unscaledTime;
        }

        internal void Tick(bool open, int left)
        {
            if (timer == null) return;
            urgent = open && left <= 60;
            timer.text = open ? $"{left / 60:00}:{left % 60:00}" : $"{left / 3600:00}:{left / 60 % 60:00}:{left % 60:00}";
            if (dialogClock != null) dialogClock.text = timer.text;
            if (progress != null) progress.anchorMax = new Vector2(Mathf.Clamp01(left / 600f), 1);
            Animate();
        }

        internal void Animate()
        {
            float now = Time.unscaledTime;
            if (timer != null)
            {
                timer.color = urgent ? Theme.Alpha(Theme.Coral, .8f + .2f * Mathf.Cos(now * 2 * Mathf.PI)) : Theme.Ink;
                if (dialogClock != null) dialogClock.color = timer.color;
            }
            if (prices.Count > 0)
            {
                float phase = Mathf.Clamp01((now - priceAt) / .4f);
                foreach (var price in prices) price.color = Color.Lerp(Theme.Amber, Theme.Coral, Mathf.Sin(Mathf.PI * phase));
                if (phase >= 1) prices.Clear();
            }
            if (glow != null)
            {
                float phase = Mathf.Clamp01((now - wonAt) / .8f);
                glow.color = Theme.Alpha(Theme.Amber, .32f * Mathf.Sin(Mathf.PI * phase));
                if (phase >= 1) glow = null;
            }
            if (sheet == null || !Application.isPlaying) return;
            float t = Mathf.SmoothStep(1, 0, (now - sheetAt) / .2f);
            sheet.anchoredPosition = wideSheet ? new Vector2(sheet.rect.width * t, 0) : new Vector2(0, -sheet.rect.height * t);
        }

        private static Button ActionButton(Transform parent, string name, ButtonKind kind, string label,
            UnityAction click, float x, float y, float w, float h = 64, string icon = null, string value = null)
        {
            var button = Ui.Button(parent, name, kind, label, icon, value, click, w, h);
            Ui.Place(button, x, y, w, h);
            if (w < 82)
            {
                var hit = button.GetComponent<Image>();
                var padding = hit.raycastPadding;
                padding.x = padding.z = (w - 82) / 2;
                hit.raycastPadding = padding;
            }
            return button;
        }

        internal void Draw(Vector2 size, Board board, string notice, bool busy, bool showResults)
        {
            timer = null;
            progress = null;
            glow = null;
            prices.Clear();
            float w = size.x - 40;
            if (board == null)
            {
                Ui.Line(page, notice ?? "경매 정보를 확인하고 있어요.", 24, Theme.Ink,
                    20, size.y / 2 - 76, w, 64, true, TextAnchor.MiddleCenter);
                if (!busy) ActionButton(page, "다시 확인", ButtonKind.Primary, "다시 확인", refresh, (size.x - 220) / 2, size.y / 2 + 20, 220);
                return;
            }

            bool wide = size.x > size.y && size.x >= 1020;
            bool preview = !board.Open && board.preview?.Length > 0 && !showResults;
            float top = Round(board, w, wide, preview, notice);
            var lots = preview ? board.preview : board.lots;
            bool guest = !board.Open && !preview && board.firstWinGuest;
            float height = size.y - top - 20 - (guest ? 84 : 0);
            if (lots.Length == 0)
            {
                Ui.Line(page, "지금은 경매 준비 중이에요", 28, Theme.Ink, 20, top, w, height, true, TextAnchor.MiddleCenter);
                return;
            }
            float cw = wide ? (w - 32) / 3 : w;
            float ch = wide ? height : (height - 32) / 3;
            int main = board.Open ? Array.FindIndex(lots, l => l.CanBid && l.outbid) : -1;
            if (board.Open && main == -1) main = Array.FindIndex(lots, l => l.CanBid && l.hasBid && !l.mine);
            for (int i = 0; i < lots.Length; i++)
                Card(board, lots[i], i, 20 + (wide ? (cw + 16) * i : 0), top + (wide ? 0 : (ch + 16) * i),
                    cw, ch, wide, preview, busy, i == main);
            if (guest)
            {
                Ui.Line(page, "기록을 지키려면 Google과 연동하세요", 20, Theme.Ink, 20, size.y - 84, w - 170, 64, true);
                ActionButton(page, "연동하기", GoogleSignIn.Available ? ButtonKind.Primary : ButtonKind.Blocked,
                    "연동하기", () => UIRouter.Open("Settings"), w - 132, size.y - 84, 152);
            }
        }

        private float Round(Board data, float w, bool wide, bool preview, string notice)
        {
            bool open = data.Open;
            float h = open ? 100 : 124;
            var strip = Ui.Place(Ui.Card(page, "Auction round"), 20, 8, w, h);
            var tint = Ui.Shape(strip, "Gradient", Shapes.Fill(18), Color.white);
            Ui.Fill(tint.rectTransform);
            var gradient = tint.gameObject.AddComponent<VerticalGradient>();
            gradient.Sideways = true;
            gradient.Top = Color.Lerp(Theme.TealInk, Theme.Teal, .18f);
            gradient.Bottom = Color.Lerp(Theme.Surface, Theme.TealInk, .35f);
            Ui.Icon(strip, "gavel", 42, Theme.Ink, 22, h / 2 - 21);
            Ui.Line(strip, open ? "마감까지" : "다음 개장까지", 20, Theme.Ink, 80, h / 2 - 39, 200, 30);
            timer = Ui.Line(strip, "", open ? 44 : 56, Theme.Ink, 80, h / 2 - 17, open ? 150 : 290, 58, font: Theme.Display);
            timer.name = "Auction clock";
            float right = w - 98;
            ActionButton(strip, "새로고침", ButtonKind.Secondary, null, refresh, right, h / 2 - 32, 82, icon: "replay");
            if (data.refunds.Length > 0)
            {
                right -= 100;
                ActionButton(strip, "Auction refunds", ButtonKind.Sound, null, refunds, right, h / 2 - 32,
                    88, icon: "mail", value: data.refunds.Length.ToString());
            }
            float next = h + 24;
            if (!open)
            {
                string when = $"다음 개장   {data.nextOpen}  (한국 시간)";
                if (wide) Ui.Line(strip, when, 24, Theme.Ink, 374, 24, right - 394, 72, true, TextAnchor.MiddleRight);
                else
                {
                    Ui.Line(page, when, 20, Theme.Ink, 20, next, w, 34, false, TextAnchor.MiddleCenter);
                    next += 40;
                }
                string title = preview ? "다음 출품" : data.lots.Length > 0 ? "지난 결과" : "다음 출품";
                Ui.Line(page, title, 26, Theme.Ink, 20, next, 130, 48, true);
                if (data.preview?.Length > 0 && data.lots.Length > 0)
                    ActionButton(page, "Auction results", ButtonKind.Quiet, preview ? "지난 결과 보기" : "다음 출품",
                        toggle, w - 162, next, 182, 48);
                if (notice != null)
                    Ui.Shrink(Ui.Line(page, notice, 20, Theme.Teal, 154, next, w - 322, 48, true, TextAnchor.MiddleCenter), 20);
                return next + 56;
            }

            if (wide)
            {
                var capacity = Ui.Chip(strip, $"명단 {data.ownedCount} / {data.capacity}" +
                    (data.held > 0 ? " · 1석 예약" : ""), Theme.Ink, "users");
                right -= capacity.sizeDelta.x + 14;
                Ui.Place(capacity, right, 30, capacity.sizeDelta.x, 40);
            }
            var lockChip = Ui.Chip(strip, $"묶인 재화   {data.held:N0}", Theme.Amber, "lock");
            right -= lockChip.sizeDelta.x + 16;
            lockChip.name = "Auction held";
            Ui.Place(lockChip, right, 30, lockChip.sizeDelta.x, 40);
            var holdButton = Ui.Touch(lockChip, held);
            holdButton.interactable = data.held > 0;
            holdButton.GetComponent<Image>().raycastPadding = new Vector4(0, -21, 0, -21);
            bool first = data.ownedCount == 0;
            bool full = data.ownedCount >= data.capacity;
            string restriction = first ? "첫 멤버를 영입하면 참여할 수 있어요"
                : full ? "기획실 자리가 없어요" : data.held > 0 ? "한 번에 한 명만 입찰할 수 있어요" : null;
            if (wide && right > 224)
            {
                var bar = Ui.Bar(strip, 1, Theme.Teal);
                Ui.Place(bar, 224, 23, right - 242, 12);
                progress = (RectTransform)bar.transform.GetChild(0);
                string extension = $"마지막 30초에 입찰하면 30초씩 연장돼요 ({data.extendCount} / 5)";
                Ui.Shrink(Ui.Line(strip, notice ?? extension, 20, notice == null ? Theme.Ink : Theme.Teal,
                    224, 40, right - 240, 54), 20);
            }
            if (first || full)
            {
                string action = first ? "영입하러 가기" : "시설 개선";
                Ui.Line(page, restriction, 20, Theme.Ink, 20, next, w - 213, 64, true);
                ActionButton(page, action, ButtonKind.Primary, action, first ? () => UIRouter.Open("Recruit")
                    : () => FacilitiesScreen.OpenFor("OFFICE"), w - 180, next, 200);
                next += 76;
            }
            else if (restriction != null || !wide && notice != null)
            {
                Ui.Shrink(Ui.Line(page, restriction ?? notice, 20, Theme.Ink, 20, next - 6, w, 36,
                    false, TextAnchor.MiddleCenter), 20);
                next += 34;
            }
            return next;
        }

        private void Card(Board board, Lot lot, int index, float x, float y, float w, float h, bool wide,
            bool preview, bool busy, bool primary)
        {
            bool open = board.Open;
            var panel = Ui.Place(Ui.Card(page, "Auction lot " + index, lot.mine), x, y, w, h);
            float artW = wide ? w : Mathf.Min(192, w * .32f);
            float artH = wide ? Mathf.Min(h * .5f, h - (open ? 196 : 122)) : h;
            var art = Ui.Place(Ui.Portrait(panel, Portraits.Find(lot.name), 18), 0, 0, artW, artH);
            var portrait = art.GetComponentInChildren<Picture>();
            portrait.RoundBottom = !wide;
            if (portrait.Texture == null)
            {
                var shade = portrait.gameObject.AddComponent<VerticalGradient>();
                shade.Top = Color.white;
                shade.Bottom = Theme.Muted;
            }
            if (!string.IsNullOrEmpty(lot.potentialGrade))
                Ui.Place(RecruitWidgets.Grade(art, lot.potentialGrade), 14, 14, 93, 36);
            string banner = preview ? null : !open ? (lot.status == "SOLD" ? lot.mine ? "낙찰 성공" : "낙찰" : "유찰")
                : lot.mine ? "내가 최고가예요" : lot.outbid ? "더 높은 입찰이 나왔어요" : null;
            if (banner != null)
            {
                float height = !wide && lot.outbid && open ? 66 : 42;
                Color color = lot.mine ? Theme.Amber : lot.outbid ? Theme.Coral : Theme.Raised;
                Ui.Place(Ui.Shape(art, "Bid status", null, color, Image.Type.Simple), 0, artH - height, artW, height);
                Ui.Line(art, banner, wide ? 23 : 20, lot.mine || lot.outbid ? Theme.AmberInk : Theme.Ink,
                    8, artH - height, artW - 16, height, true, TextAnchor.MiddleCenter);
            }
            if (lot.mine)
            {
                Ui.Fill(Ui.Shape(panel, "Leading", Shapes.Ring(18, 3), Theme.Amber).rectTransform);
                if (!open) glow = Ui.Fill(Ui.Shape(panel, "Win glow", Shapes.Fill(18), Color.clear).rectTransform).GetComponent<Image>();
            }
            float left = wide ? 18 : artW + 18;
            float span = w - left - 18;
            float top = wide ? artH + 8 : open ? 14 : h / 2 - 44;
            string specialty = open ? lot.session : $"{lot.session} {RecruitWidgets.Rank(lot.rank)}";
            var session = Ui.Line(panel, specialty, 24, Theme.Teal, left + span - 164, top, 164, 40, true, TextAnchor.MiddleRight);
            float icon = left + span - session.preferredWidth - 30;
            Ui.Icon(panel, RecruitWidgets.SessionIcon(lot.session), 24, Theme.Teal, icon, top + 8);
            Ui.Shrink(Ui.Line(panel, lot.name, 26, Theme.Ink, left, top, icon - left - 4, 40, true), 20);
            bool starting = preview || !lot.hasBid;
            string title = starting ? "시작가" : open ? "현재가" : "낙찰가";
            Ui.Line(panel, title, 20, Theme.Muted, left, top + 44, 100, 44);
            var amount = Ui.Line(panel, (starting ? lot.startPrice : lot.currentPrice).ToString("N0"), open ? 38 : 28,
                open ? Theme.Amber : Theme.Ink, left + 102, top + 42, span - 102, 48, true,
                TextAnchor.MiddleRight, open ? Theme.Display : Theme.Bold);
            Ui.Icon(panel, "coin", 26, Theme.Amber, left + span - amount.preferredWidth - 34, top + 52);
            if (!open) return;
            if (changed.Contains(lot.id)) prices.Add(amount);
            string caption = lot.mine ? "내 입찰 보기" : lot.outbid ? "다시 입찰" : !lot.hasBid ? "첫 입찰하기" : "입찰하기";
            string quote = lot.mine ? null : (lot.hasBid ? "최소 " : "") + lot.minimumBid.ToString("N0");
            if (!lot.CanBid)
            {
                long shortage = lot.minimumBid - lot.Held - board.currency;
                caption = board.ownedCount == 0 ? "첫 영입 필요" : board.ownedCount >= board.capacity ? "정원 가득 참"
                    : board.held > 0 && !lot.mine ? "다른 입찰 진행 중" : shortage > 0 ? $"{shortage:N0} 모자라요" : lot.blockedReason;
                quote = null;
            }
            var kind = !lot.CanBid || busy ? ButtonKind.Blocked : primary ? ButtonKind.Primary : ButtonKind.Secondary;
            ActionButton(panel, "Auction bid " + index, kind, caption, () => bid(index), left, h - 80, span, 64,
                lot.CanBid && !lot.mine ? "gavel" : null, quote);
        }

        private static RectTransform Overlay(string title)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Ui.Shape(overlay, "Backdrop", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple);
            Ui.Fill(shade.rectTransform);
            shade.raycastTarget = true;
            return overlay;
        }

        internal RectTransform Confirm(Lot lot, long currency, int remaining, bool revised,
            UnityAction close, Action<long> submit, long previousAmount)
        {
            var overlay = Overlay("입찰 확인");
            var safe = Ui.Fill(Ui.Node(overlay, "Bid safe area"));
            safe.anchorMin = page.anchorMin;
            safe.anchorMax = page.anchorMax;
            wideSheet = page.rect.width > page.rect.height + Theme.Hud;
            float width = wideSheet ? 560 : page.rect.width;
            float height = wideSheet ? page.rect.height + Theme.Hud : 626;
            sheet = Ui.Card(safe, "Bid panel");
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(1, 0);
            sheet.sizeDelta = new Vector2(width, height);
            sheetAt = Time.unscaledTime;
            float w = width - 50;
            Ui.Shrink(Ui.Line(sheet, $"{lot.name}에게 입찰", 32, Theme.Ink, 25, 26, w - 92, 52, true), 20);
            ActionButton(sheet, "닫기", ButtonKind.Secondary, null, close, width - 89, 20, 64, icon: "close");
            Ui.Place(Ui.Portrait(sheet, Portraits.Find(lot.name)), 25, 100, 84, 84);
            Ui.Place(RecruitWidgets.Grade(sheet, lot.potentialGrade), 125, 105, 93, 36);
            Ui.Icon(sheet, RecruitWidgets.SessionIcon(lot.session), 24, Theme.Teal, 226, 110);
            Ui.Line(sheet, lot.session, 22, Theme.Teal, 255, 104, w - 358, 36, true);
            Ui.Line(sheet, lot.hasBid ? $"현재가 {lot.currentPrice:N0}" : $"시작가 {lot.startPrice:N0}",
                24, Theme.Muted, 125, 145, w - 235, 36, true);
            Ui.Line(sheet, "마감까지", 20, Theme.Muted, width - 155, 101, 130, 32, false, TextAnchor.MiddleRight);
            dialogClock = Ui.Line(sheet, $"{remaining / 60:00}:{remaining % 60:00}", 38, remaining <= 60 ? Theme.Coral : Theme.Ink,
                width - 155, 132, 130, 48, false, TextAnchor.MiddleRight, Theme.Display);
            dialogClock.name = "Bid clock";

            long amount = Math.Max(previousAmount, lot.minimumBid);
            long step = Math.Max(50, lot.minimumBid - lot.currentPrice);
            var stepper = Ui.Place(Ui.Shape(sheet, "Offer", Shapes.Fill(14), Theme.Bg), 25, 201, w, 112);
            var value = Ui.Line(stepper, "", 52, Theme.Amber, 90, 8, w - 180, 62, true, TextAnchor.MiddleCenter, Theme.Display);
            value.name = "Auction amount";
            var minimum = Ui.Line(stepper, "", 20, Theme.Muted, 90, 68, w - 180, 33, false, TextAnchor.MiddleCenter);
            var down = ActionButton(stepper, "Auction decrease", ButtonKind.Secondary, null, null, 14, 24, 64, icon: "minus");
            var up = ActionButton(stepper, "Auction increase", ButtonKind.Secondary, null, null, w - 78, 24, 64, icon: "plus");
            var costs = Ui.Place(Ui.Shape(sheet, "Bid details", Shapes.Fill(14), Theme.Bg), 25, 328, w, 102);
            Ui.Icon(costs, "coin", 24, Theme.Muted, 14, 15);
            Ui.Line(costs, "입찰 후 사용 가능", 22, Theme.Muted, 48, 8, 192, 38);
            var balance = Ui.Line(costs, "", 24, Theme.Ink, w - 190, 8, 174, 38, true, TextAnchor.MiddleRight);
            balance.name = "Auction balance";
            Ui.Icon(costs, "users", 24, Theme.Muted, 14, 57);
            Ui.Line(costs, "영입 자리", 22, Theme.Muted, 48, 50, 174, 38);
            Ui.Line(costs, "1석 예약", 22, Theme.Ink, w - 210, 50, 194, 38, true, TextAnchor.MiddleRight);
            Ui.Line(sheet, "더 높은 입찰이 나오면 전액을 우편으로 돌려드려요.", 20, Theme.Muted, 25, 435, w, 32);
            var difference = Ui.Line(sheet, "", 20, Theme.Ink, 25, 466, w, 31, true);
            if (revised)
                Ui.Line(sheet, "현재가가 바뀌었어요. 새 가격을 확인해 주세요.", 20, Theme.Coral, 25, 496, w, 32, true);

            bool enough = amount - lot.Held <= currency;
            var accept = ActionButton(sheet, "입찰 확정", enough ? ButtonKind.Primary : ButtonKind.Blocked,
                "입찰하기", () => submit(amount), 25, height - 92, w, 72, "gavel");
            down.onClick.AddListener(() => { if (down.interactable) { amount -= step; Change(); } });
            up.onClick.AddListener(() => { if (up.interactable) { amount += step; Change(); } });
            Change();
            Animate();
            return overlay;

            void Change()
            {
                long hold = amount - lot.Held;
                long after = currency - hold;
                Amount = amount;
                value.text = amount.ToString("N0");
                minimum.text = amount == lot.minimumBid ? "최소 입찰가" : $"최소 입찰가 {lot.minimumBid:N0}";
                down.interactable = amount > lot.minimumBid;
                up.interactable = after >= step && amount <= long.MaxValue - step;
                down.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>().color = down.interactable ? Theme.Ink : Theme.Disabled;
                up.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>().color = up.interactable ? Theme.Ink : Theme.Disabled;
                balance.text = after < 0 ? $"{-after:N0} 모자라요" : after.ToString("N0");
                balance.color = after < 0 ? Theme.Coral : Theme.Ink;
                difference.text = lot.mine ? $"기존 입찰   {lot.Held:N0}    ·    추가 차액   {hold:N0}"
                    : $"사용 가능   {currency:N0}    ·    묶이는 재화   {hold:N0}";
                accept.interactable = after >= 0 && lot.CanBid;
                accept.GetComponentInChildren<Text>(true).text = revised ? "새 금액에 입찰하기" : $"{amount:N0}에 입찰하기";
            }
        }

        internal RectTransform Holding(Lot lot, UnityAction close)
        {
            var overlay = Overlay("내 입찰");
            var panel = Ui.Card(overlay, "Dialog");
            panel.sizeDelta = new Vector2(550, 340);
            Ui.Line(panel, $"내가 최고가 · {lot.name}", 28, Theme.Ink, 24, 20, 502, 48, true);
            Ui.Line(panel, $"묶인 재화   {lot.Held:N0} · 한 자리 예약 중", 24, Theme.Amber, 24, 76, 502, 46, true);
            Ui.Line(panel, "같은 아티스트에게 다시 입찰하면 차액만 묶여요.\n더 높은 입찰이 나오면 자리가 풀리고 전액이 우편으로 돌아와요.",
                20, Theme.Muted, 24, 132, 502, 94);
            ActionButton(panel, "닫기", ButtonKind.Secondary, "닫기", close, 24, 244, 502, 72);
            return overlay;
        }

        internal RectTransform Refunds(Refund[] items, UnityAction close, Action<Refund> claim)
        {
            const int pageSize = 4;
            int start = 0;
            var overlay = Overlay("반환 우편");
            var panel = Ui.Card(overlay, "Dialog");
            panel.sizeDelta = new Vector2(556, 570);
            Ui.Line(panel, $"경매 반환 우편   {items.Length}건", 26, Theme.Ink, 24, 14, 508, 48, true);
            Ui.Line(panel, "수령 기한이 없어요. 받으면 바로 입찰할 수 있어요.", 20, Theme.Muted, 24, 64, 508, 36);
            var list = Ui.Place(Ui.Node(panel, "Refund list"), 24, 112, 508, 348);
            var previous = ActionButton(panel, "이전", ButtonKind.Secondary, "이전", null, 24, 474, 108, 72);
            var next = ActionButton(panel, "다음", ButtonKind.Secondary, "다음", null, 144, 474, 108, 72);
            ActionButton(panel, "닫기", ButtonKind.Secondary, "닫기", close, 264, 474, 268, 72);
            previous.onClick.AddListener(() => Show(start - pageSize));
            next.onClick.AddListener(() => Show(start + pageSize));
            Show(0);
            return overlay;

            void Show(int offset)
            {
                if (offset < 0 || offset >= items.Length) return;
                start = offset;
                previous.interactable = offset > 0;
                next.interactable = offset + pageSize < items.Length;
                if (Application.isPlaying) ScreenKit.Clear(list);
                else while (list.childCount > 0) UnityEngine.Object.DestroyImmediate(list.GetChild(0).gameObject);
                for (int i = offset; i < Math.Min(items.Length, offset + pageSize); i++)
                {
                    var item = items[i];
                    float y = (i - offset) * 88;
                    Ui.Shrink(Ui.Line(list, item.name, 23, Theme.Ink, 0, y, 206, 72, true), 20);
                    Ui.Line(list, $"+{item.amount:N0}", 24, Theme.Teal, 212, y, 148, 72, true, TextAnchor.MiddleRight);
                    ActionButton(list, "Auction claim " + i, ButtonKind.Secondary, "받기", () => claim(item), 380, y, 128, 72);
                }
            }
        }

        internal RectTransform Sending(string message)
        {
            var overlay = Overlay("경매 처리");
            var panel = Ui.Card(overlay, "Dialog");
            panel.sizeDelta = new Vector2(530, 136);
            Ui.Line(panel, message, 24, Theme.Ink, 24, 16, 482, 104, true, TextAnchor.MiddleCenter);
            return overlay;
        }
    }
}
