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
                foreach (var price in prices) price.color = Color.Lerp(Theme.Ink, Theme.Coral, Mathf.Sin(Mathf.PI * phase));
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

            bool wide = size.x >= 940 && size.x > size.y;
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
            float cw = wide ? (w - 16 * (lots.Length - 1)) / lots.Length : w;
            float ch = wide ? height : (height - 16 * (lots.Length - 1)) / lots.Length;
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
            bool first = data.ownedCount == 0;
            bool full = data.ownedCount >= data.capacity;
            const float h = 96;
            var strip = Ui.Place(Ui.Card(page, "Auction round"), 20, 10, w, h);
            float right = w - 14;
            ActionButton(strip, "새로고침", ButtonKind.Secondary, null, refresh, right - 82, 16, 82, icon: "replay");
            right -= 96;
            if (data.refunds.Length > 0)
            {
                bool small = w < 670 && (data.held > 0 || !open);
                float width = small ? 90 : 150;
                ActionButton(strip, "Auction refunds", ButtonKind.Sound, small ? null : "반환", refunds,
                    right - width, 16, width, icon: "mail", value: data.refunds.Length.ToString("N0"));
                right -= width + 14;
            }
            if (open && data.held > 0)
            {
                string heldLabel = right < 410 ? $"{data.held:N0}" : $"묶인 재화   {data.held:N0}";
                var amount = Ui.Chip(strip, heldLabel, Theme.Amber, "lock");
                amount.name = "Auction held";
                right -= amount.sizeDelta.x;
                Ui.Place(amount, right, 28, amount.sizeDelta.x, 40);
                Ui.Touch(amount, held).GetComponent<Image>().raycastPadding = new Vector4(0, -21, 0, -21);
                right -= 18;
            }
            if (open && right >= (wide ? 700 : 340))
            {
                right -= 142;
                Ui.Icon(strip, "users", 22, Theme.Muted, right, 37);
                Ui.Line(strip, $"명단 {data.ownedCount}/{data.capacity}", 21, Theme.Muted, right + 30, 28, 112, 40, true);
            }
            Ui.Line(strip, open ? "마감까지" : "다음 개장까지", 20, Theme.Muted, 22, 9, 170, 30);
            timer = Ui.Line(strip, "", open ? 44 : 38, Theme.Ink, 20, 35, open ? 158 : 212, 52, font: Theme.Display);
            timer.name = "Auction clock";
            float next = h + 26;
            if (!open)
            {
                string when = $"{data.nextOpen} 개장  (한국 시간)";
                if (right > 425)
                    Ui.Shrink(Ui.Line(strip, when, 23, Theme.Ink, 234, 26, right - 238, 44, false, TextAnchor.MiddleRight), 20);
                else
                {
                    Ui.Line(page, when, 20, Theme.Ink, 20, next, w, 32, false, TextAnchor.MiddleCenter);
                    next += 34;
                }
                Ui.Line(page, preview || data.lots.Length == 0 ? "다음 출품" : "지난 결과",
                    27, Theme.Ink, 24, next, 160, 60, true);
                if (data.preview?.Length > 0 && data.lots.Length > 0)
                    ActionButton(page, "Auction results", ButtonKind.Secondary, preview ? "지난 결과 보기" : "다음 출품",
                        toggle, w - 178, next, 198, 60);
                next += 74;
            }
            else
            {
                // 가로 화면은 남은 시간과 규칙을 한 줄에 표시하고 세로 화면은 시계와 조작 항목을 유지한다.
                if (right >= 550)
                {
                    float span = right - 208;
                    var bar = Ui.Bar(strip, 1, Theme.Teal, 8);
                    Ui.Place(bar, 180, 25, span, 8);
                    progress = (RectTransform)bar.transform.GetChild(0);
                    string rule = data.rollingMode?"새 호가마다 20초 초기화 · 회차당 1명 영입":$"마감 전 30초 내 입찰 시 30초 연장  ({data.extendCount}/5)";
                    Ui.Shrink(Ui.Line(strip, notice ?? rule, 21, notice == null ? Theme.Muted : Theme.Teal, 180, 40, span, 42), 20);
                    notice = null;
                }
                if (first || full)
                {
                    string action = first ? "영입하러 가기" : "시설 개선";
                    Ui.Shrink(Ui.Line(page, first ? "첫 멤버를 영입하면 참여할 수 있어요" : "기획실 자리가 없어요",
                        22, Theme.Ink, 20, next, w - 214, 64, true), 20);
                    ActionButton(page, action, ButtonKind.Primary, action,
                        first ? () => UIRouter.Open("Recruit") : () => FacilitiesScreen.OpenFor("OFFICE"), w - 180, next, 200);
                    next += 76;
                }
                else if (data.held > 0 && notice == null)
                {
                    Ui.Line(page, "한 번에 한 명만 입찰할 수 있어요", 21, Theme.Ink, 20, next - 6, w, 34, false, TextAnchor.MiddleCenter);
                    next += 36;
                }
            }
            if (notice != null)
            {
                Ui.Shrink(Ui.Line(page, notice, 20, Theme.Teal, 20, next - 6, w, 36, true, TextAnchor.MiddleCenter), 20);
                next += 36;
            }
            return next;
        }

        private void Card(Board board, Lot lot, int index, float x, float y, float w, float h, bool wide,
            bool preview, bool busy, bool primary)
        {
            bool open = board.Open;
            var panel = Ui.Place(Ui.Card(page, "Auction lot " + index), x, y, w, h);
            bool tall = !wide && h >= (open ? 310 : 230);
            float pad = tall ? 24 : 16;
            float artW = wide ? w : Mathf.Min(w * .416f, h * .95f);
            bool stackedRole = wide && w < 370;
            float artH = wide ? h - (open ? 224 : 136) - (stackedRole ? 46 : 0) : h;
            var art = Ui.Place(Ui.Portrait(panel, Portraits.Find(lot.name), 18), 0, 0, artW, artH);
            var portrait = art.GetComponentInChildren<Picture>();
            portrait.RoundBottom = !wide;
            if (portrait.Texture == null)
            {
                var shade = portrait.gameObject.AddComponent<VerticalGradient>();
                shade.Top = Color.white;
                shade.Bottom = Theme.Muted;
            }
            string status = preview ? null : lot.status == "WAITING" ? "다음 순서" : lot.status != "OPEN" ? (lot.status == "SOLD" ? lot.mine ? "낙찰 성공" : "낙찰" : "유찰")
                : lot.mine ? "내가 최고가예요" : lot.outbid ? "최고가 갱신" : null;
            if (status != null)
            {
                var color = lot.mine ? Theme.Amber : lot.outbid ? Theme.Coral : Theme.Ink;
                var tag = Ui.Chip(art, status, color);
                Ui.Place(tag, 12, artH - 52, tag.sizeDelta.x, 40);
            }
            if (lot.mine)
            {
                Ui.Fill(Ui.Shape(panel, "Leading", Shapes.Ring(18, 3), Theme.Amber).rectTransform);
                if (!open) glow = Ui.Fill(Ui.Shape(panel, "Win glow", Shapes.Fill(18), Color.clear).rectTransform).GetComponent<Image>();
            }

            float left = wide ? pad : artW + pad;
            float span = w - left - pad;
            float top = wide ? artH + 10 : tall ? 24 : open ? 8 : (h - 112) / 2;
            bool grade = !string.IsNullOrEmpty(lot.potentialGrade);
            if (grade) Ui.Place(RecruitWidgets.Grade(panel, lot.potentialGrade), left + span - 96, top + 3, 96, 36);
            string role = tall || stackedRole || !open ? $"{lot.session} · {RecruitWidgets.Rank(lot.rank)}" : lot.session;
            var session = Ui.Line(panel, role, 22, Theme.Teal, left, top, span, 42, true);
            float roleWidth = Mathf.Min(session.preferredWidth + 3, span - 32);
            float nameWidth = span - (grade ? 106 : 0);
            bool ownRow = tall || stackedRole;
            float roleX = ownRow ? left : left + nameWidth - roleWidth - 30;
            float roleY = ownRow ? top + 46 : top;
            if (!ownRow) nameWidth = roleX - left - 8;
            Ui.Shrink(Ui.Line(panel, lot.name, tall ? 34 : 30, Theme.Ink, left, top, nameWidth, 42, true), 20);
            Ui.Icon(panel, RecruitWidgets.SessionIcon(lot.session), 23, Theme.Teal, roleX, roleY + 9);
            Ui.Place(session.rectTransform, roleX + 29, roleY, roleWidth, 42);

            bool starting = preview || !lot.hasBid;
            string title = starting ? "시작가" : open ? "현재가" : "낙찰가";
            long price = starting ? lot.startPrice : lot.currentPrice;
            bool compare = open && !starting && lot.minimumBid > 0;
            Text amount;
            if (tall)
            {
                float mid = open ? (h - 92 + top + 90) * .5f : (h + top + 84) * .5f;
                Ui.Place(Ui.Shape(panel, "Divider", null, Theme.LineStrong, Image.Type.Simple), left, top + 98, span, 1);
                amount = PriceLine(title, price, mid - (compare ? 42 : 20), compare ? Theme.Ink : Theme.Amber);
                if (compare) PriceLine("최소 입찰가", lot.minimumBid, mid + 8, Theme.Amber);
            }
            else
            {
                float row = roleY + 48;
                float width = compare ? (span - 16) / 2 : span;
                amount = PriceColumn(title, price, left, width, row, compare ? Theme.Ink : Theme.Amber);
                if (compare) PriceColumn("최소 입찰가", lot.minimumBid, left + width + 16, width, row, Theme.Amber);
            }
            if (!open) return;
            if (changed.Contains(lot.id)) prices.Add(amount);
            string caption = lot.mine ? "입찰가 올리기" : lot.outbid ? "다시 입찰" : starting ? "첫 입찰" : "입찰하기";
            float buttonHeight = tall ? 78 : h < 206 ? 58 : 68;
            float buttonY = h - buttonHeight - (tall ? 22 : 14);
            if (!lot.CanBid)
            {
                // 전체 경매 회차 제한의 이유와 이동 버튼은 상단에 표시하므로 세 카드에 반복해서 표시하지 않는다.
                if (board.ownedCount == 0 || board.ownedCount >= board.capacity) return;
                long shortage = lot.minimumBid - lot.Held - board.currency;
                caption = board.held > 0 && !lot.mine ? "다른 입찰 진행 중" : shortage > 0 ? $"{shortage:N0} 모자라요" : lot.blockedReason;
                Ui.Shrink(Ui.Line(panel, caption, 22, Theme.Muted, left, buttonY, span, buttonHeight, true, TextAnchor.MiddleCenter), 20);
                return;
            }
            var kind = busy ? ButtonKind.Blocked : primary ? ButtonKind.Primary : ButtonKind.Secondary;
            ActionButton(panel, "Auction bid " + index, kind, caption, () => bid(index), left, buttonY, span, buttonHeight);

            Text PriceLine(string label, long value, float at, Color color)
            {
                Ui.Line(panel, label, 21, Theme.Muted, left, at, 112, 44);
                return Ui.Shrink(Ui.Line(panel, value.ToString("N0"), 34, color, left + 116, at, span - 116, 44, true,
                    TextAnchor.MiddleRight), 20);
            }

            Text PriceColumn(string label, long value, float at, float width, float row, Color color)
            {
                Ui.Line(panel, label, 20, Theme.Muted, at, row, width, 28);
                return Ui.Shrink(Ui.Line(panel, value.ToString("N0"), 32, color, at, row + 25, width, 40, true), 20);
            }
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
            UnityAction close, Action<long> submit, long previousAmount, bool rolling=false)
        {
            var overlay = Overlay("입찰 확인");
            var safe = Ui.Fill(Ui.Node(overlay, "Bid safe area"));
            safe.anchorMin = page.anchorMin;
            safe.anchorMax = page.anchorMax;
            wideSheet = page.rect.width > page.rect.height + Theme.Hud;
            float width = wideSheet ? Mathf.Min(584, page.rect.width) : page.rect.width;
            float height = wideSheet ? page.rect.height + Theme.Hud : Mathf.Min(690, page.rect.height + Theme.Hud);
            sheet = Ui.Card(safe, "Bid panel");
            sheet.anchorMin = sheet.anchorMax = sheet.pivot = new Vector2(1, 0);
            sheet.sizeDelta = new Vector2(width, height);
            sheetAt = Time.unscaledTime;
            const float pad = 24;
            float w = width - 2 * pad;
            bool compact = height < 690;
            Ui.Place(Ui.Portrait(sheet, Portraits.Find(lot.name)), pad, 24, 86, 86);
            Ui.Shrink(Ui.Line(sheet, lot.name, 32, Theme.Ink, 130, 22, w - 330, 44, true), 20);
            Ui.Shrink(Ui.Line(sheet, lot.session + " · " + RecruitWidgets.Rank(lot.rank), 22, Theme.Teal, 130, 68, w - 330, 38, true), 20);
            ActionButton(sheet, "닫기", ButtonKind.Secondary, null, close, width - 88, 32, 64, icon: "close");
            Ui.Line(sheet, "마감까지", 20, Theme.Muted, width - 248, 22, 130, 32, false, TextAnchor.MiddleRight);
            dialogClock = Ui.Line(sheet, $"{remaining / 60:00}:{remaining % 60:00}", 37, remaining <= 60 ? Theme.Coral : Theme.Ink,
                width - 248, 54, 130, 48, false, TextAnchor.MiddleRight, Theme.Display);
            dialogClock.name = "Bid clock";

            long amount = rolling?lot.minimumBid:Math.Max(previousAmount, lot.minimumBid);
            long step = lot.bidStep > 0 ? lot.bidStep : Math.Max(50, lot.minimumBid - lot.currentPrice);
            float top = compact ? 118 : 140;
            Ui.Line(sheet, "입찰 금액", 25, Theme.Ink, pad, top, 126, 40, true);
            string basePrice = lot.hasBid ? $"현재가  {lot.currentPrice:N0}" : $"시작가  {lot.startPrice:N0}";
            Ui.Shrink(Ui.Line(sheet, basePrice, 22, Theme.Muted, pad + 130, top, w - 130, 40, false, TextAnchor.MiddleRight), 20);
            top += 48;
            var stepper = Ui.Place(Ui.Shape(sheet, "Offer", Shapes.Fill(14), Theme.Bg), pad, top, w, 112);
            var value = Ui.Shrink(Ui.Line(stepper, "", 50, Theme.Amber, 98, 7, w - 196, 62, true, TextAnchor.MiddleCenter, Theme.Display), 22);
            value.name = "Auction amount";
            Ui.Shrink(Ui.Line(stepper, rolling?(lot.hasBid?"다음 호가 · 5% 인상":"시작가 입찰"):$"최소 {lot.minimumBid:N0}  ·  {step:N0} 단위", 20, Theme.Muted,
                98, 68, w - 196, 33, false, TextAnchor.MiddleCenter), 18);
            var down = ActionButton(stepper, "Auction decrease", ButtonKind.Secondary, null, null, 14, 18, 76, 76, icon: "minus");
            var up = ActionButton(stepper, "Auction increase", ButtonKind.Secondary, null, null, w - 90, 18, 76, 76, icon: "plus");
            top += compact ? 124 : 134;
            float line = compact ? 40 : 48;
            var costs = Ui.Place(Ui.Node(sheet, "Bid details"), pad, top, w, line * 3 + 12);
            // 같은 경매 대상에 추가 입찰할 때는 사용 가능 잔액에서 차액만 차감한다.
            Ui.Line(costs, "사용 가능", 22, Theme.Muted, 0, 0, 150, line);
            Ui.Shrink(Ui.Line(costs, currency.ToString("N0"), 24, Theme.Ink, 158, 0, w - 158, line, true, TextAnchor.MiddleRight), 20);
            var difference = Ui.Shrink(Ui.Line(costs, "", 22, Theme.Muted, 0, line, w / 2, line, false, TextAnchor.MiddleLeft), 20);
            var holdValue = Ui.Shrink(Ui.Line(costs, "", 24, Theme.Ink, w / 2, line, w / 2, line, true, TextAnchor.MiddleRight), 20);
            Ui.Place(Ui.Shape(costs, "Divider", null, Theme.LineStrong, Image.Type.Simple), 0, line * 2 + 5, w, 1);
            Ui.Line(costs, "입찰 후 잔액", 23, Theme.Ink, 0, line * 2 + 12, 148, line, true);
            var balance = Ui.Shrink(Ui.Line(costs, "", 28, Theme.Teal, 156, line * 2 + 12, w - 156, line, true, TextAnchor.MiddleRight), 20);
            balance.name = "Auction balance";
            top += line * 3 + (compact ? 18 : 24);
            Ui.Shrink(Ui.Line(sheet, rolling?"영입 자리 1석을 예약해요.\n역전 시 예산으로 즉시 반환돼요.":"영입 자리 1석을 예약해요.\n더 높은 입찰이 나오면 전액을 우편으로 돌려드려요.",
                20, Theme.Muted, pad, top, w, 60), 20);
            if (revised)
                Ui.Shrink(Ui.Line(sheet, "현재가가 바뀌었어요. 새 금액을 확인해 주세요.", 20, Theme.Coral,
                    pad, top + 58, w, 34, true), 20);

            bool enough = amount - lot.Held <= currency;
            var accept = ActionButton(sheet, "입찰 확정", enough ? ButtonKind.Primary : ButtonKind.Blocked,
                "입찰하기", () => submit(amount), pad, height - 96, w, 76);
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
                down.interactable = !rolling && amount > lot.minimumBid;
                up.interactable = !rolling && after >= step && amount <= long.MaxValue - step;
                down.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>().color = down.interactable ? Theme.Ink : Theme.Disabled;
                up.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>().color = up.interactable ? Theme.Ink : Theme.Disabled;
                balance.text = after < 0 ? $"{-after:N0} 모자라요" : after.ToString("N0");
                balance.color = after < 0 ? Theme.Coral : Theme.Teal;
                difference.text = lot.mine ? $"기존 입찰   {lot.Held:N0}" : "입찰 예치금";
                holdValue.text = lot.mine ? $"추가 차액   {hold:N0}" : $"-{hold:N0}";
                accept.interactable = after >= 0 && lot.CanBid;
                accept.GetComponentInChildren<Text>(true).text = after < 0 ? "재화 부족" : revised ? "새 금액에 입찰하기" : $"{amount:N0}에 입찰하기";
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
