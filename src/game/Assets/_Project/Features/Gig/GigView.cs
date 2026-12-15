using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Recruit;
using MusicTycoon.Features.Training;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Gig.GigApi;
using Offer = MusicTycoon.Features.Gig.GigApi.Gig;

namespace MusicTycoon.Features.Gig
{
    internal sealed class GigView
    {
        private readonly RectTransform page;
        private readonly Action<Artist> selectArtist;
        private readonly Action<Skill> selectSkill;
        private readonly Action<Offer> selectOffer, send;
        private readonly UnityAction reload, history;
        private readonly List<(Text label, int seconds, string prefix, string suffix)> timers = new();
        private Button sendButton;
        private string previousPortrait;
        private CanvasGroup fading;
        private float fadeStart;

        internal GigView(RectTransform page, Action<Artist> selectArtist, Action<Skill> selectSkill,
            UnityAction reload, UnityAction history, Action<Offer> selectOffer, Action<Offer> send)
        {
            this.page = page;
            this.selectArtist = selectArtist;
            this.selectSkill = selectSkill;
            this.reload = reload;
            this.history = history;
            this.selectOffer = selectOffer;
            this.send = send;
        }

        internal void Tick(int elapsed)
        {
            foreach (var (label, seconds, prefix, suffix) in timers)
            {
                int left = Math.Max(0, seconds - elapsed);
                label.text = left == 0 ? "확인 중" : $"{prefix}{left / 60:00}:{left % 60:00}{suffix}";
            }
        }

        internal void ChangePortrait(string previous) => previousPortrait = previous;

        internal void Animate()
        {
            if (fading == null) return;
            float t = (Time.unscaledTime - fadeStart) / .15f;
            fading.alpha = 1 - Mathf.SmoothStep(0, 1, t);
            if (t < 1) return;
            UnityEngine.Object.Destroy(fading.gameObject);
            fading = null;
        }

        private static int Remaining(Board board, Artist member) =>
            Array.Find(board.active, job => job.artistId == member.id)?.remainingSeconds ?? member.remainingSeconds;

        internal void Draw(Vector2 size, Board board, Artist selected, Skill skill, Offer offer, bool busy,
            string notice, UnityAction showOffers)
        {
            timers.Clear();
            fading = null;
            if (selected == null)
            {
                bool empty = board != null;
                string caption = empty ? "영입하기" : "다시 확인";
                Ui.Line(page, empty ? "아직 멤버가 없어요" : notice, 24, Theme.Ink,
                    20, size.y / 2 - 90, size.x - 40, 72, true, TextAnchor.MiddleCenter);
                if (!busy)
                    Ui.Place(Ui.Button(page, caption, ButtonKind.Primary, caption,
                        click: empty ? () => UIRouter.Open("Recruit") : reload), (size.x - 240) / 2, size.y / 2, 240, 72);
                return;
            }

            bool roster = showOffers != null;
            bool wide = size.x >= 1020 && size.x > size.y;
            float x = wide ? 286 : 20;
            float w = size.x - x - 20;
            float rosterH = wide ? size.y - 28 : Mathf.Min(174, size.y * .18f);
            Roster(board, selected, busy, wide, wide ? 250 : w, rosterH);
            if (wide) HeaderChip(board, size.x, roster, offer?.usesBooth == true);
            float top = wide ? 8 : rosterH + 27;
            float height = size.y - top - 20;
            if (roster) Profile(board, selected, busy, wide, showOffers, x, top, w, height);
            else Offers(board, selected, skill, offer, busy, wide, notice, x, top, w, height);
            previousPortrait = null;
        }

        private void HeaderChip(Board board, float width, bool roster, bool delivery)
        {
            int capacity = HubHudState.Current?.ArtistCapacity ?? 0;
            if (roster && capacity <= 0) return;
            string copy = roster ? $"정원 {board.artists.Length} / {capacity}" :
                $"녹음 부스 {board.occupiedBooths} / {board.boothCapacity}";
            Color ink = roster ? Theme.Ink : board.Full ? Theme.Coral : delivery ? Theme.Amber : Theme.Teal;
            var chip = Ui.Chip(page, copy, ink, roster ? "users" : "mic");
            float wallet = Mathf.Max(127, 62 + board.balance.ToString("N0").Length * 14);
            Ui.Place(chip, width - 260 - wallet - chip.sizeDelta.x, -62, chip.sizeDelta.x, 40);
            // The persistent HUD is a sibling rendered after this route. Lift only the non-interactive pill.
            var layer = Ui.Isolate(chip).GetComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingOrder = layer.rootCanvas.sortingOrder + 1;
        }

