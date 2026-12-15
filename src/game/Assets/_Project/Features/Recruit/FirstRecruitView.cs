using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Recruit.FirstRecruitApi;

namespace MusicTycoon.Features.Recruit
{
    internal sealed class FirstRecruitView
    {
        private readonly RectTransform page;
        private readonly float w, h, heroWidth, heroHeight, x, top, width, cardHeight, footer;
        private readonly bool wide;
        internal RectTransform Choices { get; private set; }

        internal FirstRecruitView(RectTransform page, Vector2 size)
        {
            this.page = page;
            w = size.x;
            h = size.y;
            wide = w >= h + Theme.Hud;
            footer = h - Theme.Pad - Theme.ButtonHeight;
            heroWidth = wide ? Mathf.Min(358, w * .255f) : Mathf.Min(250, w * .39f);
            heroHeight = wide ? h - 30 : Mathf.Min(270, h * .205f);
            x = wide ? 42 + heroWidth : Theme.Pad;
            width = w - x - Theme.Pad;
            top = wide ? 83 : heroHeight + 109;
            cardHeight = wide ? footer - top - 16 : Mathf.Min(310, (footer - top - 28) / 2);
        }

        internal RectTransform Status(string message, bool loading, bool slow, UnityAction reload)
        {
            if (loading)
            {
                if (slow)
                {
                    Ui.Place(Ui.Shape(page, "Loading portrait", Shapes.Fill(18), Theme.Raised),
                        20, 9, heroWidth, heroHeight);
                    var board = Ui.Place(Ui.Node(page, "Loading rolls"), x, top, width, footer - top - 16);
                    for (int i = 0; i < 4; i++)
                        PlaceCard(Ui.Shape(board, "Loading roll", Shapes.Fill(18), Theme.Raised).rectTransform, i);
                }
                return null;
            }

            Ui.Icon(page, "alert", 44, Theme.Coral, w / 2 - 22, h / 2 - 128);
            Ui.Line(page, message, 24, Theme.Ink, 20, h / 2 - 84, w - 40, 84, true, TextAnchor.MiddleCenter);
            return Ui.Place(Ui.Button(page, "기록 다시 확인", ButtonKind.Primary, "기록 다시 확인", "replay",
                click: reload), w / 2 - 135, h / 2 + 18, 270, Theme.ButtonHeight);
        }

        internal void Draw(Result data, int selected, bool busy, int reveal, Action<int> choose)
        {
            // All four cards and both free actions share the tutorial's touch aperture.
            Choices = Ui.Node(page, "Free recruitment choices");
            Ui.Place(Choices, 10, 8, w - 20, h - 18);
            Hero(data);
            float titleY = wide ? 5 : heroHeight + 25;
            string title = data.Recruited ? $"{data.name}이 들어왔어요!" : $"어떤 {data.name}이 마음에 드나요?";
            string detail = data.Recruited ? $"{selected}번 결과로 시작해요. 녹음실에서 첫 곡을 만들어 보세요."
                : "다섯 세션의 시작 실력이 달라요. 다시 굴려도 앞의 결과는 남아요.";
            Ui.Line(page, title, 26, data.Recruited ? Theme.Teal : Theme.Ink, x, titleY, width, 36, true);
            Ui.Line(page, detail, 20, Theme.Muted, x, titleY + 34, width, top - titleY - 38);

            var board = Ui.Node(page, "Starting skill comparison");
            Ui.Place(board, x, top, width, footer - top - 16);
            int scale = 1;
            foreach (var roll in data.rolls)
                foreach (var skill in roll.skills) scale = Mathf.Max(scale, skill.exp);
            for (int i = 0; i < 4; i++)
            {
                int number = i + 1;
                var roll = Array.Find(data.rolls, item => item.rollNumber == number);
                if (roll == null)
                {
                    if (!data.Recruited && data.remainingRerolls > 0) Placeholder(board, i);
                    continue;
                }

                var slot = Ui.Node(board, "Roll " + number);
                PlaceCard(slot, i);
                var picked = number == selected;
                var card = Ui.Fill(Ui.Card(slot, "Result", picked));
                var touch = Ui.Touch(slot, () => choose(number));
                touch.interactable = !busy && !data.Recruited;
                var press = slot.gameObject.AddComponent<Press>();
                press.Face = card;
                press.Depth = 0;
                DrawRoll(card, slot.sizeDelta.x, roll, picked, scale);
                if (reveal == number && Application.isPlaying) RecruitWidgets.Flip(card);
            }
        }

        private void PlaceCard(RectTransform slot, int index)
        {
            float unit = wide ? (width - Theme.Gap * 3) / 3.8f : (width - Theme.Gap) / 2;
            int col = wide ? index : index % 2;
            float left = col * (unit + Theme.Gap) - (col == 3 ? .1f * unit : 0);
            float y = wide ? 0 : index / 2 * (cardHeight + Theme.Gap);
            Ui.Place(slot, left, y, col >= 2 ? .9f * unit : unit, cardHeight);
        }

