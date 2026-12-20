using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Production.StudioText;

namespace MusicTycoon.Features.Production
{
    /// <summary>SCR-009 · 010. Genre and targets on the left (top when tall), one channel per session, one main button.</summary>
    internal sealed class ProductionBoardView : IStudioView
    {
        private sealed class Meter
        {
            internal Text Value;
            internal RectTransform Fill;
            internal float From, To, Goal;
        }

        private const float Animation = .25f;
        private readonly ProductionScreen screen;
        private readonly KitPage page;
        private readonly RectTransform body;
        private readonly Meter[] meters = new Meter[3];
        private readonly float builtAt = Time.unscaledTime;
        private RectTransform placed;

        internal ProductionBoardView(ProductionScreen screen, KitPage page)
        {
            this.screen = screen;
            this.page = page;
            body = page.Clear("곡 제작", .62f);
            var plan = screen.Forecast();
            float bottom = page.FooterTop - 16;
            if (page.Tall)
            {
                Song(plan, 20, page.Top, page.Width - 40, 282);
                float y = page.Top + 298, w = (page.Width - 54) / 2, h = (bottom - 50 - y - 14) / 2;
                for (int i = 0; i < screen.Genre.sessions.Length; i++)
                    Channel(screen.Genre.sessions[i], 20 + i % 2 * (w + 14), y + i / 2 * (h + 14), w, h);
            }
            else
            {
                Song(plan, 20, page.Top, 330, bottom - page.Top);
                int count = screen.Genre.sessions.Length;
                float w = (page.Width - 40 - 330 - 16 - 12 * (count - 1)) / count;
                for (int i = 0; i < count; i++) Channel(screen.Genre.sessions[i], 366 + i * (w + 12), page.Top, w, bottom - page.Top);
            }
            Footer(plan);
            Tick();
        }

