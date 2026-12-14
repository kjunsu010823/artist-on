using System;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Recruit.PaidRecruitApi;

namespace MusicTycoon.Features.Recruit
{
    internal sealed class PaidRecruitView
    {
        private const float Gap = 12;
        private static readonly Color Mint = new Color32(115, 218, 193, 255);
        private static readonly Color[] Stages =
        {
            new Color32(43, 76, 76, 255), new Color32(80, 56, 77, 255), new Color32(46, 63, 92, 255)
        };
        private static readonly string[] Ranks = { "입문", "실무", "숙련", "전문" };
        private readonly RectTransform page;
        private readonly HubWidgets ui = new ScreenKit().Ui;
        private readonly Func<string, Texture2D> portrait;
        private readonly Action<int> sort;
        private readonly Action<Candidate> choose;
        private readonly UnityAction refresh, roster;
        private Text timer;

        internal PaidRecruitView(RectTransform page, Func<string, Texture2D> portrait, Action<int> sort,
            Action<Candidate> choose, UnityAction refresh, UnityAction roster)
        {
            this.page = page;
            this.portrait = portrait;
            this.sort = sort;
            this.choose = choose;
            this.refresh = refresh;
            this.roster = roster;
        }

        private Text Label(Transform parent, string copy, int fontSize, Color color, float x, float y,
            float width, float height, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = ui.Text(parent, "Label", copy, fontSize, color, align);
            label.supportRichText = false;
            Place(label.rectTransform, x, y, width, height);
            return label;
        }

        private Button ActionButton(Transform parent, string caption, Color bg, Color ink, UnityAction action,
            float x, float y, float width, float height, bool enabled = true)
        {
            var button = ui.CaptionButton(parent, caption, caption, bg, ink, action, out var text);
            text.supportRichText = false;
            button.interactable = enabled;
            Place((RectTransform)button.transform, x, y, width, height);
            return button;
        }

        internal void Countdown(int seconds)
        {
            if (timer != null) timer.text = $"무료 교체까지   {seconds / 60:00}:{seconds % 60:00}";
        }

        internal void Draw(Vector2 size, Board board, int filter, string notice, bool busy, UnityAction reload)
        {
            float w = size.x - Gap * 2;
            float h = size.y;
            bool wide = w > h && w > 960;
            Label(page, "일반 영입", 30, Ink, Gap, 8, w - 372, 50);
            ActionButton(page, "기획실로", Control, Ink, () => UIRouter.Close(), Gap + w - 124, 8, 124, 50);
            if (board == null)
            {
                Label(page, notice, 23, Ink, Gap, h / 2 - 72, w, 60, TextAnchor.MiddleCenter);
                if (!busy)
                    ActionButton(page, "후보 다시 확인", Selected, Accent, reload, (size.x - 220) / 2, h / 2, 220, 58);
                return;
            }

            Label(page, $"기획사 Lv.{board.agencyLevel}", 20, Muted, Gap + w - 398, 8, 116, 50, TextAnchor.MiddleRight);
            ActionButton(page, $"명단  {board.ownedCount} / {board.capacity}", Panel, board.Full ? Accent : Mint,
                roster, Gap + w - 270, 8, 136, 50, !busy);

            float toolsWidth = wide ? 412 : w;
            float toolsY = wide ? 68 : 128;
            timer = Label(page, "", 21, Mint, Gap + w - toolsWidth, toolsY, toolsWidth - 203, 50, TextAnchor.MiddleCenter);
            ActionButton(page, $"즉시 교체   {board.refreshCost}", Selected, Accent, refresh, Gap + w - 192,
                toolsY, 192, 50, !busy && !board.Full && board.balance >= board.refreshCost);

            float top = toolsY + 62;
            if (board.items.Length > 0)
            {
                var sessions = board.items[0].skills;
                float chip = ((wide ? w - toolsWidth - Gap : w) + 5) / (sessions.Length + 1);
                for (int i = 0; i <= sessions.Length; i++)
                {
                    int index = i;
                    bool active = i == filter;
                    string name = i == 0 ? "전체" : sessions[i - 1].name;
                    ActionButton(page, name, active ? Accent : Control, active ? CanvasColor : Ink,
                        () => sort(index), Gap + chip * i, 68, chip - 5, 50, !busy);
                }

                var items = board.items;
                if (filter > 0)
                {
                    string code = sessions[filter - 1].code;
                    items = items.OrderByDescending(c => c.skills.First(s => s.code == code).exp).ToArray();
                }
                float width = wide ? (w - 2 * Gap) / 3 : w;
                float height = (h - top - 78 - (wide ? 0 : 2 * Gap)) / (wide ? 1 : 3);
                for (int i = 0; i < items.Length; i++)
                    Card(board, items[i], filter == 0 ? null : sessions[filter - 1].code,
                        Gap + (wide ? i * (width + Gap) : 0), top + (wide ? 0 : i * (height + Gap)),
                        width, height, busy);
            }
            else Label(page, "지금은 영입할 후보가 없어요.", 24, Muted, Gap, top, w, h - top - 78, TextAnchor.MiddleCenter);

            if (string.IsNullOrEmpty(notice))
                notice = board.reserved > 0 ? $"경매 최고 입찰로 {board.reserved}자리가 예약됐어요."
                    : board.Full ? "정원이 찼어요. 기획실을 개선해 주세요."
                    : board.balance < board.refreshCost ? "즉시 교체에 필요한 재화가 부족해요."
                    : filter > 0 && board.items.Length > 0 ? $"{board.items[0].skills[filter - 1].name} 경험치가 높은 순서예요."
                    : "카드를 누르면 여섯 세션을 확인할 수 있어요.";
            Label(page, notice, 20, busy ? Muted : Ink, Gap, h - 68, w - 172, 56);
            ActionButton(page, "녹음실로", Control, Ink, () => UnityEngine.Object.FindAnyObjectByType<AgencyHub>().GoToStudio(),
                Gap + w - 152, h - 68, 152, 56, !busy);
        }

