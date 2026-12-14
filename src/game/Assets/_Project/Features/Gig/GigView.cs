using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Gig.GigApi;
using static MusicTycoon.Features.Hub.HubWidgets;
using Offer = MusicTycoon.Features.Gig.GigApi.Gig;

namespace MusicTycoon.Features.Gig
{
    internal sealed class GigView
    {
        private const float Gap = 12;
        private static readonly Color Mint = new Color32(115, 218, 193, 255);
        private static readonly Color Sage = new Color32(67, 79, 53, 255);
        private readonly HubWidgets ui = new ScreenKit().Ui;
        private readonly List<(Text label, Active job)> timers = new();
        private readonly RectTransform page;
        private readonly Func<string, Texture2D> portrait;
        private readonly Action<Artist> selectArtist;
        private readonly Action<Skill> selectSkill;
        private readonly Action<Offer> confirm;
        private readonly UnityAction reload, history;

        internal GigView(RectTransform page, Func<string, Texture2D> portrait, Action<Artist> selectArtist,
            Action<Skill> selectSkill, UnityAction reload, UnityAction history, Action<Offer> confirm)
        {
            this.page = page;
            this.portrait = portrait;
            this.selectArtist = selectArtist;
            this.selectSkill = selectSkill;
            this.reload = reload;
            this.history = history;
            this.confirm = confirm;
        }

        internal void Tick(int elapsed)
        {
            foreach (var (label, job) in timers)
            {
                int left = Math.Max(0, job.remainingSeconds - elapsed);
                label.text = left == 0 ? "정산 확인 중" : $"{job.gigName}   {left / 60:00}:{left % 60:00}";
            }
        }

        private Text Label(Transform parent, string copy, int size, Color color, float x, float y,
            float w, float h, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = ui.Text(parent, "Label", copy, size, color, align);
            label.supportRichText = false;
            Place(label.rectTransform, x, y, w, h);
            return label;
        }

        private void Button(Transform parent, string caption, UnityAction click, float x, float y, float w,
            float h, bool enabled = true, bool primary = false)
        {
            bool main = primary && enabled;
            var button = ui.CaptionButton(parent, caption, caption, main ? Accent : Control,
                main ? CanvasColor : enabled ? Ink : Muted, click, out _);
            button.interactable = enabled;
            Place((RectTransform)button.transform, x, y, w, h);
        }