        public void Tick()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - builtAt) / Animation);
            foreach (var meter in meters)
            {
                float value = Mathf.Lerp(meter.From, meter.To, t);
                meter.Value.text = Money(Mathf.RoundToInt(value));
                meter.Fill.anchorMax = new Vector2(Mathf.Clamp(value / Mathf.Max(1, meter.Goal), .02f, 1), 1);
            }
            if (placed != null) placed.localScale = Vector3.one * (1 + .08f * (1 - t));
        }

        private void Song(Forecast plan, float x, float y, float w, float h)
        {
            var genre = screen.Genre;
            Color color = Theme.Genre(genre.code);
            var card = Ui.Card(body, "Song");
            Ui.Place(card, x, y, w, h);

            var tabs = Ui.Place(Ui.Node(card, "Genres"), 16, 16, w - 32, 60);
            screen.GuideGenre = tabs;
            float tab = (w - 32 - 8 * (screen.Board.genres.Length - 1)) / screen.Board.genres.Length;
            for (int i = 0; i < screen.Board.genres.Length; i++)
            {
                var choice = screen.Board.genres[i];
                bool on = choice.id == genre.id;
                var button = Ui.Button(tabs, choice.name, on ? ButtonKind.Secondary : ButtonKind.Quiet, choice.name, null, null,
                    () => screen.ChooseGenre(choice), tab, 60);
                Ui.Place(button, i * (tab + 8), 0, tab, 60);
                var face = button.transform.Find("Face");
                if (on)
                {
                    face.Find("Line").gameObject.SetActive(false);
                    Ui.Place(Ui.Shape(face, "Mark", Shapes.Fill(2), color), 8, 56, tab - 16, 4);
                }
                var dot = Ui.Shape(face.Find("Row"), "Dot", Shapes.Fill(6), Theme.Genre(choice.code));
                dot.transform.SetAsFirstSibling();
                dot.rectTransform.sizeDelta = new Vector2(12, 12);
                dot.gameObject.AddComponent<LayoutElement>().preferredWidth = 12;
            }

            var target = genre.target;
            Ui.Place(Ui.Record(card, 104, color), 16, 92, 104, 104);
            if (!target.allUnlocked)
                Ui.Line(card, "?", 32, Theme.Bg, 16, 92, 104, 104, false, TextAnchor.MiddleCenter, Theme.Display);
            Ui.Line(card, target.allUnlocked ? "다시 만드는 곡" : "다음 해금곡", Theme.Caption, Theme.Muted, 136, 92, w - 150, 30);
            Ui.Shrink(Ui.Line(card, StudioText.Song(target), Theme.Title, Theme.Ink, 136, 122, w - 150, 38, true), 16);
            Ui.Line(card, target.allUnlocked ? "모두 해금했어요" : "기준을 넘기면 공개", Theme.Caption, Theme.Muted, 136, 160, w - 150, 30);

            bool tall = page.Tall;
            float cell = tall ? (w - 72) / 3 : w - 32;
            for (int i = 0; i < 3; i++)
                meters[i] = Row(card, plan, i, tall ? 16 + i * (cell + 20) : 16, tall ? 212 : 212 + i * Mathf.Min(64, (h - 228) / 3), cell);
        }

        private Meter Row(Transform card, Forecast plan, int index, float x, float y, float w)
        {
            var (icon, label, value, goal) = index switch
            {
                0 => ("users", "파트", plan.Parts, 4L),
                1 => ("star", page.Tall ? "평점" : "예상 평점", plan.Score, plan.Target.requiredScore),
                _ => ("coin", page.Tall ? "매출" : "예상 매출", (long)plan.Revenue, plan.Target.requiredRevenue)
            };
            Color color = value >= goal ? Theme.Teal : Theme.Coral;
            var max = Ui.Line(card, " / " + Money(goal), Theme.Caption, Theme.Muted, x, y, w, 34, false, TextAnchor.MiddleRight);
            float right = max.preferredWidth;
            var number = Ui.Line(card, Money(value), Theme.Body, color, x, y, w - right, 34, true, TextAnchor.MiddleRight);
            var name = Ui.Line(card, label, Theme.Caption, Theme.Muted, x + 28, y, w, 34);
            // 1,200 / 1,050 and the icon do not fit side by side in a narrow column.
            if (28 + name.preferredWidth + 8 + number.preferredWidth + right > w) name.rectTransform.anchoredPosition -= new Vector2(28, 0);
            else Ui.Icon(card, icon, 22, Theme.Muted, x, y + 6);
            if (index == 2 && screen.Genre.streakPenaltyPercent > 0)
            {
                string percent = $"−{screen.Genre.streakPenaltyPercent}%";
                if (page.Tall) Ui.Line(card, percent, Theme.Caption, Theme.Coral, x, y - 26, w, 28, true, TextAnchor.MiddleRight);
                else Ui.Line(card, percent, Theme.Caption, Theme.Coral, x + 28 + name.preferredWidth + 8, y, 80, 34, true);
                Ui.Touch(Ui.Place(Ui.Node(card, "Streak"), x, y - 16, w, 76),
                    () => screen.Notice("20분 안에 같은 장르를 또 내면 매출이 줄어요"));
            }
            var bar = Ui.Bar(card, 0, color);
            Ui.Place(bar, x, y + 38, w, 12);
            float before = screen.Shown[index];
            screen.Shown[index] = value;
            return new Meter { Value = number, Fill = (RectTransform)bar.transform.Find("Value"), From = before, To = value, Goal = goal };
        }

        private void Channel(ProductionApi.Session session, float x, float y, float w, float h)
        {
            string icon = Icon(session.name);
            RectTransform card;
            if (!screen.Picks.TryGetValue(session.id, out var artist))
            {
                card = Ui.Place(Ui.Node(body, "+ 아티스트 투입"), x, y, w, h);
                Ui.Fill(Ui.Shape(card, "Face", Shapes.Fill(18), Theme.Alpha(Theme.Surface, .78f)).rectTransform);
                Ui.Fill(Ui.Shape(card, "Line", Shapes.Dashed(18, 2), Theme.LineStrong, Image.Type.Tiled).rectTransform);
                Ui.Touch(card, () => screen.OpenPicker(session.id));
                float middle = h / 2;
                var name = Ui.Line(card, session.name, Theme.Body, Theme.Muted, 0, middle - 106, w, 40, true, TextAnchor.MiddleCenter);
                Ui.Icon(card, icon, 26, Theme.Muted, (w - name.preferredWidth) / 2 - 36, middle - 99);
                var plus = Ui.Shape(card, "Plus", Shapes.Circle, Theme.Alpha(Theme.Amber, .14f), Image.Type.Simple);
                Ui.Place(plus, w / 2 - 38, middle - 48, 76, 76);
                Ui.Fill(Ui.Shape(plus.transform, "Line", Shapes.Ring(38, 2), Theme.Amber).rectTransform);
                Ui.Icon(plus.transform, "plus", 38, Theme.Amber, 19, 19);
                Ui.Line(card, "아티스트 투입", Theme.Caption, Theme.Ink, 0, middle + 42, w, 36, true, TextAnchor.MiddleCenter);
            }
            else
            {
                int rank = artist.RankIn(session.id);
                card = Ui.Place(Ui.Card(body, "Slot " + session.name), x, y, w, h);
                Ui.Touch(card, () => screen.OpenPicker(session.id));
                Ui.Icon(card, icon, 26, Theme.Teal, 14, 19);
                Ui.Line(card, session.name, Theme.Body, Theme.Ink, 48, 8, w - 110, 48, true).horizontalOverflow = HorizontalWrapMode.Overflow;
                Ui.Place(Ui.Button(card, "빼기 " + session.name, ButtonKind.Secondary, null, "close", null,
                    () => screen.Remove(session.id), 52, 52), w - 60, 6, 52, 52);
                Ui.Place(Ui.Portrait(card, Portraits.Find(artist.name), 0), 2, 64, w - 4, h - 64 - 120);
                Ui.Line(card, artist.name, Theme.Body, Theme.Ink, 14, h - 114, w - 90, 36, true);
                Ui.Line(card, Rank(rank), Theme.Caption, Theme.Muted, w - 94, h - 114, 80, 36, false, TextAnchor.MiddleRight);
                Ui.Place(Ui.Ranks(card, rank), 14, h - 74, 92, 8);
                Sound(card, session.slotOrder, screen.Listening, 14, h - 54, w - 28, 38);
                if (screen.JustPlaced == session.id)
                {
                    placed = card;
                    card.pivot = new Vector2(.5f, .5f); // grow from the middle
                    card.anchoredPosition += new Vector2(w / 2, -h / 2);
                }
            }
            if (session.code == "VOCAL") screen.GuideVocalSlot = card;
        }

        internal static void Sound(Transform card, int seed, bool playing, float x, float y, float w, float h, int bars = 14)
        {
            var holder = Ui.Isolate(Ui.Place(Ui.Node(card, "Sound"), x, y, w, h));
            var equalizer = Ui.Fill(Ui.Node(holder, "Equalizer")).gameObject.AddComponent<Equalizer>();
            equalizer.Bars = bars;
            equalizer.color = Theme.Teal;
            equalizer.Seed = seed;
            equalizer.Playing = playing;
            equalizer.raycastTarget = false;
        }

        private void Footer(Forecast plan)
        {
            float y = page.FooterTop;
            Ui.Place(Ui.Button(body, "미리듣기", ButtonKind.Sound, null, screen.Listening ? "pause" : "headphones", null,
                screen.ToggleListen, 72), 20, y, 72, 72);
            Ui.Place(Ui.Button(body, "추천 배치", ButtonKind.Secondary, "추천 배치", "star", null, screen.Recommend), 104, y, 180, 72);
            // SCR-030: the manager explains the lineup for the next song (the advice endpoint); placing stays manual.
            Ui.Place(Ui.Button(body, "Ask manager", ButtonKind.Secondary, null, "info", null,
                () => AiManager.AiManagerScreen.Open("Production",
                    $"지금 {screen.Genre?.name ?? "이 장르"} 누구를 어디에 넣어?"), 72), 296, y, 72, 72);

            float width = page.Tall ? 250 : 280;
            Button main;
            if (plan.Parts == 0)
                main = Ui.Button(body, "제작", ButtonKind.Blocked, "멤버를 넣어 주세요", "lock");
            else if (screen.BoothBusy)
                main = Ui.Button(body, "제작", ButtonKind.Blocked, "녹음실 사용 중", "lock");
            else if (plan.Missing > 0)
                main = Ui.Button(body, "일감 구하러 가기", ButtonKind.Primary, "일감 구하러 가기", "briefcase", null, () => UIRouter.Open("Gig"));
            else
                main = Ui.Button(body, "제작", ButtonKind.Primary, plan.Parts < 4 ? "이대로 제작" : "제작", "coin",
                    plan.Cost == 0 ? "무료" : Money(plan.Cost), screen.StartProduction);
            Ui.Place(main, page.Width - 20 - width, y, width, 72);
            screen.GuidePrimary = plan.Parts > 0 && !screen.BoothBusy ? (RectTransform)main.transform : null;

            var (note, good) = Reason(plan);
            string detail = plan.Parts == 0 ? "" : plan.Missing > 0
                ? $"제작비 {Money(plan.Cost)} · 지금 {Money(plan.Cost - plan.Missing)}"
                : $"녹음 {Duration(plan.Seconds)} · 끝나면 알려 드려요";
            if (screen.CurrentNotice != null) (note, good) = (screen.CurrentNotice, false);
            Color color = good ? Theme.Teal : Theme.Coral;
            if (page.Tall)
            {
                Ui.Line(body, good && plan.Parts > 0 ? $"{note} · 녹음 {Duration(plan.Seconds)}" : note, Theme.Body, color,
                    20, y - 50, page.Width - 40, 34, true, TextAnchor.MiddleCenter);
                return;
            }
            float x = 380, w = page.Width - 20 - width - 12 - x;
            Ui.Line(body, note, Theme.Body, color, x, detail == "" ? y + 18 : y + 4, w, 34, true, TextAnchor.MiddleRight);
            if (detail != "") Ui.Line(body, detail, Theme.Caption, Theme.Muted, x, y + 38, w, 28, false, TextAnchor.MiddleRight);
        }

        /// <summary>Only the most important reason: money, empty parts, score, revenue, then good news.</summary>
        private (string, bool) Reason(Forecast plan)
        {
            if (plan.Parts == 0) return ("빈 채널을 눌러 멤버를 넣으세요", true);
            if (screen.BoothBusy) return ("녹음실을 쓰고 있어요", false);
            if (plan.Missing > 0) return ($"제작비가 {Money(plan.Missing)} 모자라요", false);
            if (plan.Target.allUnlocked) return ("모두 해금했어요. 한 번 더 만들어요", true);
            if (plan.Parts < 4) return ("빈 파트가 있으면 해금되지 않아요", false);
            if (plan.Score < plan.Target.requiredScore)
                return ($"평점이 {plan.Target.requiredScore - plan.Score} 모자라요. 그래도 발매할 수 있어요", false);
            if (plan.Revenue < plan.Target.requiredRevenue)
                return ($"매출이 {Money(plan.Target.requiredRevenue - plan.Revenue)} 모자라요. 그래도 발매할 수 있어요", false);
            return ("해금 기준을 모두 넘었어요", true);
        }
    }
}
