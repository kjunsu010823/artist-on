using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Training.TrainingApi;

namespace MusicTycoon.Features.Training
{
    internal sealed class TrainingView
    {
        private readonly RectTransform page;
        private readonly Action<Artist> selectArtist;
        private readonly Action<Skill> selectSkill;
        private readonly UnityAction reload, history, confirm;
        private readonly List<(Text label, int seconds, string prefix, string suffix)> timers = new();
        private readonly List<(RectTransform bar, float from, float to, Image flash)> animations = new();
        private readonly HashSet<long> completed = new();
        private float completedAt;

        internal TrainingView(RectTransform page, Action<Artist> selectArtist,
            Action<Skill> selectSkill, UnityAction reload, UnityAction history, UnityAction confirm)
        {
            this.page = page;
            this.selectArtist = selectArtist;
            this.selectSkill = selectSkill;
            this.reload = reload;
            this.history = history;
            this.confirm = confirm;
        }

        internal static string Status(string value) => value switch
        {
            "TRAINING" => "훈련 중이에요",
            "ON_GIG" => "일감 중이에요",
            "PRODUCING" => "녹음 중이에요",
            _ => "지금은 배정할 수 없어요"
        };

        private static string Duration(int seconds) => seconds % 60 == 0 ? $"{seconds / 60}분" : $"{seconds}초";

        internal void Tick(int elapsed)
        {
            foreach (var (label, seconds, prefix, suffix) in timers)
            {
                int left = Math.Max(0, seconds - elapsed);
                label.text = left == 0 ? "확인 중" : $"{prefix}{left / 60:00}:{left % 60:00}{suffix}";
            }
        }

        internal void Completions(Board before, Board after)
        {
            completed.Clear();
            if (before == null) return;
            // A refresh, a tap or a rotation must never replay old rewards.
            foreach (var result in after.recent)
                if (Array.Exists(before.active, job => job.id == result.id)) completed.Add(result.id);
            completedAt = Time.unscaledTime;
        }

        internal void Animate()
        {
            if (animations.Count == 0) return;
            float t = Mathf.Clamp01((Time.unscaledTime - completedAt) / .4f);
            foreach (var (bar, from, to, flash) in animations)
            {
                SetFraction(bar, Mathf.SmoothStep(from, to, t));
                if (flash != null) flash.color = Theme.Alpha(Theme.Amber, .32f * Mathf.Sin(Mathf.PI * t));
            }
            if (t >= 1) animations.Clear();
        }

        private static void SetFraction(RectTransform bar, float fraction)
        {
            bar.gameObject.SetActive(fraction > 0);
            bar.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1);
        }

        internal void Draw(Vector2 size, Board board, Artist selected, Skill skill, bool busy, string notice, string blocked)
        {
            timers.Clear();
            animations.Clear();
            if (selected == null)
            {
                bool empty = board != null;
                string caption = empty ? "영입하기" : "다시 확인";
                Ui.Line(page, empty ? "훈련할 아티스트를 먼저 영입해 주세요." : notice, 24, Theme.Ink,
                    20, size.y / 2 - 90, size.x - 40, 72, true, TextAnchor.MiddleCenter);
                if (!busy)
                    Ui.Place(Ui.Button(page, caption, ButtonKind.Primary, caption,
                        click: empty ? () => UIRouter.Open("Recruit") : reload), (size.x - 240) / 2, size.y / 2, 240, 72);
                return;
            }

            bool wide = size.x >= 1020 && size.x > size.y;
            float left = wide ? 286 : 20;
            float width = size.x - left - 20;
            float footer = size.y - 92;
            int columns = wide ? 3 : 2;
            int rows = 6 / columns;
            float rosterHeight = wide ? size.y - 28 : Mathf.Min(174, footer * .2f);
            Roster(board, selected, busy, wide, wide ? 250 : width, rosterHeight);
            float top = wide ? 8 : rosterHeight + 23;
            float headerHeight = wide ? 110 : 118;
            Header(board, selected, busy, notice, left, top, width, headerHeight);
            top += headerHeight + (wide ? 12 : 16);
            float cellW = (width - 12 * (columns - 1)) / columns;
            float cellH = Mathf.Min(144, (footer - top) / rows - 12);
            var latest = Array.Find(board.recent, result => result.artistName == selected.name);
            for (int i = 0; i < selected.skills.Length; i++)
            {
                var item = selected.skills[i];
                var result = latest != null && latest.sessionName == item.name && latest.afterExp == item.exp ? latest : null;
                Session(item, result, item == skill, !busy && selected.status == "IDLE", board.expGain,
                    left + i % columns * (cellW + 12), top + i / columns * (cellH + 12), cellW, cellH);
            }
            Footer(board, selected, skill, busy, blocked, left, footer, width);
        }