        internal void Draw(Vector2 size, Board board, Artist artist, Skill skill, bool busy, string notice,
            UnityAction showOffers = null)
        {
            timers.Clear();
            float w = size.x - 2 * Gap, h = size.y - 2 * Gap;
            bool roster = showOffers != null;
            Label(page, roster ? "아티스트 명단" : "일감", 30, Ink, Gap, Gap, roster ? w - 218 : 78, 52);
            Button(page, "뒤로", () => UIRouter.Close(), Gap + w - 84, Gap, 84, 52);
            if (board == null)
            {
                Label(page, notice, 23, Ink, Gap, h / 2 - 68, w, 58, TextAnchor.MiddleCenter);
                if (!busy) Button(page, "다시 확인", reload, (size.x - 210) / 2, h / 2 + 10, 210, 58);
                return;
            }

            if (!roster)
            {
                Label(page, $"녹음 부스   {board.occupiedBooths} / {board.boothCapacity}", 21,
                    board.Full ? Accent : Mint, Gap + 80, Gap, w - 424, 52);
                Button(page, "정산 기록", history, Gap + w - 218, Gap, 124, 52, !busy && board.recent.Length > 0);
            }
            Button(page, "새로고침", reload, Gap + w - (roster ? 202 : 336), Gap, 108, 52, !busy);
            if (artist == null)
            {
                Label(page, "먼저 아티스트를 영입해 주세요.", 24, Ink, Gap, h / 2 - 68, w, 58, TextAnchor.MiddleCenter);
                Button(page, "영입하기", () => UIRouter.Open("Recruit"), (size.x - 210) / 2, h / 2 + 10, 210, 58, !busy, true);
                return;
            }

            bool wide = w >= 900 && w > h;
            float top = Gap + 64, bodyH = h - 64;
            float rosterW = wide ? Mathf.Min(w * .32f, 418) : w;
            int columns = wide || board.artists.Length == 1 ? 1 : 2;
            int rows = (board.artists.Length + columns - 1) / columns;
            float rosterH = wide ? bodyH : Mathf.Min(bodyH * .33f, 54 + rows * 96);
            Roster(board, artist, busy, columns, rows, top, rosterW, rosterH);

            float panelX = wide ? Gap * 2 + rosterW : Gap;
            float panelY = wide ? top : top + rosterH + Gap;
            float panelW = wide ? w - rosterW - Gap : w;
            float panelH = wide ? bodyH : bodyH - rosterH - Gap;
            var panel = Surface(page, roster ? "Artist details" : "Offers", Panel);
            Place(panel, panelX, panelY, panelW, panelH);
            if (roster)
            {
                Profile(panel, artist, panelW, panelH, wide, busy, showOffers);
                return;
            }
            float titleH = Mathf.Min(56, panelH * .10f);
            Label(panel, $"{artist.name}   ·   {skill.name} {Rank(skill.rank)}", 24, Ink, 16, 0, panelW - 210, titleH);
            // The persistent HUD owns the balance. Show the per-job agency reward beside the session.
            Label(panel, $"기획사 경험치 +{board.agencyExp}", 20, Muted, panelW - 186, 0, 170, titleH, TextAnchor.MiddleRight);

            float start = Sessions(panel, artist, skill, busy, panelW, titleH);
            var offers = Array.FindAll(board.gigs, g => g.sessionId == 0 || g.sessionId == skill.id);
            float footer = panelH - titleH;
            float step = (footer - start) / Math.Max(1, offers.Length);
            for (int i = 0; i < offers.Length; i++)
            {
                var item = offers[i];
                Job(panel, item, board.Blocked(artist, item), busy, start + step * i, panelW, step);
            }

            var active = Array.Find(board.active, a => a.artistId == artist.id);
            string hint = active != null ? $"{active.gigName} 진행 중    ·    완료 시 보수 +{active.pay:N0}"
                : artist.status != "IDLE" ? $"{artist.name}  ·  {artist.Status}    다른 아티스트를 선택해 주세요."
                : board.Full ? "부스가 비면 납품할 수 있어요. 외부 일감은 지금도 가능해요."
                : "일감이 끝나면 보수가 자동으로 들어와요.";
            Label(panel, notice ?? hint, 20, notice != null ? Mint : board.Full ? Accent : Muted,
                16, footer, panelW - 32, titleH, TextAnchor.MiddleCenter);
        }

        private void Profile(RectTransform panel, Artist artist, float w, float h, bool wide, bool busy,
            UnityAction showOffers)
        {
            Label(panel, artist.name, 28, Ink, 16, 0, w - 182, 60);
            Label(panel, artist.Status, 22, artist.status == "IDLE" ? Mint : Accent,
                w - 160, 0, 144, 60, TextAnchor.MiddleRight);
            int columns = wide ? 3 : 2;
            int rows = (artist.skills.Length + columns - 1) / columns;
            float stepX = (w - Gap) / columns, stepY = (h - 140) / rows;
            for (int i = 0; i < artist.skills.Length; i++)
            {
                var item = artist.skills[i];
                var tile = Surface(panel, "Session " + item.name, Control);
                float width = stepX - Gap, height = stepY - Gap;
                Place(tile, Gap + i % columns * stepX, 60 + i / columns * stepY, width, height);
                float line = Mathf.Min(46, height / 3);
                Label(tile, item.name, 25, Ink, 14, height / 2 - line, width - 96, line);
                Label(tile, Rank(item.rank), 21, Mint, width - 82, height / 2 - line, 68, line, TextAnchor.MiddleRight);
                Label(tile, $"누적 경험치   {item.exp:N0}", 20, Muted, 14, height / 2, width - 28, line);
            }
            bool idle = artist.status == "IDLE";
            string hint = idle ? "세션 랭크에 맞는 일감을 확인해 보세요." : "지금 하는 일이 끝난 뒤 배정할 수 있어요.";
            Label(panel, hint, 20, Muted, 16, h - 72, w - 212, 56);
            Button(panel, "일감 배정", showOffers, w - 176, h - 72, 160, 56, idle && !busy, true);
        }

