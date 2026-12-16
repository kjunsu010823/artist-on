using System;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Facilities;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Recruit.PaidRecruitApi;
using static MusicTycoon.Features.Recruit.RecruitWidgets;

namespace MusicTycoon.Features.Recruit
{
    internal sealed class PaidRecruitView
    {
        private const float Gap = 16;
        private readonly RectTransform page;
        private readonly Action<int> sort;
        private readonly Action<Candidate> select, choose;
        private readonly UnityAction refresh, roster;
        private Text timer;

        internal PaidRecruitView(RectTransform page, Action<int> sort, Action<Candidate> select,
            Action<Candidate> choose, UnityAction refresh, UnityAction roster)
        {
            this.page = page;
            this.sort = sort;
            this.select = select;
            this.choose = choose;
            this.refresh = refresh;
            this.roster = roster;
        }

        internal void Countdown(int seconds)
        {
            if (timer != null) timer.text = $"무료 교체 {seconds / 60:00}:{seconds % 60:00}";
        }

        internal long Draw(Vector2 size, Board board, int filter, long selection, string notice,
            bool busy, UnityAction reload, bool flip)
        {
            timer = null;
            float w = size.x, h = size.y;
            bool wide = w > h && w > 960;
            float top = wide ? 98 : 174;
            if (board == null)
            {
                if (busy && string.IsNullOrEmpty(notice)) return selection;
                if (busy)
                    for (int i = 0; i < 3; i++)
                    {
                        float cw = wide ? (w - 40 - Gap * 2) / 3 : w - 40;
                        float ch = wide ? h - top - 20 : Mathf.Min(262, (h - top - 56) / 3);
                        Ui.Place(Ui.Shape(page, "Loading", Shapes.Fill(18), Theme.Raised),
                            20 + (wide ? i * (cw + Gap) : 0), top + (wide ? 0 : i * (ch + Gap)), cw, ch);
                    }
                Ui.Line(page, notice, 24, Theme.Ink, 20, busy ? 8 : h / 2 - 92, w - 40, 80, false, TextAnchor.MiddleCenter);
                if (!busy) Ui.Place(Ui.Button(page, "후보 다시 확인", ButtonKind.Secondary, "후보 다시 확인",
                    click: reload), (w - 240) / 2, h / 2, 240, 72);
                return selection;
            }

            Tools(board, w, wide, filter);
            if (board.Full)
            {
                string full;
                if (board.reserved > 0)
                    full = $"자리가 없어요. 경매에 {board.reserved}자리 예약 중이에요.";
                else if (board.CanExpand)
                    full = "기획실을 넓히면 더 영입할 수 있어요.";
                else if (board.capacity == board.maxCapacity)
                    full = $"기획실 최대 정원({board.capacity}명)에 도달했어요.";
                else
                    full = "기획실 정원이 가득 찼어요."; // Older servers omit maxCapacity.
                Ui.Line(page, full, 20, Theme.Coral, 20, top, w - (board.CanExpand ? 226 : 40), 60, true);
                if (board.CanExpand)
                    Ui.Place(Ui.Button(page, "시설 개선", ButtonKind.Primary, "시설 개선", "upgrade",
                        click: () => FacilitiesScreen.OpenFor("OFFICE"), height: 60), w - 196, top, 176, 60);
                top += 80;
            }
            if (!string.IsNullOrEmpty(notice))
            {
                Ui.Line(page, notice, 20, Theme.Teal, 20, top, w - 40, 36, true, TextAnchor.MiddleCenter);
                top += 44;
            }
            if (board.items.Length == 0)
            {
                Ui.Icon(page, "users", 60, Theme.Muted, w / 2 - 30, (h + top) / 2 - 72);
                Ui.Line(page, "지금은 영입할 후보가 없어요.", 24, Theme.Muted,
                    20, (h + top) / 2, w - 40, 44, false, TextAnchor.MiddleCenter);
                return 0;
            }

            var items = board.items;
            if (filter > 0 && filter <= items[0].skills.Length)
            {
                string code = items[0].skills[filter - 1].code;
                items = items.OrderByDescending(c => c.skills.OrderByDescending(s => s.exp).First().code == code)
                    .ThenByDescending(c => c.skills.FirstOrDefault(s => s.code == code)?.exp ?? 0).ToArray();
            }
            if (!Array.Exists(items, c => c.id == selection && !c.recruited))
                selection = (items.FirstOrDefault(c => !c.recruited) ?? items[0]).id;

            float width = wide ? (w - 40 - Gap * 2) / 3 : w - 40;
            float height = wide ? h - top - 20 : Mathf.Min(262, (h - top - 20 - 2 * Gap) / 3);
            for (int i = 0; i < items.Length; i++)
            {
                var card = Card(board, items[i], selection == items[i].id, busy, wide,
                    20 + (wide ? i * (width + Gap) : 0), top + (wide ? 0 : i * (height + Gap)), width, height);
                if (flip && Application.isPlaying) Flip(card, i * .1f);
            }
            float end = top + (height + Gap) * items.Length;
            if (!wide && h - end >= 46)
                Ui.Line(page, board.Full ? "세션 보기에서 후보의 실력을 확인할 수 있어요"
                    : "후보의 버튼을 누르면 여섯 세션을 확인할 수 있어요", 20, Theme.Muted,
                    20, end, w - 40, 42, false, TextAnchor.MiddleCenter);
            return selection;
        }