        private static RectTransform Choice(Transform parent, string name, bool enabled, UnityAction click,
            float x, float y, float w, float h)
        {
            var root = Ui.Place(Ui.Node(parent, name), x, y, w, h);
            var button = Ui.Touch(root, click);
            button.interactable = enabled;
            float extra = Mathf.Max(0, 76 - h) / 2;
            button.GetComponent<Image>().raycastPadding = new Vector4(0, -extra, 0, -extra);
            var press = root.gameObject.AddComponent<Press>();
            press.Depth = 0;
            press.Face = Ui.Fill(Ui.Node(root, "Face"));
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
                var face = Choice(panel, "Member " + member.name, !busy, () => selectArtist(member),
                    11 + (wide ? 0 : index * (cellW + 8)), 11 + (wide ? index * (cellH + 8) : 0), cellW, cellH);
                index++;
                if (chosen) Ui.Fill(Ui.Shape(face, "Selected", Shapes.Ring(14, 2.5f), Theme.Amber).rectTransform);
                var art = Ui.Place(Ui.Portrait(face, Portraits.Find(member.name)), wide ? 6 : (cellW - portrait) / 2,
                    wide ? (cellH - portrait) / 2 : 6, portrait, portrait);
                if (member.status != "IDLE")
                    Ui.Fill(Ui.Shape(art, "Busy", Shapes.Fill(12), Theme.Alpha(Theme.Bg, .46f)).rectTransform);
                float x = wide ? portrait + 18 : 2;
                float w = cellW - x - 4;
                float y = wide ? cellH / 2 : cellH - 38;
                var align = wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                var name = Ui.Shrink(Ui.Line(face, member.name, wide ? 24 : 20, Theme.Ink,
                    x, y - 31, w, 32, chosen || wide, align), 20);
                if (chosen) name.name = "Selected artist";
                var label = Ui.Line(face, member.Status, 20, member.status == "IDLE" ? Theme.Muted : Theme.Teal,
                    x, y, w, 30, false, align);
                int seconds = Remaining(board, member);
                if (seconds > 0 && member.status != "IDLE")
                    timers.Add((label, seconds, wide ? member.Status.Replace(" 중", " ") : "", ""));
            }
        }

