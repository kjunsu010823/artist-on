using System;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Recruit
{
    // Each result is a single tappable column. Row labels stay aligned across all four rolls.
    internal sealed class FirstRecruitView
    {
        private static readonly Color Mint = new Color32(115, 218, 193, 255);
        private static readonly Color Slate = new Color32(43, 53, 66, 255);
        private static readonly Color Teal = new Color32(34, 68, 68, 255);
        private static readonly string[] Ranks = { "입문", "실무", "숙련", "전문" };
        private readonly RectTransform page;
        private readonly HubWidgets ui;
        private readonly float w, h;
        private const float Gap = 12;
        internal RectTransform Choices { get; private set; }

        internal FirstRecruitView(RectTransform page, HubWidgets ui, Vector2 size)
        {
            this.page = page;
            this.ui = ui;
            w = size.x - Gap * 2;
            h = size.y;
            Label(page, "첫 아티스트 영입", 30, Ink, Gap, 10, w - 155, 50);
            ActionButton(page, "기획실로", Control, Ink, () => UIRouter.Close(), Gap + w - 138, 10, 138, 50);
        }

        private Text Label(Transform parent, string copy, int fontSize, Color color, float x, float y,
            float width, float height, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = ui.Text(parent, "Label", copy, fontSize, color, align);
            label.supportRichText = false;
            Place(label.rectTransform, x, y, width, height);
            return label;
        }

        private Button ActionButton(Transform parent, string label, Color bg, Color ink, UnityAction onClick,
            float x, float y, float width, float height)
        {
            var button = ui.CaptionButton(parent, label, label, bg, ink, onClick, out _);
            Place((RectTransform)button.transform, x, y, width, height);
            return button;
        }

        internal RectTransform Status(string message, bool loading, UnityAction reload)
        {
            Label(page, message, 22, Ink, Gap, h / 2 - 58, w, 58, TextAnchor.MiddleCenter);
            return loading ? null : (RectTransform)ActionButton(page, "기록 다시 확인", Selected,
                Accent, reload, Gap + (w - 220) / 2, h / 2 + 14, 220, 56).transform;
        }

        internal RectTransform Actions(string left, UnityAction secondary, string right, UnityAction primary,
            bool canUseLeft = true, bool canUseRight = true)
        {
            float a = (w - Gap) * .44f;
            ActionButton(page, left, Control, Ink, secondary, Gap, h - 72, a, 60).interactable = canUseLeft;
            var button = ActionButton(page, right, Accent, CanvasColor, primary, 2 * Gap + a, h - 72, w - Gap - a, 60);
            button.interactable = canUseRight;
            return (RectTransform)button.transform;
        }

        internal void Draw(FirstRecruitApi.Result data, Texture2D art, int selected, bool busy,
            string message, Action<int> choose)
        {
            bool wide = w > h;
            // The roll columns, reroll and confirm buttons form one free recruitment choice.
            Choices = Node(page, "Free recruitment choices");
            Place(Choices, Gap, 72, w, h - 84);
            float body = h - 156;
            float heroW = wide ? (w - Gap) * .38f : w;
            float heroH = wide ? body : Mathf.Min(body * .42f, body - 380);
            Hero(data, art, heroW, heroH);
            float x = wide ? heroW + 2 * Gap : Gap;
            float y = wide ? 72 : 72 + heroH + Gap;
            float width = wide ? w - heroW - Gap : w;
            float height = wide ? body : body - heroH - Gap;
            var board = Surface(page, "Starting skill comparison", Panel);
            Place(board, x, y, width, height);
            Label(board, "세션별 초기 경험치", 23, Ink, 16, 4, width - 180, 44);
            int sum = 0;
            foreach (var skill in data.rolls[0].skills) sum += skill.exp;
            Label(board, $"합계  {sum}", 20, Mint, width - 155, 4, 139, 44, TextAnchor.MiddleRight);
            float nameWidth = Mathf.Clamp(width * .22f, 115, 176);
            int columns = data.rolls.Length + data.remainingRerolls;
            float columnWidth = (width - nameWidth - 12) / columns;
            float header = Mathf.Min(58, height * .14f);
            float row = (height - header - 92) / 6;
            var skills = data.rolls[0].skills;
            for (int i = 0; i < skills.Length; i++)
                Label(board, skills[i].name, 20, Ink, 16, 48 + header + row * i, nameWidth - 24, row);

            for (int index = 0; index < columns; index++)
            {
                int number = index + 1;
                var roll = Array.Find(data.rolls, item => item.rollNumber == number);
                bool active = selected == number;
                bool available = roll != null && !data.Recruited && !busy;
                var column = ui.Button(board, "Roll " + number, active ? Teal : roll != null ? Slate : CanvasColor,
                    available ? () => choose(number) : null);
                column.image.raycastTarget = available;
                column.enabled = available;
                float cell = columnWidth - 5;
                Place((RectTransform)column.transform, nameWidth + index * columnWidth, 48, cell, header + row * 6);
                var tag = Surface(column.transform, "Result number", active ? Mint : Control);
                Place(tag, 0, 0, cell, header);
                Label(tag, active ? number + "번 선택" : number + "번", 19, active ? CanvasColor : Muted,
                    2, 0, cell - 4, header, TextAnchor.MiddleCenter);
                for (int i = 0; i < skills.Length; i++)
                {
                    var skill = roll == null ? null : Array.Find(roll.skills, s => s.code == skills[i].code);
                    string value = skill == null ? "—" : skill.exp.ToString();
                    Color color = active ? Mint : skill != null ? Ink : Muted;
                    Label(column.transform, value, 22, color, 0, header + row * i, cell, row, TextAnchor.MiddleCenter);
                }
            }

            if (!busy)
                message = data.Recruited ? "영입 당시의 경험치예요. 확정한 결과는 바꿀 수 없어요."
                    : "원하는 결과를 누르세요. 다시 굴려도 이전 결과는 남아요.";
            Label(board, message, 18, Muted, 12, height - 43, width - 24, 41, TextAnchor.MiddleCenter);
        }

        private void Hero(FirstRecruitApi.Result data, Texture2D art, float width, float height)
        {
            var card = Surface(page, "Artist", new Color32(39, 48, 61, 255));
            Place(card, Gap, 72, width, height);
            float half = width * .49f;
            var stage = Surface(card, "Stage", new Color32(52, 66, 79, 255));
            Place(stage, 0, 0, half, height);
            var image = Node(stage, "Haram").gameObject.AddComponent<RawImage>();
            image.texture = art;
            image.raycastTarget = false;
            float scale = Mathf.Min((half - 12) / art.width, (height - 12) / art.height);
            Place(image.rectTransform, (half - art.width * scale) / 2, (height - art.height * scale) / 2,
                art.width * scale, art.height * scale);

            float x = half + 18;
            float space = width - x - 16;
            float line = Mathf.Min(54, height / 5.4f);
            float start = (height - line * 4.4f) / 2;
            Label(card, data.Recruited ? "영입 완료" : "첫 영입  ·  무료", 21, Mint, x, start, space, line);
            Label(card, data.name, 42, Ink, x, start + line, space, line * 1.25f);
            var lead = Array.Find(data.rolls[0].skills, skill => skill.code == "VOCAL");
            if (lead != null && lead.rank >= 0 && lead.rank < Ranks.Length)
                Label(card, lead.name + "   ·   " + Ranks[lead.rank], 22, Ink, x, start + line * 2.35f, space, line);
            var badge = Surface(card, "Potential", Selected);
            Place(badge, x, start + line * 3.6f, Mathf.Min(space, 132), line * .8f);
            Fill(ui.Text(badge, "Grade", "잠재력  " + data.potentialGrade, 19, Accent, TextAnchor.MiddleCenter).rectTransform);
        }
    }
}
