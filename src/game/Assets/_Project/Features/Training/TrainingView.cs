using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;
using static MusicTycoon.Features.Training.TrainingApi;

namespace MusicTycoon.Features.Training
{
    internal sealed class TrainingView
    {
        private const float Gap = 12;
        private static readonly Color Mint = new Color32(115, 218, 193, 255);
        private static readonly Color Sage = new Color32(67, 79, 53, 255);
        private static readonly string[] Ranks = { "입문", "실무", "숙련", "전문" };
        private readonly HubWidgets ui = new ScreenKit().Ui;
        private readonly List<(Text label, Active job)> timers = new();
        private readonly RectTransform page;
        private readonly Func<string, Texture2D> portrait;
        private readonly Action<Artist> selectArtist;
        private readonly Action<Skill> selectSkill;
        private readonly UnityAction reload, history, confirm;

        internal TrainingView(RectTransform page, Func<string, Texture2D> portrait, Action<Artist> selectArtist,
            Action<Skill> selectSkill, UnityAction reload, UnityAction history, UnityAction confirm)
        {
            this.page = page;
            this.portrait = portrait;
            this.selectArtist = selectArtist;
            this.selectSkill = selectSkill;
            this.reload = reload;
            this.history = history;
            this.confirm = confirm;
        }

        internal static string Status(string value) => value switch
        {
            "IDLE" => "대기",
            "TRAINING" => "훈련 중",
            "ON_GIG" => "일감 중",
            "PRODUCING" => "제작 중",
            _ => "배정 불가"
        };

        private static string Duration(int seconds) => seconds % 60 == 0 ? $"{seconds / 60}분" : $"{seconds}초";

        internal void Tick(int elapsed)
        {
            foreach (var (label, job) in timers)
            {
                int left = Math.Max(0, job.remainingSeconds - elapsed);
                label.text = left == 0 ? "완료 확인 중" : $"{job.sessionName}   {left / 60:00}:{left % 60:00}";
            }
        }

        private Text Label(Transform parent, string copy, int size, Color color, float x, float y,
            float w, float h, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = ui.Text(parent, "Label", copy, size, color, align);
            text.supportRichText = false;
            Place(text.rectTransform, x, y, w, h);
            return text;
        }

        private void Button(Transform parent, string caption, UnityAction click, float x, float y, float w,
            float h, bool enabled = true, bool primary = false)
        {
            bool main = enabled && primary;
            var button = ui.CaptionButton(parent, caption, caption, main ? Accent : Control,
                main ? CanvasColor : enabled ? Ink : Muted, click, out _);
            button.interactable = enabled;
            Place((RectTransform)button.transform, x, y, w, h);
        }