        private void Card(Board board, Candidate item, string filter, float x, float y, float w, float h, bool busy)
        {
            var card = Surface(page, item.name, Panel);
            Place(card, x, y, w, h);
            var whole = ui.Button(card, "세션 상세", Color.clear, () => choose(item));
            Fill((RectTransform)whole.transform);
            whole.interactable = !busy;

            float artWidth = Mathf.Min(w * .40f, h * .84f);
            int tint = item.name == "세이지" ? 0 : item.name == "플럼" ? 1 : item.name == "네이비" ? 2 : (int)(item.id % 3);
            var stage = Surface(card, "Profile", Stages[tint]);
            Place(stage, 0, 0, artWidth, h);
            var art = portrait(item.name);
            if (art != null)
            {
                var picture = Node(stage, "Character").gameObject.AddComponent<RawImage>();
                picture.texture = art;
                picture.raycastTarget = false;
                float scale = Mathf.Min((artWidth - 8) / art.width, (h - 8) / art.height);
                Place(picture.rectTransform, (artWidth - art.width * scale) / 2, (h - art.height * scale) / 2,
                    art.width * scale, art.height * scale);
            }
            else Label(stage, item.name.Substring(0, 1), 62, Ink, 0, 0, artWidth, h, TextAnchor.MiddleCenter);

            float start = artWidth + Gap;
            float span = w - start - Gap;
            float line = Mathf.Min(48, (h - 74) / 4);
            float pos = Mathf.Max(4, (h - 66 - 4 * line) / 2);
            Label(card, item.name, 29, Ink, start, pos, span - 78, line);
            Label(card, $"잠재력 {item.potentialGrade}", 18, Mint, start + span - 80, pos, 80, line, TextAnchor.MiddleRight);
            var skills = item.skills.OrderByDescending(s => s.exp).ToArray();
            var other = filter == null || skills[0].code == filter ? skills[1] : skills.First(s => s.code == filter);
            SkillRow(card, skills[0], start, pos + line, span, line, true);
            SkillRow(card, other, start, pos + line * 2, span, line, false);
            Label(card, $"Lv.{item.requiredLevel} 이상   ·   계약금 {item.cost}", 19, Muted, start, pos + line * 3, span, line);
            string reason = board.Blocked(item);
            ActionButton(card, reason ?? "영입하기", reason == null ? Accent : Control,
                reason == null ? CanvasColor : item.recruited ? Mint : Muted, () => choose(item),
                start, h - 62, span, 50, reason == null && !busy);
        }