        private void Roster(Board board, Artist selected, bool busy, int columns, int rows,
            float y, float width, float height)
        {
            var panel = Surface(page, "Roster", Panel);
            Place(panel, Gap, y, width, height);
            Label(panel, "아티스트", 23, Ink, 16, 0, width - 140, 48);
            Label(panel, $"일감 중  {board.active.Length}명", 19, Mint, width - 130, 0, 114, 48, TextAnchor.MiddleRight);
            float stepX = (width - 8) / columns;
            float stepY = (height - 48) / rows;
            for (int i = 0; i < board.artists.Length; i++)
            {
                var member = board.artists[i];
                bool chosen = member == selected;
                var button = ui.Button(panel, "Member " + member.name, chosen ? Selected : Control, () => selectArtist(member));
                button.interactable = !busy;
                var cell = (RectTransform)button.transform;
                float w = stepX - 8, h = stepY - 8;
                Place(cell, 8 + i % columns * stepX, 48 + i / columns * stepY, w, h);
                bool tall = h > 280;
                float artW = tall ? w : Mathf.Min(w * .26f, h);
                float artH = tall ? h - 96 : h;
                Portrait(cell, member, artW, artH);
                if (chosen) Place(Surface(cell, "Selected", Accent), 0, 0, 4, h);
                float x = tall ? 16 : artW + 10;
                float middle = tall ? h - 48 : h / 2;
                float line = Mathf.Min(40, h * .5f);
                Label(cell, member.name, 23, chosen ? Accent : Ink, x, middle - line, w - x - 8, line);
                var active = Array.Find(board.active, a => a.artistId == member.id);
                var status = Label(cell, member.Status, 19, active != null ? Mint : Muted, x, middle, w - x - 8, line);
                if (active != null) timers.Add((status, active));
            }
        }

        private void Portrait(RectTransform cell, Artist member, float width, float height)
        {
            var art = Surface(cell, "Portrait", Sage);
            Place(art, 0, 0, width, height);
            var texture = portrait(member.name);
            if (texture == null)
            {
                Label(art, member.name.Substring(0, 1), 35, Ink, 0, 0, width, height, TextAnchor.MiddleCenter);
                return;
            }
            var image = Node(art, "Character").gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = texture;
            float scale = Mathf.Min(width / texture.width, height / texture.height);
            Place(image.rectTransform, (width - texture.width * scale) / 2, (height - texture.height * scale) / 2,
                texture.width * scale, texture.height * scale);
        }

        private float Sessions(RectTransform panel, Artist artist, Skill selected, bool busy, float width, float titleH)
        {
            int count = artist.skills.Length;
            int columns = width >= count * 96 ? count : (count + 1) / 2;
            float step = (width - Gap) / columns;
            float height = Mathf.Clamp(titleH * 1.36f, 54, 74);
            for (int i = 0; i < count; i++)
            {
                var item = artist.skills[i];
                bool chosen = item == selected;
                var button = ui.Button(panel, "Skill " + item.name, chosen ? Selected : Control, () => selectSkill(item));
                button.interactable = !busy;
                var cell = (RectTransform)button.transform;
                float w = step - Gap;
                Place(cell, Gap + i % columns * step, titleH + i / columns * (height + 8), w, height);
                if (chosen) Place(Surface(cell, "Selected", Accent), 0, 0, w, 4);
                Label(cell, item.name, 22, chosen ? Accent : Ink, 4, 3, w - 8, height / 2, TextAnchor.MiddleCenter);
                Label(cell, Rank(item.rank), 18, Muted, 4, height / 2, w - 8, height / 2 - 2, TextAnchor.MiddleCenter);
            }
            return titleH + ((count + columns - 1) / columns) * (height + 8);
        }