        private static RectTransform Choice(Transform parent, string name, bool chosen, bool enabled,
            UnityAction click, float x, float y, float w, float h)
        {
            var root = Ui.Place(Ui.Node(parent, name), x, y, w, h);
            var button = Ui.Touch(root, click);
            button.interactable = enabled;
            var press = root.gameObject.AddComponent<Press>();
            press.Depth = 0;
            press.Face = Ui.Fill(Ui.Node(root, "Face"));
            if (chosen)
                Ui.Fill(Ui.Shape(press.Face, "Selected", Shapes.Ring(14, 2.5f), Theme.Amber).rectTransform);
            return press.Face;
        }

        private void Roster(Board board, Artist selected, bool busy, bool wide, float width, float height)
        {
            var panel = Ui.Place(Ui.Card(page, "Roster"), 20, 8, width, height);
            int count = board.artists.Length;
            float cellW = wide ? width - 22 : Mathf.Min(96, (width - 22 - (count - 1) * 8) / count);
            float cellH = wide ? Mathf.Min(80, (height - 22 - (count - 1) * 8) / count) : height - 22;
            float portrait = Mathf.Min(wide ? 68 : 76, cellW - 12, cellH - (wide ? 12 : 72));
            int index = 0;
            foreach (var member in board.artists.OrderBy(a => a.status != "IDLE"))
            {
                bool chosen = member == selected;
                var face = Choice(panel, "Member " + member.name, chosen, !busy, () => selectArtist(member),
                    11 + (wide ? 0 : index * (cellW + 8)), 11 + (wide ? index * (cellH + 8) : 0), cellW, cellH);
                index++;
                Ui.Place(Ui.Portrait(face, Portraits.Find(member.name)), wide ? 6 : (cellW - portrait) / 2,
                    wide ? (cellH - portrait) / 2 : 6, portrait, portrait);
                float x = wide ? portrait + 18 : 2;
                float w = cellW - x - 4;
                float y = wide ? cellH / 2 : cellH - 38;
                var align = wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                Ui.Shrink(Ui.Line(face, member.name, wide ? 24 : 20, Theme.Ink,
                    x, y - 31, w, 32, chosen || wide, align), 20);
                var active = Array.Find(board.active, a => a.artistId == member.id);
                string status = member.status switch
                {
                    "IDLE" => "대기", "TRAINING" => "훈련", "ON_GIG" => "일감", "PRODUCING" => "녹음", _ => "작업"
                };
                int seconds = active?.remainingSeconds ?? member.remainingSeconds;
                var label = Ui.Line(face, member.status == "IDLE" ? status : status + " 중", 20,
                    member.status == "IDLE" ? Theme.Muted : Theme.Teal, x, y, w, 30, false, align);
                if (seconds > 0 && member.status != "IDLE")
                    timers.Add((label, seconds, wide ? status + " " : "", ""));
            }
        }

        private void Header(Board board, Artist selected, bool busy, string notice, float x, float y, float w, float h)
        {
            var panel = Ui.Place(Ui.Card(page, "Selected member"), x, y, w, h);
            float portrait = h - 26;
            Ui.Place(Ui.Portrait(panel, Portraits.Find(selected.name)), 20, 13, portrait, portrait);
            float start = 40 + portrait;
            var name = Ui.Line(panel, selected.name, 26, Theme.Ink, start, h / 2 - 36, w - start - 364, 38, true);
            name.name = "Selected artist";
            Ui.Shrink(name, 20);
            if (!string.IsNullOrWhiteSpace(selected.potentialGrade))
                Ui.Place(RecruitWidgets.Grade(panel, selected.potentialGrade),
                    start + Mathf.Min(name.preferredWidth, name.rectTransform.rect.width) + 12, h / 2 - 35, 93, 36);
            string detail = notice ?? (selected.status == "IDLE" ? "키울 세션을 골라 주세요" : Status(selected.status));
            Ui.Line(panel, detail, 20, notice == null ? Theme.Muted : Theme.Teal,
                start, h / 2 - 3, w - start - 262, h / 2 - 3);
            Ui.Place(Ui.Button(panel, "훈련 기록", busy ? ButtonKind.Blocked : ButtonKind.Secondary,
                "훈련 기록", click: history), w - 250, (h - 68) / 2, 130, 68);
            Ui.Line(panel, "훈련 좌석", 20, Theme.Muted, w - 114, h / 2 - 30, 94, 28, false, TextAnchor.MiddleRight);
            Ui.Line(panel, $"{board.active.Length} / {board.seatCapacity}", 26,
                board.active.Length >= board.seatCapacity ? Theme.Coral : Theme.Teal,
                w - 114, h / 2 - 2, 94, 36, true, TextAnchor.MiddleRight);
        }