        private void SkillRow(Transform parent, FirstRecruitApi.Skill skill, float x, float y, float width,
            float height, bool main)
        {
            Label(parent, skill.name, 20, main ? Mint : Muted, x, y, width * .46f, height);
            Label(parent, $"{Ranks[skill.rank]}   {skill.exp}", 20, Ink, x + width * .46f, y, width * .54f,
                height, TextAnchor.MiddleRight);
        }

        private static RectTransform Dialog(string title, float height, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Surface(overlay, "Backdrop", new Color32(7, 11, 19, 220));
            Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            panel = Surface(shade, "Dialog", Panel);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(520, height);
            return overlay;
        }

        internal RectTransform Contract(Board board, Candidate item, UnityAction cancel, UnityAction sign)
        {
            var overlay = Dialog("계약 조건", 470, out var panel);
            Label(panel, item.name, 30, Ink, 24, 12, 270, 52);
            Label(panel, $"잠재력 {item.potentialGrade}", 22, Mint, 286, 12, 210, 52, TextAnchor.MiddleRight);
            for (int i = 0; i < item.skills.Length; i++)
                SkillRow(panel, item.skills[i], 24, 70 + i * 40, 472, 40, false);
            string blocked = board.Blocked(item);
            string cost = blocked ?? $"계약금 {item.cost}   ·   잔액 {board.balance} → {board.balance - item.cost}";
            Label(panel, cost, 23, Accent, 24, 316, 472, 44, TextAnchor.MiddleCenter);
            Label(panel, $"현재 보유 {board.ownedCount} / {board.capacity}   ·   기획사 Lv.{item.requiredLevel} 이상",
                19, Muted, 24, 357, 472, 34, TextAnchor.MiddleCenter);
            if (blocked == null) ConfirmButtons(panel, "계약 확정", cancel, sign, 398);
            else ActionButton(panel, "닫기", Control, Ink, cancel, 24, 398, 472, 54);
            return overlay;
        }

        internal RectTransform Spending(string message)
        {
            var overlay = Dialog("영입 처리", 120, out var panel);
            Label(panel, message, 24, Ink, 16, 10, 488, 100, TextAnchor.MiddleCenter);
            return overlay;
        }

        internal RectTransform RefreshOffer(Board board, UnityAction cancel, UnityAction confirm)
        {
            var overlay = Dialog("후보 교체", 282, out var panel);
            Label(panel, "후보를 지금 교체할까요?", 28, Ink, 24, 12, 472, 54);
            Label(panel, "새 후보 3명을 불러와요.\n이미 영입한 아티스트는 명단에 남아요.", 21, Muted, 24, 70, 472, 78);
            Label(panel, $"비용 {board.refreshCost}   ·   잔액 {board.balance} → {board.balance - board.refreshCost}",
                22, Accent, 24, 150, 472, 44);
            ConfirmButtons(panel, "교체 확정", cancel, confirm, 206);
            return overlay;
        }

        internal RectTransform Roster(Board board, UnityAction close)
        {
            var overlay = Dialog("보유 명단", 456, out var panel);
            Label(panel, $"보유 아티스트   {board.ownedCount} / {board.capacity}", 28, Ink, 24, 12, 472, 54);
            float height = Mathf.Min(50, 300f / Math.Max(1, board.roster.Length));
            for (int i = 0; i < board.roster.Length; i++)
            {
                var artist = board.roster[i];
                Label(panel, artist.name, 23, Ink, 24, 70 + i * height, 270, height);
                Label(panel, $"잠재력 {artist.potentialGrade}", 21, Mint, 310, 70 + i * height, 186, height, TextAnchor.MiddleRight);
            }
            ActionButton(panel, "닫기", Control, Ink, close, 24, 380, 472, 54);
            return overlay;
        }

        private void ConfirmButtons(Transform panel, string caption, UnityAction cancel, UnityAction confirm, float top)
        {
            ActionButton(panel, "취소", Control, Ink, cancel, 24, top, 210, 54);
            ActionButton(panel, caption, Accent, CanvasColor, confirm, 246, top, 250, 54);
        }
    }
}