        private void Job(RectTransform panel, Offer item, string reason, bool busy, float top, float width, float step)
        {
            bool available = reason == null;
            var row = Surface(panel, "Gig " + item.name, CanvasColor);
            float w = width - 2 * Gap, h = step - 6;
            Place(row, Gap, top + 3, w, h);
            float action = Mathf.Min(140, w * .22f);
            float left = (w - action - 24) * .51f;
            float right = w - action - left - 24;
            float line = Mathf.Min(38, h / 2);
            string rank = item.sessionId == 0 ? "세션 무관" : Rank(item.requiredRank) + " 이상";
            string location = item.usesBooth ? "녹음 부스" : "외부";
            Label(row, item.name, 23, available ? Ink : Muted, 14, h / 2 - line, left - 18, line);
            Label(row, $"{rank}  ·  {location}", 18, Muted, 14, h / 2, left - 18, line);
            Label(row, $"{item.minutes}분   ·   +{item.pay:N0}", 23, available ? Mint : Muted,
                left, h / 2 - line, right, line);
            string growth = item.expGain > 0 ? $"세션 경험치 최대 +{item.expGain}" : "세션 경험치 없음";
            Label(row, growth, 18, Muted, left, h / 2, right, line);
            float buttonH = Mathf.Min(60, h - 8);
            Button(row, reason ?? "배정하기", () => confirm(item), w - action - 8, (h - buttonH) / 2,
                action, buttonH, available && !busy, true);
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

        internal RectTransform Confirm(Artist artist, Offer item, int agencyExp, UnityAction cancel, UnityAction start)
        {
            var overlay = Dialog("일감 확인", 342, out var panel);
            Label(panel, $"{artist.name}  ·  {item.name}", 28, Ink, 24, 15, 472, 50);
            string location = item.usesBooth ? "녹음 부스 1개 사용" : "외부";
            Label(panel, $"{location}   ·   {item.minutes}분   ·   보수 +{item.pay:N0}", 23, Accent, 24, 70, 472, 42);
            string gain = item.expGain == 0 ? "" : $"   ·   {item.sessionName} 최대 +{item.expGain}";
            Label(panel, $"기획사 경험치 +{agencyExp}" + gain, 21, Mint, 24, 114, 472, 40);
            Label(panel, "완료되면 보수가 자동으로 들어와요.\n배정 후에는 취소할 수 없어요.", 21, Muted, 24, 165, 472, 74);
            Button(panel, "취소", cancel, 24, 260, 202, 58);
            Button(panel, "배정 확정", start, 238, 260, 258, 58, true, true);
            return overlay;
        }

        internal RectTransform Sending()
        {
            var overlay = Dialog("일감 배정", 120, out var panel);
            Label(panel, "일감을 배정하고 있어요.", 23, Ink, 16, 10, 488, 100, TextAnchor.MiddleCenter);
            return overlay;
        }

        internal RectTransform History(Result[] recent, UnityAction close)
        {
            int count = Math.Min(recent.Length, 6);
            var overlay = Dialog("정산 기록", 148 + count * 72, out var panel);
            Label(panel, "최근 정산 기록", 28, Ink, 24, 10, 472, 54);
            for (int i = 0; i < count; i++)
            {
                var item = recent[i];
                var row = Surface(panel, "Completed", Control);
                Place(row, 20, 64 + i * 72, 480, 66);
                Label(row, $"{item.artistName}  ·  {item.gigName}", 22, Ink, 14, 0, 330, 36);
                Label(row, $"+{item.pay:N0}", 23, Mint, 344, 0, 122, 36, TextAnchor.MiddleRight);
                bool promoted = item.afterRank > item.beforeRank;
                string extra = item.expGain == 0 ? "" : $"   ·   세션 +{item.expGain}";
                if (promoted) extra += $"   ·   {Rank(item.beforeRank)} → {Rank(item.afterRank)} 승급";
                Label(row, $"기획사 경험치 +{item.agencyExp}" + extra, 19, promoted ? Accent : Muted, 14, 32, 452, 32);
            }
            Button(panel, "닫기", close, 20, 72 + count * 72, 480, 56);
            return overlay;
        }
    }
}