        private void Session(Skill item, Result result, bool selected, bool idle, int gain, float x, float y, float w, float h)
        {
            bool enabled = idle && !item.capped;
            bool preview = enabled && selected;
            bool promoted = result != null && result.afterRank > result.beforeRank;
            var face = Choice(page, "Skill " + item.name, false, enabled, () => selectSkill(item), x, y, w, h);
            var card = Ui.Fill(Ui.Card(face, "Session", selected && !item.capped));
            if (item.capped) card.gameObject.AddComponent<CanvasGroup>().alpha = .68f;
            float center = (h - 58) / 2;
            Ui.Place(Ui.Shape(card, "Session icon", Shapes.Fill(12), preview ? Theme.Alpha(Theme.Amber, .16f) : Theme.Raised),
                16, center - 24, 48, 48);
            Ui.Icon(card, RecruitWidgets.SessionIcon(item.name), 28, preview ? Theme.Amber : Theme.Teal, 26, center - 14);
            Ui.Line(card, item.name, 24, Theme.Ink, 76, center - 32, w - 88, 34, true);
            string rank = RecruitWidgets.Rank(item.rank);
            if (item.nextRankExp > 0 && !item.capped) rank += " → " + RecruitWidgets.Rank(item.rank + 1);
            if (promoted) rank = RecruitWidgets.Rank(result.afterRank) + (result.afterRank == 1 ? "가 됐어요!" : "이 됐어요!");
            Ui.Line(card, rank, 20, promoted ? Theme.Amber : Theme.Muted, 76, center, w - 88, 30, promoted);

            // Display the public maximum only. The actual award comes from the completed training.
            float limit = item.nextRankExp > 0 ? item.nextRankExp : Math.Max(1, item.exp);
            float fraction = Mathf.Clamp01(item.exp / limit);
            var track = Ui.Bar(card, fraction, Theme.Teal);
            Ui.Place(track, 16, h - 62, w - 32, 12);
            var value = (RectTransform)track.transform.GetChild(0);
            SetFraction(value, fraction);
            if (preview && fraction < 1)
            {
                var extra = Ui.Fill(Ui.Shape(track.transform, "Preview", Shapes.Fill(6), Theme.Alpha(Theme.Amber, .52f)).rectTransform);
                SetFraction(extra, (item.exp + gain) / limit);
                extra.SetAsFirstSibling();
            }
            string exp = item.nextRankExp > 0 ? $"{item.exp:N0} / {item.nextRankExp:N0}" : $"{item.exp:N0}";
            Ui.Line(card, item.capped ? "지금은 더 오르지 않아요" : exp, 20, Theme.Muted,
                16, h - 46, w - 32, 34);
            if (preview)
                Ui.Line(card, $"최대 +{gain}", 20, Theme.Amber, w - 121, h - 46, 105, 34, true, TextAnchor.MiddleRight);

            if (promoted)
                Ui.Place(Ui.Shape(card, "Promotion", Shapes.Fill(2), Theme.Amber), 20, 2, w - 40, 4);
            if (result == null || !completed.Contains(result.id) || Time.unscaledTime - completedAt >= .4f) return;
            var flash = promoted ? Ui.Shape(card, "Rank flash", Shapes.Fill(18), Color.clear) : null;
            if (flash != null) Ui.Fill(flash.rectTransform);
            animations.Add((value, result.beforeExp / limit, fraction, flash));
        }

        private void Footer(Board board, Artist selected, Skill skill, bool busy, string blocked, float x, float y, float w)
        {
            bool full = board.active.Length >= board.seatCapacity;
            bool shortfall = !full && selected.status == "IDLE" && !skill.capped && board.balance < board.cost;
            float left = w - 252;
            var summary = Ui.Line(page, $"{selected.name} · {skill.name}", 24, Theme.Ink, x, y,
                left - 154, 36, true);
            summary.name = "Training summary";
            Ui.Shrink(summary, 20);
            float start = Mathf.Min(summary.preferredWidth + 10, left - 154);
            string duration = Duration(board.durationSeconds);
            bool compact = left - start < 204;
            string gain = $"경험치 최대 +{board.expGain}";
            Ui.Shrink(Ui.Line(page, compact ? gain : $"{duration} · {gain}", 22,
                Theme.Muted, x + start, y, left - start, 36), 20);
            string detail = blocked ?? (compact ? $"훈련비 {board.cost:N0} · {duration} · 시작 후 취소 불가"
                : $"훈련비 {board.cost:N0} · 시작 후 취소 불가");
            Ui.Line(page, detail, 20, blocked == null ? Theme.Muted : Theme.Coral, x, y + 36, left, 32);
            if (shortfall)
            {
                Ui.Place(Ui.Button(page, "일감 구하러 가기", busy ? ButtonKind.Blocked : ButtonKind.Primary,
                    "일감 구하러 가기", "briefcase", click: () => GigScreen.OpenOffersFor(selected.id)), x + w - 240, y, 240, 72);
                return;
            }
            var action = Ui.Button(page, "훈련 시작", !busy && blocked == null ? ButtonKind.Primary : ButtonKind.Blocked,
                full ? "확인 중" : "훈련 시작", full ? "clock" : "coin", full ? null : $"{board.cost:N0}", confirm);
            Ui.Place(action, x + w - 240, y, 240, 72);
            if (full)
                timers.Add((action.GetComponentInChildren<Text>(true), board.active.Min(a => a.remainingSeconds), "", " 뒤 비어요"));
        }