        private void Tools(Board board, float w, bool wide, int filter)
        {
            float y = wide ? 15 : 98;
            var count = Ui.Chip(page, $"명단 {board.ownedCount + board.reserved} / {board.capacity}",
                board.Full ? Theme.Coral : Theme.Ink, "users");
            count.name = "명단";
            float cw = Mathf.Max(136, count.sizeDelta.x);
            float walletWidth = Mathf.Max(127, 62 + board.balance.ToString("N0").Length * 14);
            Ui.Place(count, wide ? w - 260 - walletWidth - cw : 20, wide ? -62 : y + 10, cw, 40);
            // The shared HUD is drawn after the page. Only the landscape roster shortcut sits on that row.
            if (wide)
            {
                var layer = count.gameObject.AddComponent<Canvas>();
                layer.overrideSorting = true;
                layer.sortingOrder = 1;
                count.gameObject.AddComponent<GraphicRaycaster>();
            }
            Ui.Touch(count, roster).GetComponent<Image>().raycastPadding = new Vector4(0, -18, 0, -18);

            var clock = Ui.Chip(page, "무료 교체 00:00", Theme.Teal, "clock");
            Ui.Place(clock, w - 408, y + 10, 189, 40);
            timer = clock.GetComponentInChildren<Text>();
            var change = Ui.Button(page, "지금 교체",
                board.Full || board.balance < board.refreshCost ? ButtonKind.Blocked : ButtonKind.Secondary,
                "지금 교체", board.Full || board.balance < board.refreshCost ? "lock" : "coin",
                board.refreshCost.ToString("N0"), refresh, height: 60);
            change.GetComponentInChildren<Text>().fontSize = 20;
            Ui.Place(change, w - 208, y, 188, 60);

            if (board.items.Length == 0) return;
            var skills = board.items[0].skills;
            bool compact = w < 1300;
            float span = wide ? Mathf.Min(864, w - 440) : w - 40;
            var tabs = Ui.Shape(page, "Sessions", Shapes.Fill(16), Theme.Surface).rectTransform;
            Ui.Place(tabs, 20, 8, span, 74);
            float step = (span - 14) / (skills.Length + 1);
            for (int i = 0; i <= skills.Length; i++)
            {
                int index = i;
                bool active = i == filter;
                string name = i == 0 ? "전체" : skills[i - 1].name;
                var tab = Ui.Node(tabs, name);
                Ui.Place(tab, 7 + i * step, 7, step, 60);
                var hit = Ui.Touch(tab, () => sort(index)).GetComponent<Image>();
                float pad = Mathf.Min(0, (step - 82) / 2);
                hit.raycastPadding = new Vector4(pad, -8, pad, -8);
                if (active)
                {
                    Ui.Fill(Ui.Shape(tab, "Underline", Shapes.Fill(12), Theme.Amber).rectTransform, 1, 0, 1);
                    Ui.Fill(Ui.Shape(tab, "Selected", Shapes.Fill(12), Theme.Raised).rectTransform, 1, 0, 1, 4);
                }
                var ink = active ? Theme.Ink : Theme.Muted;
                if (i == 0)
                    Ui.Line(tab, name, 24, ink, 0, 0, step, 60, true, TextAnchor.MiddleCenter);
                else
                {
                    float size = compact ? 30 : 24;
                    float x = (step - size) / 2;
                    if (!compact)
                    {
                        var label = Ui.Line(tab, name, 24, ink, 0, 0, step - 30, 60, true);
                        if (label.preferredWidth + 34 > step) label.fontSize = 20;
                        x = Mathf.Max(0, (step - 30 - label.preferredWidth) / 2);
                        Ui.Place(label, x + 30, 0, step - x - 30, 60);
                    }
                    Ui.Icon(tab, SessionIcon(name), size, ink, x, (60 - size) / 2);
                }
            }
        }