        private void Profile(Board board, Artist member, bool busy, bool wide, UnityAction showOffers,
            float x, float y, float w, float h)
        {
            float artW = wide ? Mathf.Min(340, w * .32f) : 250;
            float artH = wide ? h : Mathf.Min(312, h * .32f);
            var art = Ui.Place(Ui.Portrait(page, Portraits.Find(member.name), 18), x, y, artW, artH);
            if (Application.isPlaying && previousPortrait != null)
            {
                var previous = Ui.Fill(Ui.Portrait(art, Portraits.Find(previousPortrait), 18));
                fading = previous.gameObject.AddComponent<CanvasGroup>();
                fadeStart = Time.unscaledTime;
            }
            if (wide)
            {
                var shade = Ui.Place(Ui.Shape(art, "Caption shade", Shapes.Fill(18), Color.white),
                    0, artH - 174, artW, 174).gameObject.AddComponent<VerticalGradient>();
                shade.Top = Theme.Alpha(Theme.Bg, 0);
                shade.Bottom = Theme.Alpha(Theme.Bg, .98f);
            }
            float copyX = x + (wide ? 20 : artW + 20);
            float copyY = y + (wide ? artH - 102 : (artH - 194) / 2);
            float span = wide ? artW - 40 : w - artW - 20;
            var name = Ui.Shrink(Ui.Line(page, member.name, 32, Theme.Ink, copyX, copyY,
                wide ? span - 104 : span, 44, true), 20);
            if (!string.IsNullOrWhiteSpace(member.potentialGrade))
                Ui.Place(RecruitWidgets.Grade(page, member.potentialGrade), copyX + (wide ?
                    Mathf.Min(name.preferredWidth, name.rectTransform.rect.width) + 10 : 0), copyY + (wide ? 4 : 54), 93, 36);
            var specialty = GigScreen.BestSkill(member);
            float next = copyY + (wide ? 46 : 98);
            Ui.Icon(page, RecruitWidgets.SessionIcon(specialty.name), 24, Theme.Teal, copyX, next + 7);
            string suffix = specialty.name is "보컬" or "스트링" or "드럼" ? "이 특기" : "가 특기";
            Ui.Line(page, specialty.name + suffix, 24, Theme.Teal, copyX + 32, next, span - 32, 38, true);

            bool idle = member.status == "IDLE";
            if (!wide && idle)
            {
                var state = Ui.Chip(page, "대기 중", Theme.Ink);
                Ui.Place(state, copyX, next + 46, state.sizeDelta.x, 40);
            }
            float panelX = wide ? x + artW + 16 : x;
            float panelY = wide ? y : y + artH + 16;
            float panelW = wide ? w - artW - 16 : w;
            float panelH = wide ? h : h - artH - 16;
            var panel = Ui.Place(Ui.Card(page, "Artist details"), panelX, panelY, panelW, panelH);
            Ui.Line(panel, "세션 실력", 26, Theme.Ink, 24, 15, 112, 42, true);
            Ui.Shrink(Ui.Line(panel, "막대는 다음 랭크까지의 경험치", 20, Theme.Muted,
                135, 15, panelW - 159, 42, false, TextAnchor.MiddleRight), 20);
            float buttonY = panelH - 92;
            float step = Mathf.Min(48, (buttonY - 108) / member.skills.Length);
            for (int i = 0; i < member.skills.Length; i++)
            {
                var item = member.skills[i];
                var row = Ui.Place(Ui.Node(panel, "Session " + item.name), 24, 62 + i * step, panelW - 48, step);
                Ui.Icon(row, RecruitWidgets.SessionIcon(item.name), 24, Theme.Teal, 0, step / 2 - 12);
                Ui.Line(row, item.name, 24, Theme.Ink, 36, 0, 98, step);
                float fraction = item.nextRankExp > 0 ? Mathf.Clamp01((float)item.exp / item.nextRankExp)
                    : item.rank == 3 ? 1 : 0;
                var track = Ui.Bar(row, fraction, Theme.Teal);
                Ui.Place(track, 138, step / 2 - 6, panelW - 242, 12);
                var fill = (RectTransform)track.transform.GetChild(0);
                fill.anchorMax = new Vector2(fraction, 1);
                fill.gameObject.SetActive(fraction > 0);
                Ui.Line(row, Rank(item.rank), 20, Theme.Muted, panelW - 100, 0, 52, step, false, TextAnchor.MiddleRight);
            }
            if (!idle)
            {
                int seconds = Remaining(board, member);
                string state = member.Status + "이에요";
                var label = Ui.Line(panel, state, 20, Theme.Teal, 24, buttonY - 46, panelW - 48, 36,
                    true, TextAnchor.MiddleCenter);
                if (seconds > 0) timers.Add((label, seconds, state + " · ", " 남음"));
            }
            float half = (panelW - 62) / 2;
            Ui.Place(Ui.Button(panel, "훈련 보내기", idle && !busy ? ButtonKind.Secondary : ButtonKind.Blocked,
                "훈련 보내기", "upgrade", click: () => TrainingScreen.OpenFor(member.id)), 24, buttonY, half, 72);
            Ui.Place(Ui.Button(panel, "일감 배정", idle && !busy ? ButtonKind.Primary : ButtonKind.Blocked,
                "일감 배정", "briefcase", click: showOffers), 38 + half, buttonY, half, 72);
        }