        internal void Draw(Vector2 size, Board board, Artist selected, Skill skill, bool busy, string notice, string blocked)
        {
            timers.Clear();
            float w = size.x - 2 * Gap, h = size.y - 2 * Gap;
            Label(page, board == null ? "연습실" : $"연습실   Lv.{board.practiceLevel}", 30, Ink, Gap, Gap, w - 350, 52);
            Button(page, "뒤로", () => UIRouter.Close(), Gap + w - 84, Gap, 84, 52);
            if (board == null)
            {
                Label(page, notice, 23, Ink, Gap, h / 2 - 68, w, 58, TextAnchor.MiddleCenter);
                if (!busy) Button(page, "다시 확인", reload, (size.x - 210) / 2, h / 2 + 10, 210, 58);
                return;
            }

            Button(page, "훈련 기록", history, Gap + w - 336, Gap, 116, 52, !busy && board.recent.Length > 0);
            Button(page, "시설 개선", () => Facilities.FacilitiesScreen.OpenFor("PRACTICE"),
                Gap + w - 210, Gap, 116, 52, !busy);

            if (selected == null)
            {
                Label(page, "훈련할 아티스트를 먼저 영입해 주세요.", 24, Ink, Gap, h / 2 - 68, w, 58, TextAnchor.MiddleCenter);
                Button(page, "영입하기", () => UIRouter.Open("Recruit"), (size.x - 210) / 2, h / 2 + 10, 210, 58, !busy, true);
                return;
            }

            bool wide = w > h && w >= 940;
            float top = Gap + 64, bodyH = h - 64;
            float rosterW = wide ? Mathf.Min(w * .32f, 420) : w;
            int cols = wide || board.artists.Length == 1 ? 1 : 2;
            int rows = (board.artists.Length + cols - 1) / cols;
            float rosterH = wide ? bodyH : Mathf.Min(bodyH * .38f, 58 + rows * 92);
            Roster(board, selected, busy, cols, rows, top, rosterW, rosterH);

            float panelX = wide ? Gap * 2 + rosterW : Gap;
            float panelY = wide ? top : top + rosterH + Gap;
            float panelW = wide ? w - rosterW - Gap : w;
            float panelH = wide ? bodyH : bodyH - rosterH - Gap;
            var panel = Surface(page, "Session choices", Panel);
            Place(panel, panelX, panelY, panelW, panelH);
            Label(panel, $"{selected.name}  ·  세션 선택", 25, Ink, 16, 3, panelW - 296, 52);
            Label(panel, $"{Duration(board.durationSeconds)}   ·   경험치 최대 +{board.expGain}", 20, Muted,
                panelW - 280, 3, 264, 52, TextAnchor.MiddleRight);

            int columns = wide ? 3 : 2;
            int lines = 6 / columns;
            float cellW = (panelW - Gap) / columns;
            float cellH = (panelH - 58 - 94) / lines;
            for (int i = 0; i < selected.skills.Length; i++)
            {
                var item = selected.skills[i];
                Session(panel, item, item == skill, busy, Gap + i % columns * cellW, 58 + i / columns * cellH,
                    cellW - Gap, cellH - Gap);
            }

            float footer = panelH - 90;
            string summary = $"{selected.name}  ·  {skill.name}     훈련비 {board.cost:N0}";
            Label(panel, summary, 23, Ink, 16, footer, panelW - 202, 36);
            string detail = notice ?? blocked ?? $"훈련 후 잔액   {board.balance - board.cost:N0}";
            Label(panel, detail, 20, blocked != null && notice == null ? Accent : Muted, 16, footer + 37, panelW - 202, 38);
            Button(panel, "훈련 시작", confirm, panelW - 170, footer + 5, 154, 66, !busy && blocked == null, true);
        }

        private void Roster(Board board, Artist selected, bool busy, int columns, int rows,
            float y, float width, float height)
        {
            var panel = Surface(page, "Roster", Panel);
            Place(panel, Gap, y, width, height);
            Label(panel, "아티스트", 23, Ink, 16, 3, width - 180, 46);
            Label(panel, $"훈련 좌석   {board.active.Length} / {board.seatCapacity}", 21,
                board.active.Length >= board.seatCapacity ? Accent : Mint, width - 176, 3, 160, 46, TextAnchor.MiddleRight);

            float stepX = (width - 8) / columns;
            float stepY = (height - 52) / rows;
            for (int i = 0; i < board.artists.Length; i++)
            {
                var member = board.artists[i];
                bool chosen = member == selected;
                var button = ui.Button(panel, "Member " + member.name, chosen ? Selected : Control, () => selectArtist(member));
                button.interactable = !busy;
                var cell = (RectTransform)button.transform;
                float w = stepX - 8, h = stepY - 8;
                Place(cell, 8 + i % columns * stepX, 52 + i / columns * stepY, w, h);
                float artW = Mathf.Min(w * .34f, h);
                var art = Surface(cell, "Portrait", Sage);
                Place(art, 0, 0, artW, h);
                var texture = portrait(member.name);
                if (texture != null)
                {
                    var image = Node(art, "Character").gameObject.AddComponent<RawImage>();
                    image.raycastTarget = false;
                    image.texture = texture;
                    float scale = Mathf.Min(artW / texture.width, h / texture.height);
                    Place(image.rectTransform, (artW - texture.width * scale) / 2, (h - texture.height * scale) / 2,
                        texture.width * scale, texture.height * scale);
                }
                else Label(art, member.name.Substring(0, 1), 35, Ink, 0, 0, artW, h, TextAnchor.MiddleCenter);
                if (chosen) Place(Surface(cell, "Selected", Accent), 0, 0, 4, h);
                float span = w - artW - 18;
                float line = Mathf.Min(40, h * .5f);
                Label(cell, member.name, 23, chosen ? Accent : Ink, artW + 10, h / 2 - line, span, line);
                var active = Array.Find(board.active, a => a.artistId == member.id);
                var state = Label(cell, Status(member.status), 19, active != null ? Mint : Muted, artW + 10, h / 2, span, line);
                if (active != null) timers.Add((state, active));
            }
        }