        private RectTransform Card(Board board, Candidate item, bool selected, bool busy, bool wide,
            float x, float y, float w, float h)
        {
            var root = Ui.Place(Ui.Node(page, item.name), x, y, w, h);
            var target = Ui.Fill(Ui.Node(root, "세션 상세"));
            var button = Ui.Touch(target, () => select(item));
            button.interactable = !busy;
            var face = Ui.Fill(Ui.Card(target, "Candidate", selected));
            var press = target.gameObject.AddComponent<Press>();
            press.Face = face;
            press.Depth = 0;
            float artWidth = wide ? w : Mathf.Min(w * .35f, h * .86f);
            float artHeight = wide ? Mathf.Min(h * .53f, h - 188) : h;
            var portrait = Ui.Portrait(face, Portraits.Find(item.name), 16);
            Ui.Place(portrait, 3, 3, artWidth - 6, artHeight - 6);
            portrait.GetComponentInChildren<Picture>().RoundBottom = !wide;
            Ui.Place(Grade(face, item.potentialGrade), 13, 12, 93, 36);

            float start = (wide ? 0 : artWidth) + 19;
            float span = w - start - 19;
            float top = (wide ? artHeight : 0) + 9;
            var skills = item.skills.OrderByDescending(s => s.exp).ToArray();
            Ui.Shrink(Ui.Line(face, item.name, 26, Theme.Ink, start, top, span - 132, 40, true), 20);
            var lead = Ui.Line(face, skills[0].name, 24, Theme.Teal, w - 120, top, 101, 40,
                true, TextAnchor.MiddleRight);
            Ui.Icon(face, SessionIcon(skills[0].name), 24, Theme.Teal, w - 49 - lead.preferredWidth, top + 8);
            Ui.Place(Ui.Ranks(face, skills[0].rank), start, top + 60, 92, 8);
            Ui.Line(face, Rank(skills[0].rank), 20, Theme.Muted, start + 101, top + 46, 48, 36);
            Ui.Line(face, "다음 " + skills[1].name, 20, Theme.Muted, start + 149, top + 46, span - 149, 36,
                false, TextAnchor.MiddleRight);

            string caption = "영입하기", icon = "coin", value = item.cost.ToString("N0");
            var kind = selected ? ButtonKind.Primary : ButtonKind.Secondary;
            if (item.recruited)
            {
                var ribbon = Ui.Shape(face, "Recruited", Shapes.Fill(10), Theme.Amber);
                Ui.Place(ribbon, 12, artHeight - 54, artWidth - 24, 40);
                Ui.Fill(Ui.Label(ribbon.transform, "영입했어요", 22, Theme.AmberInk, true,
                    TextAnchor.MiddleCenter).rectTransform);
                (kind, caption, icon, value) = (ButtonKind.Secondary, "영입 완료", "check", null);
            }
            else if (board.Full)
                (kind, caption, icon, value) = (ButtonKind.Secondary, "세션 보기", "info", null);
            else if (board.agencyLevel < item.requiredLevel || board.balance < item.cost)
            {
                caption = board.agencyLevel < item.requiredLevel ? $"기획사 Lv.{item.requiredLevel} 필요"
                    : $"{item.cost - board.balance:N0} 모자라요";
                (kind, icon, value) = (ButtonKind.Blocked, "lock", null);
            }
            var action = Ui.Button(face, "영입하기", kind, caption, icon, value, () => choose(item), height: 64);
            action.interactable = !busy && !item.recruited;
            Ui.Place(action, start, h - 80, span, 64);
            return root;
        }