        private void Offers(Board board, Artist member, Skill selected, Offer quote, bool busy,
            bool wide, string notice, float x, float y, float w, float h)
        {
            float footer = y + h - 72;
            bool allBusy = !Array.Exists(board.artists, a => a.status == "IDLE");
            if (allBusy)
            {
                var warning = Ui.Line(page, "모두 일하고 있어요", 20, Theme.Coral, x, y, w, 32, true);
                int first = board.artists.Select(a => Remaining(board, a)).Where(t => t > 0).DefaultIfEmpty().Min();
                if (first > 0) timers.Add((warning, first, "모두 일하고 있어요 · ", " 뒤 한 명이 와요"));
                y += 36;
            }
            var tabs = Ui.Place(Ui.Card(page, "Sessions"), x, y, w, 72);
            float tabW = (w - 12) / member.skills.Length;
            for (int i = 0; i < member.skills.Length; i++)
            {
                var item = member.skills[i];
                bool chosen = item == selected;
                var tab = Choice(tabs, "Skill " + item.name, !busy, () => selectSkill(item), 6 + i * tabW, 0, tabW, 72);
                if (chosen)
                {
                    Ui.Fill(Ui.Shape(tab, "Active", Shapes.Fill(14), Theme.Raised).rectTransform, 0, 4, 0, 4);
                    Ui.Place(Ui.Shape(tab, "Selected", Shapes.Fill(2), Theme.Amber), 5, 63, tabW - 10, 4);
                }
                Color ink = chosen ? Theme.Ink : Theme.Muted;
                float iconX = wide && tabW >= 156 ? 8 : (tabW - 26) / 2;
                Ui.Icon(tab, RecruitWidgets.SessionIcon(item.name), 26, ink, iconX, 23);
                if (wide && tabW >= 156)
                {
                    Ui.Shrink(Ui.Line(tab, item.name, 24, ink, 38, 0, tabW - 87, 68, true), 20);
                    Ui.Line(tab, Rank(item.rank), 20, Theme.Muted, tabW - 49, 0, 46, 68, true);
                }
            }

            float top = y + (wide ? 86 : 88);
            var offers = Array.FindAll(board.gigs, g => g.sessionId == 0 || g.sessionId == selected.id);
            float gap = wide ? 8 : 12;
            float available = footer - top - (wide ? 4 : 94);
            float rowH = Mathf.Min(wide ? 82 : 96, available / Math.Max(1, offers.Length) - gap);
            for (int i = 0; i < offers.Length; i++)
            {
                var job = offers[i];
                Job(board, member, job, quote == job, busy, x, top + i * (rowH + gap), w, rowH);
            }

            float controlsX = wide ? x + w - 498 : x;
            float controlsY = wide ? footer : top + offers.Length * (rowH + gap);
            Ui.Place(Ui.Button(page, "새로고침", busy ? ButtonKind.Blocked : ButtonKind.Secondary,
                null, "replay", click: reload), controlsX, controlsY, 82, 72);
            Ui.Place(Ui.Button(page, "정산 기록", busy ? ButtonKind.Blocked : ButtonKind.Secondary,
                "정산 기록", click: history), controlsX + 94, controlsY, 140, 72);
            float copyW = wide ? w - 510 : w - 252;
            if (quote != null)
            {
                Ui.Shrink(Ui.Line(page, $"{member.name} · {quote.name}", 24, Theme.Ink, x, footer, copyW, 36, true),
                    20).name = "Gig summary";
                string terms = $"보수 +{quote.pay:N0} · {quote.minutes}분 · 시작 후 취소 불가";
                Ui.Shrink(Ui.Line(page, terms, 20, Theme.Muted, x, footer + 36, copyW, 34), 20).name = "Gig terms";
            }
            else
            {
                var active = Array.Find(board.active, a => a.artistId == member.id);
                string detail = active != null ? $"{active.gigName} · 완료 시 +{active.pay:N0}"
                    : member.status == "IDLE" ? $"자동 정산 · 기획사 경험치 +{board.agencyExp}" : member.Status + "이에요";
                string title = member.status == "IDLE" ? $"{member.name} · 일감을 골라 주세요" : member.name;
                Ui.Shrink(Ui.Line(page, notice ?? title, 22, notice == null ? Theme.Ink : Theme.Teal,
                    x, footer, copyW, 36, true), 20);
                Ui.Shrink(Ui.Line(page, detail, 20, Theme.Muted, x, footer + 36, copyW, 34), 20);
            }
            sendButton = Ui.Button(page, "일 보내기", busy || quote == null ? ButtonKind.Blocked : ButtonKind.Primary,
                "일 보내기", "send", click: () => send(quote));
            Ui.Place(sendButton, x + w - 240, footer, 240, 72);
        }

