using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Unlock;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    /// <summary>SCR-002. Both shortcuts follow the same server goal. The checklist never chooses the next action.</summary>
    internal sealed class HubGoals
    {
        private readonly RectTransform card, detail, panel, close, highlight, progress, earned, experience, gained;
        private readonly Button action, shortcut, askManager;
        private readonly Text title, value, heading, amount;
        private readonly Image coin;
        private readonly Step[] steps = new Step[5];
        private HubGoal goal;
        private int current;
        internal bool Expanded => detail.gameObject.activeSelf;

        internal HubGoals(RectTransform parent, RectTransform overlayParent, Action<HubGoal> navigate)
        {
            card = Ui.Card(parent, "Goal card");
            Ui.Touch(card, Expand);
            Ui.Icon(card, "pointer", 22, Theme.Amber, 17, 19);
            Ui.Line(card, "다음 목표", Theme.Caption, Theme.Amber, 46, 13, 160, 34, true);
            title = Ui.Shrink(Ui.Label(card, "", Theme.Title, Theme.Ink, true), Theme.Caption);
            value = Ui.Label(card, "", Theme.Caption, Theme.Muted, false, TextAnchor.MiddleRight);
            progress = Ui.Shape(card, "Progress", Shapes.Fill(6), Theme.Track).rectTransform;
            earned = Ui.Fill(Ui.Shape(progress, "Value", Shapes.Fill(6), Theme.Teal).rectTransform);
            action = Ui.Button(card, "Goal action", ButtonKind.Primary, "바로 가기", "mic", click: Go, height: 64);
            action.GetComponentInChildren<Text>(true).fontSize = Theme.Caption;

            detail = Ui.Fill(Ui.Node(overlayParent, "Goals detail"));
            var shade = Ui.Fill(Ui.Node(detail, "Dismiss goals"));
            Ui.Touch(shade, Close).GetComponent<Image>().color = Theme.Alpha(Theme.Track, .76f);
            panel = Ui.Card(detail, "Goal steps", radius: 26);
            // Block clicks on the sheet itself without closing it or forwarding them to the hub.
            panel.gameObject.AddComponent<Image>().color = Color.clear;
            Ui.Line(panel, "다음 목표", Theme.Caption, Theme.Amber, 23, 16, 160, 32, true);
            heading = Ui.Shrink(Ui.Label(panel, "", Theme.Heading, Theme.Ink, true), Theme.Caption);
            close = (RectTransform)Ui.Button(panel, "닫기", ButtonKind.Secondary, null, "close",
                click: Close, width: 64, height: 64).transform;
            close.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);

            highlight = Ui.Shape(panel, "Current step", Shapes.Fill(14), Theme.Alpha(Theme.Amber, .1f)).rectTransform;
            Ui.Fill(Ui.Shape(highlight, "Border", Shapes.Ring(14, 2), Theme.Amber).rectTransform);
            for (int i = 0; i < steps.Length; i++) steps[i] = new Step(panel, i + 1);
            amount = Ui.Label(highlight, "", Theme.Body, Theme.Ink, true, TextAnchor.MiddleRight);
            experience = Ui.Shape(highlight, "Experience", Shapes.Fill(5), Theme.Track).rectTransform;
            gained = Ui.Fill(Ui.Shape(experience, "Value", Shapes.Fill(5), Theme.Amber).rectTransform);
            coin = Ui.Icon(highlight, "coin", 22, Theme.Amber);
            shortcut = Ui.Button(panel, "Goal detail action", ButtonKind.Primary, "바로 가기", "mic", click: Go);
            // SCR-030: the manager explains this goal; the shortcut stays the way to act on it.
            askManager = Ui.Button(panel, "Ask manager", ButtonKind.Secondary, "매니저에게 묻기", "info", click: Ask);
            card.gameObject.SetActive(false);
            Close();

            void Go()
            {
                Close();
                if (goal != null) navigate(goal);
            }

            void Ask()
            {
                Close();
                AiManager.AiManagerScreen.Open("Hub");
            }
        }

        private void Expand()
        {
            if (goal == null) return;
            detail.SetAsLastSibling();
            detail.gameObject.SetActive(true);
        }

        internal void Close() => detail.gameObject.SetActive(false);

        internal void Refresh(HubHudSnapshot? hud, SongsApi.Showcase songs, bool visible)
        {
            goal = visible ? hud?.Goal : null;
            if (goal == null)
            {
                card.gameObject.SetActive(false);
                Close();
                return;
            }

            string song = SongName(goal);
            string count = $"{goal.have:N0} / {goal.need:N0}";
            var (headline, metric, caption, icon) = goal.code switch
            {
                "FIRST_RECRUIT" => ("첫 멤버를 만나요", "멤버 " + count, "영입하기", "userplus"),
                "RELEASE" => ("녹음이 끝났어요", "파트 " + count, "발매하기", "disc"),
                "RECORDING" => (song + " 해금", "파트 " + count, "녹음 보러 가기", "mic"),
                "FIRST_SONG" => ("첫 곡을 만들어요", "", "곡 만들러 가기", "mic"),
                "EARN" => ("재화", count, "일감 구하기", "briefcase"),
                "RECRUIT" => ("멤버", count, "영입하기", "userplus"),
                "AGENCY_LEVEL" => ("기획사 경험치", count, "곡 만들러 가기", "mic"),
                "UPGRADE_OFFICE" => ("기획실을 넓혀요", "정원 " + count, "시설 개선", "upgrade"),
                "TRAIN" => ("평점", count, "훈련하기", "train"),
                "CHALLENGE" => (song + " 해금 도전", "평점 " + count, "곡 만들러 가기", "mic"),
                _ => (null, null, null, null)
            };
            card.gameObject.SetActive(headline != null);
            if (headline == null)
            {
                Close();
                return;
            }

            title.text = headline;
            value.text = goal.need > 0 ? metric : "";
            progress.gameObject.SetActive(goal.need > 0);
            float ratio = goal.need > 0 ? Mathf.Clamp01((float)goal.have / goal.need) : 0;
            earned.anchorMax = new Vector2(ratio, 1);
            earned.gameObject.SetActive(ratio > 0);
            SetAction(action, caption, icon);
            SetAction(shortcut, caption, icon);

            heading.text = song + " 해금까지";
            FillSteps(hud.Value, songs);
            ArrangeProgress(card.rect.width);
            ArrangeSteps(panel.rect.width, panel.rect.height);
        }

        private static void SetAction(Button button, string caption, string icon)
        {
            button.GetComponentInChildren<Text>(true).text = caption;
            var image = button.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>();
            image.sprite = Resources.Load<Sprite>("Icons/ic_" + icon);
        }

        private static string SongName(HubGoal goal)
        {
            if (goal.unlockOrder < 1 || string.IsNullOrWhiteSpace(goal.genreName)) return "다음 곡";
            string order = goal.unlockOrder switch { 1 => "첫", 2 => "두 번째", 3 => "세 번째", _ => goal.unlockOrder + "번째" };
            return $"{goal.genreName} {order} 곡";
        }

        private void FillSteps(HubHudSnapshot hud, SongsApi.Showcase showcase)
        {
            // A later song can require a higher agency level even with a full band.
            bool level = goal.code == "AGENCY_LEVEL";
            int members = hud.ArtistCount;
            current = goal.code switch
            {
                "AGENCY_LEVEL" => 1,
                "UPGRADE_OFFICE" => 2,
                "CHALLENGE" or "TRAIN" => 4,
                "EARN" when goal.unlockOrder > 0 => 4,
                _ when members < 3 => 0,
                _ when hud.AgencyLevel < 2 => 1,
                _ when hud.ArtistCapacity < 4 => 2,
                _ when members < 4 => 3,
                _ => 4
            };
            int target = level ? hud.AgencyLevel + 1 : 2;
            var song = Array.Find(showcase?.songs ?? Array.Empty<SongsApi.Song>(),
                s => s is { next: true } && s.genreName == goal.genreName && s.unlockOrder == goal.unlockOrder);
            string challenge = song is { requiredScore: > 0, requiredRevenue: > 0 }
                ? $"평점 {song.requiredScore} · 매출 {song.requiredRevenue:N0} 넘기" : "평점과 매출 기준 넘기";

            steps[0].Set("멤버 3명 모으기", hud.HasRoster ? $"현재 멤버 {members}명" : "기획실에서 멤버를 영입해요", members >= 3, current == 0);
            steps[1].Set($"기획사 Lv.{target} 되기", "곡을 발매하면 경험치가 올라요", hud.AgencyLevel >= target, current == 1);
            steps[2].Set("기획실 Lv.2로 개선", "정원이 3명에서 4명으로 늘어요", hud.ArtistCapacity >= 4, current == 2);
            steps[3].Set("네 번째 멤버 영입", "네 파트를 모두 채울 수 있어요", members >= 4, current == 3);
            steps[4].Set(challenge, "한 번의 발매로 두 기준을 넘겨요", false, current == 4);
            // A recording takes priority on the card, but the sheet still shows the level milestone.
            long exp = level ? goal.have : hud.AgencyExp;
            long need = level ? goal.need : hud.NextLevelExp ?? 0;
            bool showExp = current == 1 && exp >= 0 && need > 0;
            experience.gameObject.SetActive(showExp);
            gained.gameObject.SetActive(exp > 0);
            if (showExp) gained.anchorMax = new Vector2(Mathf.Clamp01((float)exp / need), 1);
            coin.gameObject.SetActive(!showExp && goal.cost > 0);
            amount.text = showExp ? $"{exp:N0} / {need:N0}" : goal.cost > 0 ? goal.cost.ToString("N0") : "";
        }

        internal void Arrange(float x, float y, float w, float h, float screenWidth, float screenHeight)
        {
            Ui.Place(card, x, y, w, h);
            Ui.Place(action, 17, h - 81, w - 34, 64);
            ArrangeProgress(w);

            bool wide = screenWidth >= screenHeight;
            float width = wide ? Mathf.Min(640, screenWidth) : screenWidth;
            float top = wide ? 0 : Mathf.Clamp(screenHeight - 630, 0, 120);
            float height = screenHeight - top;
            Ui.Place(panel, screenWidth - width, top, width, height);
            Ui.Place(heading, 23, 46, width - 126, 42);
            Ui.Place(close, width - 87, 22, 64, 64);
            float ask = Mathf.Min(230, (width - 58) / 2);
            Ui.Place(shortcut, 23, height - 93, width - 58 - ask, 72);
            Ui.Place(askManager, width - 23 - ask, height - 93, ask, 72);
            ArrangeSteps(width, height);
        }

        private void ArrangeProgress(float width)
        {
            // A later song's challenge title must fit even on the narrower landscape card.
            float inset = width < 266 ? 10 : 17;
            Ui.Place(title, inset, progress.gameObject.activeSelf ? 51 : 65, width - 2 * inset, 42);
            float label = Mathf.Ceil(value.preferredWidth) + 2;
            Ui.Place(value, width - 17 - label, 96, label, 34);
            Ui.Place(progress, 17, 107, width - 46 - label, 12);
        }

        private void ArrangeSteps(float width, float height)
        {
            float row = Mathf.Min(width < height && height > 680 ? 91 : 81, (height - 207) / steps.Length);
            float w = width - 46;
            Ui.Place(highlight, 23, 98 + row * current, w, row);
            Ui.Place(amount, w - 184, row / 2 - (experience.gameObject.activeSelf ? 26 : 18), 166, 36);
            Ui.Place(experience, w - 168, row / 2 + 13, 150, 10);
            Ui.Place(coin, w - 48 - amount.preferredWidth, row / 2 - 11, 22, 22);
            for (int i = 0; i < steps.Length; i++)
                steps[i].Arrange(98 + row * i, w, row, i == current && amount.text.Length > 0);
        }

        private sealed class Step
        {
            private readonly RectTransform root;
            private readonly Image badge, check;
            private readonly Text number, name, note;

            internal Step(Transform panel, int index)
            {
                root = Ui.Node(panel, "Step " + index);
                badge = Ui.Shape(root, "Number", Shapes.Circle, Theme.Amber, Image.Type.Simple);
                number = Ui.Label(badge.transform, index.ToString(), Theme.Body, Theme.AmberInk, true, TextAnchor.MiddleCenter);
                Ui.Fill(number.rectTransform);
                check = Ui.Icon(badge.transform, "check", 26, Theme.TealInk);
                Ui.Fill(check.rectTransform, 9, 9, 9, 9);
                name = Ui.Shrink(Ui.Label(root, "", Theme.Body, Theme.Ink, true), Theme.Caption);
                note = Ui.Label(root, "", Theme.Caption, Theme.Muted);
            }

            internal void Set(string title, string subtitle, bool done, bool active)
            {
                badge.sprite = active || done ? Shapes.Circle : Shapes.Dial;
                badge.color = active ? Theme.Amber : done ? Theme.Teal : Theme.LineStrong;
                check.enabled = done && !active;
                number.enabled = !check.enabled;
                number.color = active ? Theme.AmberInk : Theme.Disabled;
                name.color = done || active ? Theme.Ink : Theme.Disabled;
                name.text = title;
                note.text = subtitle;
            }

            internal void Arrange(float y, float w, float h, bool showValue)
            {
                Ui.Place(root, 23, y, w, h);
                Ui.Place(badge, 18, h / 2 - 22, 44, 44);
                float lineWidth = w - 92 - (showValue ? 160 : 0);
                Ui.Place(name, 78, h / 2 - 31, lineWidth, 34);
                Ui.Place(note, 78, h / 2 + 1, lineWidth, 30);
            }
        }
    }
}