        internal RectTransform Contract(Board board, Candidate item, UnityAction cancel, UnityAction sign,
            string notice = null) => RecruitContract.Show(board, item, cancel, sign, notice);

        private static RectTransform Dialog(string title, float height, UnityAction close, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            overlay.gameObject.AddComponent<BackKey>().Pressed = () => close();
            var backdrop = Ui.Fill(Ui.Node(overlay, "Backdrop"));
            Ui.Touch(backdrop, close).GetComponent<Image>().color = Theme.Alpha(Theme.Bg, .8f);
            panel = Ui.Card(overlay, "Dialog", radius: 26);
            panel.sizeDelta = new Vector2(540, height);
            panel.gameObject.AddComponent<Image>().color = Color.clear;
            return overlay;
        }

        internal RectTransform RefreshOffer(Board board, UnityAction cancel, UnityAction confirm, string notice)
        {
            var overlay = Dialog("후보 교체", 322, cancel, out var panel);
            Ui.Line(panel, "후보를 지금 교체할까요?", 30, Theme.Ink, 24, 14, 492, 52, true);
            Ui.Line(panel, notice ?? "새 후보 3명을 불러와요.\n이미 영입한 아티스트는 명단에 남아요.",
                22, notice == null ? Theme.Muted : Theme.Coral, 24, 75, 492, 74);
            Ui.Line(panel, $"비용 {board.refreshCost:N0}   ·   잔액 {board.balance:N0} → {board.balance - board.refreshCost:N0}",
                24, Theme.Amber, 24, 158, 492, 46, true);
            Ui.Place(Ui.Button(panel, "취소", ButtonKind.Secondary, "취소", click: cancel), 24, 226, 208, 72);
            Ui.Place(Ui.Button(panel, "교체 확정", ButtonKind.Primary, "교체 확정", click: confirm), 244, 226, 272, 72);
            return overlay;
        }

        internal RectTransform Roster(Board board, UnityAction close)
        {
            float h = 128 + 54 * board.roster.Length;
            var overlay = Dialog("보유 명단", h, close, out var panel);
            Ui.Line(panel, $"보유 아티스트   {board.ownedCount} / {board.capacity}", 28, Theme.Ink, 24, 18, 400, 56, true);
            var dismiss = Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close", click: close,
                width: 64, height: 64);
            dismiss.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);
            Ui.Place(dismiss, 450, 14, 64, 64);
            for (int i = 0; i < board.roster.Length; i++)
            {
                var artist = board.roster[i];
                float y = 85 + i * 54;
                Ui.Place(Ui.Portrait(panel, Portraits.Find(artist.name)), 24, y, 48, 48);
                Ui.Line(panel, artist.name, 24, Theme.Ink, 88, y, 292, 48);
                Ui.Place(Grade(panel, artist.potentialGrade), 421, y + 6, 93, 36);
            }
            if (board.reserved > 0)
                Ui.Line(panel, $"경매 최고 입찰로 {board.reserved}자리 예약 중", 20, Theme.Coral, 24, h - 42, 492, 34);
            return overlay;
        }
    }
}