        private void Session(Transform panel, Skill item, bool selected, bool busy, float x, float y, float w, float h)
        {
            var button = ui.Button(panel, "Skill " + item.name, selected ? Selected : Control, () => selectSkill(item));
            button.interactable = !busy;
            var cell = (RectTransform)button.transform;
            Place(cell, x, y, w, h);
            if (selected) Place(Surface(cell, "Selected", Accent), 0, 0, w, 4);
            float middle = h / 2;
            float line = Mathf.Min(46, (h - 16) / 2);
            Label(cell, item.name, 24, selected ? Accent : Ink, 12, middle - line - 4, w - 86, line);
            Label(cell, Ranks[item.rank], 19, Muted, w - 74, middle - line - 4, 62, line, TextAnchor.MiddleRight);
            string exp = item.capped ? $"성장 멈춤   {item.exp:N0}"
                : item.nextRankExp > 0 ? $"경험치   {item.exp:N0} / {item.nextRankExp:N0}" : $"경험치   {item.exp:N0}";
            Label(cell, exp, 19, item.capped ? Muted : Ink, 12, middle - 3, w - 24, line);
            float fill = item.nextRankExp > 0 ? Mathf.Clamp01((float)item.exp / item.nextRankExp) : 1;
            Place(Surface(cell, "Track", CanvasColor), 12, h - 11, w - 24, 5);
            Place(Surface(cell, "Experience", item.capped ? Muted : Mint), 12, h - 11, (w - 24) * fill, 5);
        }

        private static RectTransform Dialog(string title, float h, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Surface(overlay, "Backdrop", new Color32(7, 11, 19, 220));
            Fill(shade);
            shade.GetComponent<Image>().raycastTarget = true;
            panel = Surface(shade, "Dialog", Panel);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(520, h);
            return overlay;
        }

        internal RectTransform Confirm(Board board, Artist artist, Skill skill, UnityAction cancel, UnityAction start)
        {
            var overlay = Dialog("훈련 확인", 336, out var panel);
            Label(panel, $"{artist.name}  ·  {skill.name} 훈련", 28, Ink, 24, 15, 472, 50);
            Label(panel, $"{Ranks[skill.rank]}   {skill.exp:N0}   ·   경험치 최대 +{board.expGain}", 22, Mint, 24, 71, 472, 40);
            Label(panel, $"훈련비 {board.cost:N0}   ·   잔액 {board.balance:N0} → {board.balance - board.cost:N0}", 22, Accent,
                24, 115, 472, 40);
            Label(panel, $"{Duration(board.durationSeconds)} 뒤 자동으로 완료돼요.\n시작하면 취소할 수 없어요.", 21, Muted, 24, 165, 472, 74);
            Button(panel, "취소", cancel, 24, 255, 202, 58);
            Button(panel, "훈련 확정", start, 238, 255, 258, 58, true, true);
            return overlay;
        }

        internal RectTransform Spending()
        {
            var overlay = Dialog("훈련 배정", 120, out var panel);
            Label(panel, "훈련을 배정하고 있어요.", 23, Ink, 16, 10, 488, 100, TextAnchor.MiddleCenter);
            return overlay;
        }

        internal RectTransform History(Result[] recent, UnityAction close)
        {
            int count = Math.Min(recent.Length, 4);
            var overlay = Dialog("훈련 기록", 148 + count * 96, out var panel);
            Label(panel, "최근 훈련 기록", 28, Ink, 24, 10, 472, 54);
            for (int i = 0; i < count; i++)
            {
                var item = recent[i];
                float top = 64 + i * 96;
                bool promoted = item.afterRank > item.beforeRank;
                var row = Surface(panel, "Completed", Control);
                Place(row, 20, top, 480, 88);
                Label(row, $"{item.artistName}  ·  {item.sessionName}", 22, Ink, 14, 4, 256, 42);
                Label(row, $"{item.beforeExp:N0} → {item.afterExp:N0}", 21, Mint, 270, 4, 196, 42, TextAnchor.MiddleRight);
                string outcome = promoted ? $"{Ranks[item.beforeRank]} → {Ranks[item.afterRank]} 승급" :
                    $"{Ranks[item.afterRank]}   ·   경험치 +{item.afterExp - item.beforeExp}";
                if (promoted)
                    outcome += item.nextRankPossible ? "   ·   추가 승급 가능" : "   ·   최종 랭크 도달";
                Label(row, outcome, 19, promoted ? Accent : Muted, 14, 42, 452, 42);
            }
            Button(panel, "닫기", close, 20, 72 + count * 96, 480, 56);
            return overlay;
        }
    }
}