        private void Job(Board board, Artist member, Offer job, bool chosen, bool busy,
            float x, float y, float w, float h)
        {
            string blocked = board.Blocked(member, job);
            var face = Choice(page, "Gig " + job.name, !busy && blocked == null,
                () => selectOffer(job), x, y, w, h);
            if (blocked == null) Ui.Fill(Ui.Card(face, "Offer", chosen));
            else
            {
                Ui.Fill(Ui.Shape(face, "Locked", Shapes.Fill(14), Theme.Surface).rectTransform);
                Ui.Fill(Ui.Shape(face, "Border", Shapes.Dashed(14, 2), Theme.LineStrong, Image.Type.Tiled).rectTransform);
                face.gameObject.AddComponent<CanvasGroup>().alpha = .68f;
            }
            string icon = blocked != null ? "lock" : job.kind switch
            {
                "PART_TIME" => "briefcase", "EVENT" => "send", _ => RecruitWidgets.SessionIcon(job.sessionName)
            };
            float center = h / 2;
            Ui.Place(Ui.Shape(face, "Type", Shapes.Fill(14), blocked == null ? Theme.Alpha(Theme.Teal, .24f) : Theme.Raised),
                16, center - 26, 52, 52);
            Ui.Icon(face, icon, 30, Theme.Ink, 27, center - 15);
            Ui.Shrink(Ui.Line(face, job.name, 24, Theme.Ink, 84, center - 34, w - 317, 35, true), 20);
            string info = job.kind == "PART_TIME" ? "세션 무관" :
                Rank(job.requiredRank) + " 이상 · " + (job.usesBooth ? "녹음 부스 사용" : "외부");
            if (blocked != null) info = blocked;
            if (job.usesBooth && board.Full)
                info = job.requiredRank == 0 ? "녹음실을 쓰고 있어요" : "부스 만석";
            var reason = Ui.Line(face, info, 20, Theme.Muted, 84, center, w - 317, 32);
            if (blocked != null) reason.name = info;
            if (info == "부스 만석")
                Ui.Line(face, $"{board.occupiedBooths} / {board.boothCapacity}", 20, Theme.Muted, 184, center, 120, 32);
            var amount = Ui.Line(face, job.pay.ToString("N0"), 26, Theme.Amber,
                w - 177, center - 36, 161, 38, true, TextAnchor.MiddleRight);
            Ui.Icon(face, "coin", 25, Theme.Amber, w - 47 - amount.preferredWidth, center - 29);
            string growth = job.expGain > 0 ? $"경험치 최대 +{job.expGain}" : "경험치 없음";
            Ui.Line(face, $"{job.minutes}분 · {growth}", 20, Theme.Muted, w - 232, center, 216, 32,
                false, TextAnchor.MiddleRight);
        }

        private static RectTransform Dialog(string title, float height, out RectTransform panel)
        {
            var overlay = ScreenKit.OverlayCanvas(title, 500);
            var shade = Ui.Shape(overlay, "Backdrop", null, Theme.Alpha(Theme.Bg, .82f), Image.Type.Simple);
            Ui.Fill(shade.rectTransform);
            shade.raycastTarget = true;
            panel = Ui.Card(overlay, "Dialog");
            panel.sizeDelta = new Vector2(560, height);
            return overlay;
        }

        internal RectTransform Sending()
        {
            sendButton.interactable = false;
            var overlay = Dialog("일감 배정 중", 120, out var panel);
            Ui.Line(panel, "일감을 배정하고 있어요.", 24, Theme.Ink, 20, 10, 520, 100, true, TextAnchor.MiddleCenter);
            return overlay;
        }

        internal RectTransform History(Result[] recent, UnityAction close)
        {
            int count = Math.Min(recent.Length, 6);
            int bottom = 80 + Math.Max(1, count) * 72;
            var overlay = Dialog("정산 기록", bottom + 92, out var panel);
            Ui.Line(panel, "최근 정산 기록", 28, Theme.Ink, 24, 14, 512, 44, true);
            if (count == 0)
                Ui.Line(panel, "아직 정산된 일감이 없어요", 24, Theme.Muted, 24, 62, 512, 68, false, TextAnchor.MiddleCenter);
            for (int i = 0; i < count; i++)
            {
                var item = recent[i];
                var row = Ui.Place(Ui.Shape(panel, "Completed", Shapes.Fill(14), Theme.Raised), 24, 66 + i * 72, 512, 68);
                Ui.Shrink(Ui.Line(row, $"{item.artistName} · {item.gigName}", 22, Theme.Ink, 14, 2, 362, 34, true), 20);
                Ui.Line(row, $"+{item.pay:N0}", 22, Theme.Teal, 382, 2, 116, 34, true, TextAnchor.MiddleRight);
                bool promoted = item.afterRank > item.beforeRank;
                string extra = item.expGain == 0 ? "" : $" · 세션 +{item.expGain}";
                if (promoted) extra += $" · {Rank(item.beforeRank)} → {Rank(item.afterRank)} 승급";
                Ui.Shrink(Ui.Line(row, $"기획사 경험치 +{item.agencyExp}" + extra, 20, promoted ? Theme.Amber : Theme.Muted,
                    14, 34, 484, 30), 20);
            }
            Ui.Place(Ui.Button(panel, "닫기", ButtonKind.Secondary, "닫기", click: close), 24, bottom, 512, 72);
            return overlay;
        }
    }
}