        private static RectTransform Dialog(string title, float h, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Ui.Shape(overlay, "Backdrop", null, Theme.Alpha(Theme.Bg, .82f), Image.Type.Simple);
            Ui.Fill(shade.rectTransform);
            shade.raycastTarget = true;
            panel = Ui.Card(overlay, "Dialog");
            panel.sizeDelta = new Vector2(540, h);
            return overlay;
        }

        internal RectTransform Confirm(Board board, Artist artist, Skill skill, UnityAction cancel, UnityAction start)
        {
            var overlay = Dialog("훈련 확인", 382, out var panel);
            Ui.Line(panel, $"{artist.name} · {skill.name} 훈련", 28, Theme.Ink, 24, 18, 492, 46, true);
            Ui.Line(panel, $"{RecruitWidgets.Rank(skill.rank)}   {skill.exp:N0}   ·   경험치 최대 +{board.expGain}",
                22, Theme.Teal, 24, 68, 492, 40);
            Ui.Shrink(Ui.Line(panel, $"잔액   {board.balance:N0} → {board.balance - board.cost:N0}",
                22, Theme.Muted, 24, 112, 492, 36), 20);
            Ui.Place(Ui.Shape(panel, "Separator", null, Theme.Line, Image.Type.Simple), 24, 166, 492, 2);
            Ui.Line(panel, $"훈련비 {board.cost:N0} · {Duration(board.durationSeconds)} 뒤 자동 완료",
                24, Theme.Ink, 24, 184, 492, 41, true);
            Ui.Line(panel, "시작하면 취소할 수 없어요.", 22, Theme.Coral, 24, 228, 492, 36);
            Ui.Place(Ui.Button(panel, "취소", ButtonKind.Secondary, "취소", click: cancel), 24, 286, 216, 72);
            Ui.Place(Ui.Button(panel, "훈련 확정", ButtonKind.Primary, "훈련 확정", "coin",
                $"{board.cost:N0}", start), 252, 286, 264, 72);
            return overlay;
        }

        internal RectTransform Spending()
        {
            var overlay = Dialog("훈련 배정", 120, out var panel);
            Ui.Line(panel, "훈련을 배정하고 있어요.", 24, Theme.Ink, 20, 10, 500, 100, true, TextAnchor.MiddleCenter);
            return overlay;
        }

        internal RectTransform History(Result[] recent, UnityAction close)
        {
            int count = Math.Min(recent.Length, 4);
            int bottom = 92 + Math.Max(1, count) * 96;
            var overlay = Dialog("훈련 기록", bottom + 96, out var panel);
            Ui.Line(panel, "최근 훈련 기록", 28, Theme.Ink, 24, 16, 492, 48, true);
            if (count == 0)
                Ui.Line(panel, "아직 완료한 훈련이 없어요", 24, Theme.Muted, 24, 78, 492, 75, false, TextAnchor.MiddleCenter);
            for (int i = 0; i < count; i++)
            {
                var item = recent[i];
                bool promoted = item.afterRank > item.beforeRank;
                var row = Ui.Place(Ui.Shape(panel, "Completed", Shapes.Fill(14), Theme.Raised), 24, 76 + i * 96, 492, 86);
                Ui.Line(row, $"{item.artistName} · {item.sessionName}", 22, Theme.Ink, 16, 4, 244, 40, true);
                Ui.Line(row, $"{item.beforeExp:N0} → {item.afterExp:N0}", 22, Theme.Teal,
                    266, 4, 210, 40, true, TextAnchor.MiddleRight);
                string rank = RecruitWidgets.Rank(item.afterRank);
                string outcome = promoted ? $"{RecruitWidgets.Rank(item.beforeRank)} → {rank} 승급" : rank;
                Ui.Line(row, $"{outcome}   ·   경험치 +{item.afterExp - item.beforeExp}", 20,
                    promoted ? Theme.Amber : Theme.Muted, 16, 42, 460, 38);
            }
            Ui.Place(Ui.Button(panel, "닫기", ButtonKind.Secondary, "닫기", click: close), 24, bottom, 492, 72);
            return overlay;
        }
    }
}