        private void DrawRoll(RectTransform card, float cell, Roll roll, bool picked, int scale)
        {
            Ui.Line(card, roll.rollNumber + "번", 24, picked ? Theme.Amber : Theme.Ink, 14, 9, 60, 38, true);
            if (picked)
            {
                Ui.Icon(card, "check", 22, Theme.Amber, cell - 76, 19);
                Ui.Line(card, "선택", 20, Theme.Amber, cell - 52, 12, 46, 34, true);
            }
            float step = Mathf.Min(40, (cardHeight - 60) / 6);
            for (int i = 0; i < roll.skills.Length; i++)
            {
                var skill = roll.skills[i];
                bool vocal = skill.code == "VOCAL";
                float center = 51 + (i + .5f) * step;
                Ui.Icon(card, RecruitWidgets.SessionIcon(skill.name), 24,
                    vocal ? Theme.Teal : Theme.Muted, 14, center - 12);
                // Ui.Bar keeps a minimum sliver for progress. An untrained skill is truly empty.
                var bar = Ui.Bar(card, skill.exp / (float)scale, vocal ? Theme.Teal : Theme.Rnb, 10);
                if (skill.exp == 0) bar.transform.GetChild(0).gameObject.SetActive(false);
                Ui.Place(bar, 46, center - 5, cell - 110, 10);
                Ui.Line(card, skill.exp.ToString(), 24, Theme.Ink, cell - 65, center - 18, 51, 36,
                    true, TextAnchor.MiddleRight);
            }
        }

        private void Placeholder(RectTransform board, int index)
        {
            var slot = Ui.Node(board, "Roll " + (index + 1));
            PlaceCard(slot, index);
            Ui.Fill(Ui.Shape(slot, "Empty", Shapes.Fill(18), Theme.Alpha(Theme.Surface, .45f)).rectTransform);
            Ui.Fill(Ui.Shape(slot, "Line", Shapes.Dashed(18, 2), Theme.LineStrong, Image.Type.Tiled).rectTransform);
            float cell = slot.sizeDelta.x;
            Ui.Icon(slot, "replay", 36, Theme.Muted, cell / 2 - 18, cardHeight / 2 - 38);
            Ui.Line(slot, "다시 굴리면 나와요", 20, Theme.Muted,
                4, cardHeight / 2, cell - 8, 40, false, TextAnchor.MiddleCenter);
        }

        private void Hero(Result data)
        {
            float span = wide ? heroWidth : w - 40;
            var hero = Ui.Place(Ui.Card(page, "Artist"), 21, 9, span, heroHeight);
            var portrait = Ui.Portrait(hero, Portraits.Find(data.name), 18);
            portrait.name = "Haram";
            Ui.Place(portrait, 0, 0, heroWidth, heroHeight);
            if (wide)
            {
                var shade = Ui.Shape(hero, "Caption shade", Shapes.Fill(18), Color.white);
                Ui.Fill(shade.rectTransform, 0, heroHeight - 210);
                var gradient = shade.gameObject.AddComponent<VerticalGradient>();
                gradient.Top = Theme.Alpha(Theme.Track, 0);
                gradient.Bottom = Theme.Track;
            }

            float left = wide ? 20 : heroWidth + 20;
            float space = span - left - 10;
            float y = wide ? heroHeight - 156 : (heroHeight - 190) / 2;
            Ui.Line(hero, data.Recruited ? "영입 완료" : "첫 멤버 · 무료", 24, Theme.Teal, left, y, space, 36, true);
            Ui.Line(hero, data.name, 40, Theme.Ink, left, y + 34, wide ? 88 : space, 56, true);
            var badge = RecruitWidgets.Grade(hero, data.potentialGrade);
            badge.name = "Potential";
            Ui.Place(badge, wide ? left + 89 : left, y + (wide ? 55 : 112), 93, 36);
            var lead = Array.Find(data.rolls[0].skills, skill => skill.code == "VOCAL");
            if (lead == null) return;
            float voice = y + (wide ? 102 : 156);
            Ui.Icon(hero, "mic", 24, Theme.Teal, left, voice + 6);
            Ui.Line(hero, $"보컬 {RecruitWidgets.Rank(lead.rank)}" + (wide ? "로 시작" : ""),
                24, Theme.Teal, left + 32, voice, space - 32, 36, true);
        }

        internal void Actions(int remaining, int selected, bool busy, bool slow, bool confirming,
            UnityAction reroll, UnityAction confirm)
        {
            bool exhausted = remaining <= 0;
            string left = exhausted ? "모두 굴렸어요" : busy && slow && !confirming ? "굴리는 중…" : "다시 굴리기";
            string right = busy && slow && confirming ? "영입하는 중…" : $"{selected}번으로 영입";
            var secondary = Ui.Button(page, $"다시 굴리기   {remaining}회 남음",
                exhausted ? ButtonKind.Blocked : ButtonKind.Secondary, left, exhausted ? "lock" : "replay",
                exhausted ? null : $"{remaining}번 남음", reroll);
            var primary = Ui.Button(page, $"{selected}번으로 무료 영입", ButtonKind.Primary, right, "userplus", "무료", confirm);
            secondary.interactable = !exhausted && !busy;
            primary.interactable = !busy;
            PlaceActions(secondary, primary);
        }

        internal RectTransform Completed(UnityAction catalog, UnityAction studio, bool ready)
        {
            var secondary = Ui.Button(page, "일반 영입", ButtonKind.Secondary, "일반 영입", "users", click: catalog);
            var primary = Ui.Button(page, "녹음실로", ButtonKind.Primary, "녹음실로", "mic", click: studio);
            secondary.interactable = primary.interactable = ready;
            return PlaceActions(secondary, primary);
        }

        private RectTransform PlaceActions(Button secondary, Button primary)
        {
            float left = wide ? 280 : width * .432f;
            float right = wide ? 290 : width - left - Theme.Gap;
            Ui.Place(secondary, w - Theme.Pad - right - Theme.Gap - left, footer, left, Theme.ButtonHeight);
            return Ui.Place(primary, w - Theme.Pad - right, footer, right, Theme.ButtonHeight);
        }
    }
}
