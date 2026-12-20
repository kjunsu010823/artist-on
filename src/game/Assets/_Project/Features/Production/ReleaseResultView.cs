using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Production.StudioText;

namespace MusicTycoon.Features.Production
{
    /// <summary>SCR-012. Cover, the three targets one after another, then the stamp or the one thing to fix.</summary>
    internal sealed class ReleaseResultView : IStudioView
    {
        private sealed class Meter
        {
            internal Text Value;
            internal RectTransform Fill;
            internal CanvasGroup Mark;
            internal float Reached;
            internal long Total;
        }

        private const float BarsFrom = .2f, BarTime = .4f, StampFrom = 1.4f, StampTime = .3f;
        private readonly ProductionScreen screen;
        private readonly KitPage page;
        private readonly RectTransform body, cover, stamp;
        private readonly Meter[] meters = new Meter[3];
        private readonly Text earned;
        private readonly ProductionApi.ReleaseResult result;
        private float heard; // a redraw after a rotation does not repeat the sounds before this time

        internal ReleaseResultView(ProductionScreen screen, KitPage page)
        {
            this.screen = screen;
            this.page = page;
            result = screen.Result;
            body = page.Clear("발매 결과", .8f, screen.LeaveResult);
            bool tall = page.Tall, failed = !result.unlockPassed;
            // Pressing anywhere jumps to the last frame of the two-second presentation.
            Ui.Touch(Ui.Fill(Ui.Node(body, "Result skip")), screen.FinishResult);
            Color genre = Theme.Genre(screen.Genre?.code);

            float area = page.FooterTop - 16 - page.Top;
            float headline = failed ? 46 : 54, title = headline + 10;
            float lastRow = failed ? 116 : result.streakPenaltyPercent > 0 ? 112 : 86;
            // The tag moves beside the title when the page is too short for its own line.
            float content = 48 + title + 34 + 180 + lastRow;
            bool inline = !tall && content + 32 > area;
            float step = inline ? 46 : 51, targets = 27 + step * 3, gap = inline ? 12 : 16;
            if (inline) content = title + 34 + targets + lastRow;
            content += gap * 2;

            float x, y, w, size;
            if (tall)
            {
                size = Mathf.Clamp(area - content - 88 - (failed ? 44 : 0), 160, failed ? 230 : 300);
                x = 20;
                w = page.Width - 40;
                float total = size + 32 + content + (failed ? 44 : 0);
                y = page.Top + Mathf.Max(0, (area - total) / 2);
                cover = Ui.Place(Ui.Cover(body, genre), (page.Width - size) / 2, y, size, size);
                y += size + 32;
            }
            else
            {
                size = Mathf.Min(failed ? 270 : 330, area - (failed ? 50 : 24));
                cover = Ui.Place(Ui.Cover(body, genre), 40, page.Top + (area - size - (failed ? 44 : 0)) / 2, size, size);
                x = 40 + size + 72;
                w = page.Width - 50 - x;
                y = page.Top + Mathf.Max(0, (area - content) / 2);
            }
            var align = tall ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            if (failed)
            {
                float middle = tall ? page.Width / 2 : 40 + size / 2;
                float row = tall ? y - 20 : page.Top + (area - size - 44) / 2 + size + 12;
                earned = Ui.Line(body, "", Theme.Body, Theme.Amber, middle - 170, row, 160, 36, true, TextAnchor.MiddleRight);
                Ui.Line(body, "경험치 +" + result.agencyExp, Theme.Body, Theme.Teal, middle + 10, row, 170, 36, true);
                if (tall) y += 30;
            }

            string heading = failed ? "조금만 더!" : result.songTitle;
            var name = Ui.Line(body, heading, (int)headline, Theme.Ink, x, y + (inline ? 0 : 48), w, title, false, align, Ui.DisplayFor(heading));
            var chip = Ui.Chip(body, result.alreadyUnlocked ? "수록곡" : result.genreName, genre);
            float chipWidth = chip.sizeDelta.x;
            Ui.Place(chip, inline ? x + Mathf.Min(w - chipWidth, name.preferredWidth + 18) : tall ? (page.Width - chipWidth) / 2 : x,
                inline ? y + (title - 40) / 2 : y, chipWidth, 40);
            y += (inline ? 0 : 48) + title;
            Ui.Line(body, failed ? "해금은 다음에. 곡은 발매돼서 돈을 벌었어요" : result.alreadyUnlocked ? "한 번 더 발매했어요"
                : string.Join(" · ", screen.ReleasedSlots.Select(s => s.sessionName + " " + s.artistName)),
                Theme.Body, Theme.Muted, x, y, w, 34, false, align);
            y += 34 + gap;

            var card = Ui.Place(Ui.Card(body, "Targets"), x, y, w, targets);
            meters[0] = Target(card, 16 + step * 0, 0, "users", "파트", result.filledSessions, 4, w);
            meters[1] = Target(card, 16 + step * 1, 1, "star", "평점", result.score, result.requiredScore, w);
            meters[2] = Target(card, 16 + step * 2, 2, "coin", "매출", result.revenue, result.requiredRevenue, w);
            y += targets + gap;

            if (failed) Help(x, y, w);
            else
            {
                float half = (w - 12) / 2;
                earned = Fact(x, y, half, "coin", "번 돈", Theme.Amber);
                Fact(x + half + 12, y, half, "upgrade", "기획사 경험치", Theme.Teal).text = "+" + result.agencyExp;
                if (result.streakPenaltyPercent > 0)
                    Ui.Line(body, $"연속 발매로 {result.streakPenaltyPercent}% 줄었어요", Theme.Caption, Theme.Coral, x, y + 86, w, 28, true);
                if (result.HasUnlock) stamp = Stamp();
            }
            Footer();
            heard = screen.ResultTime;
            Tick();
        }

        public void Tick()
        {
            float t = screen.ResultTime;
            bool Reached(float at) => heard < at && t >= at;
            for (int i = 0; i < meters.Length; i++)
                if (Reached(BarsFrom + i * BarTime) && t < StampFrom) Sfx.Play("gauge", 1 + i * .12f); // silent when skipped
            if (stamp != null && Reached(StampFrom + StampTime)) Sfx.Play("unlock");
            heard = t;
            cover.localScale = Vector3.one * Mathf.Lerp(.9f, 1, Mathf.Clamp01(t / .2f));
            for (int i = 0; i < meters.Length; i++)
            {
                float k = Mathf.Clamp01((t - BarsFrom - i * BarTime) / BarTime);
                k = 1 - (1 - k) * (1 - k);
                meters[i].Fill.anchorMax = new Vector2(Mathf.Max(.02f, meters[i].Reached * k), 1);
                meters[i].Value.text = Money((long)(meters[i].Total * k));
                meters[i].Mark.alpha = k >= 1 ? 1 : 0;
            }
            earned.text = "+" + Money((long)(result.revenue * Mathf.Clamp01((t - 1) / .4f)));
            if (stamp == null) return;
            float s = Mathf.Clamp01((t - StampFrom) / StampTime);
            stamp.gameObject.SetActive(s > 0);
            stamp.localScale = Vector3.one * Mathf.Lerp(1.6f, 1, s * s);
        }

        private static Meter Target(Transform card, float y, int index, string icon, string label, long value, long goal, float w)
        {
            float bar = w - 24 - 128 - 176 - 50;
            bool passed = value >= goal;
            Color color = passed ? Theme.Teal : Theme.Coral;
            Ui.Icon(card, icon, 28, Theme.Muted, 22, y + 8);
            Ui.Line(card, label, Theme.Body, Theme.Muted, 66, y, 80, 44);
            // Four parts is the most there can be. The other two can go past their mark.
            float top = index == 0 ? 4 : Mathf.Max(value, goal) * 1.08f;
            var track = Ui.Bar(card, 0, color, 18);
            Ui.Place(track, 140, y + 13, bar, 18);
            Ui.Place(Ui.Shape(card, "Mark", Shapes.Fill(2), Theme.Ink), 140 + bar * Mathf.Clamp01(goal / top) - 2, y + 6, 4, 32);
            var max = Ui.Line(card, " / " + Money(goal), Theme.Caption, Theme.Muted, w - 238, y, 170, 44, false, TextAnchor.MiddleRight);
            var number = Ui.Line(card, "", Theme.Title, passed ? Theme.Ink : Theme.Coral, w - 238, y, 170 - max.preferredWidth, 44, true, TextAnchor.MiddleRight);
            var mark = Ui.Place(Ui.Node(card, passed ? "Passed" : "Short"), w - 56, y + 4, 36, 36);
            if (passed) Ui.Fill(Ui.Shape(mark, "Face", Shapes.Circle, Theme.Teal, Image.Type.Simple).rectTransform);
            else Ui.Fill(Ui.Shape(mark, "Line", Shapes.Ring(18, 2), Theme.Coral).rectTransform);
            Ui.Icon(mark, passed ? "check" : "close", 22, passed ? Theme.TealInk : Theme.Coral, 7, 7);
            return new Meter
            {
                Value = number, Fill = (RectTransform)track.transform.Find("Value"), Reached = Mathf.Clamp01(value / top),
                Total = value, Mark = mark.gameObject.AddComponent<CanvasGroup>()
            };
        }

        private Text Fact(float x, float y, float w, string icon, string label, Color color)
        {
            var card = Ui.Place(Ui.Card(body, label), x, y, w, 84);
            Ui.Icon(card, icon, 40, color, 18, 22);
            Ui.Line(card, label, Theme.Caption, Theme.Muted, 72, 10, w - 84, 30);
            return Ui.Line(card, "", Theme.Title, color, 72, 38, w - 84, 38, true);
        }

        private RectTransform Stamp()
        {
            var holder = Ui.Isolate(Ui.Node(cover, "Stamp"));
            holder.anchorMin = holder.anchorMax = new Vector2(1, 0);
            holder.sizeDelta = new Vector2(148, 78);
            holder.anchoredPosition = new Vector2(-36, 12);
            holder.localRotation = Quaternion.Euler(0, 0, 11);
            Ui.Fill(Ui.Shape(holder, "Face", Shapes.Fill(14), Theme.Alpha(Theme.Bg, .88f)).rectTransform);
            Ui.Fill(Ui.Shape(holder, "Line", Shapes.Ring(14, 5), Theme.Amber).rectTransform);
            Ui.Fill(Ui.Label(holder, "해금!", 46, Theme.Amber, false, TextAnchor.MiddleCenter, Theme.Display).rectTransform);
            return holder;
        }

        /// <summary>One concrete way forward. The growth limit stays secret, so this never promises a rank up.</summary>
        private void Help(float x, float y, float w)
        {
            var card = Ui.Place(Ui.Card(body, "Help"), x, y, w, 116);
            var weakest = screen.WeakestSlot;
            bool lineUp = result.filledSessions < 4;
            if (weakest != null && !lineUp) Ui.Place(Ui.Portrait(card, Portraits.Find(weakest.artistName)), 18, 16, 84, 84);
            else
            {
                Ui.Place(Ui.Shape(card, "Icon face", Shapes.Fill(12), Theme.Raised), 18, 16, 84, 84);
                Ui.Icon(card, lineUp ? "users" : "upgrade", 44, Theme.Amber, 38, 36);
            }

            string reason, who, then;
            if (lineUp)
            {
                reason = $"빈 파트가 {4 - result.filledSessions}개 있었어요";
                who = "네 파트를 모두 채워야 해금돼요";
                then = "멤버를 더 모으면 평점과 매출도 함께 올라요";
            }
            else
            {
                reason = result.score < result.requiredScore ? $"평점이 {result.requiredScore - result.score} 모자랐어요"
                    : $"매출이 {Money(result.requiredRevenue - result.revenue)} 모자랐어요";
                if (weakest == null)
                {
                    who = "모두 전문 실력이에요";
                    then = "연속 발매를 쉬면 매출이 다시 올라요";
                    if (result.streakPenaltyPercent == 0) then = "기획사 레벨이 오르면 같은 평점으로 더 벌어요";
                }
                else
                {
                    int score = screen.ScoreAfterRankUp(weakest);
                    long revenue = screen.RevenueOf(score);
                    who = $"{weakest.artistName} {With(weakest.sessionName, "이", "가")} 아직 {With(Rank(weakest.rank), "이에요", "예요")}";
                    then = With(Rank(weakest.rank + 1), "이", "가") + " 되면 "
                        + (score >= result.requiredScore && revenue >= result.requiredRevenue
                            ? $"평점 {score}{(TakesEuro(score) ? "으로" : "로")} 기준을 넘어요"
                            : $"평점 {score}, 매출 {Money(revenue)}까지 올라요");
                }
            }
            Ui.Line(card, reason, Theme.Caption, Theme.Amber, 118, 10, w - 130, 30, true);
            Ui.Line(card, who, Theme.Body, Theme.Ink, 118, 40, w - 130, 34, true);
            Ui.Line(card, then, Theme.Caption, Theme.Muted, 118, 76, w - 130, 30);
        }

        // Read aloud, only 삼 · 육 · 십(영) take 으로. 일 · 칠 · 팔 end in ㄹ and behave like a vowel.
        private static bool TakesEuro(int number) => number % 10 == 0 || number % 10 == 3 || number % 10 == 6;

        private void Footer()
        {
            string side, sideIcon, main, icon;
            System.Action sideGo, go;
            if (result.HasUnlock)
            {
                (side, sideIcon, sideGo) = ("녹음실로", "mic", screen.LeaveResult);
                (main, icon, go) = ("보상 보기", "gift", screen.ShowReward);
            }
            else if (result.unlockPassed)
            {
                (side, sideIcon, sideGo) = ("다시 만들기", "replay", screen.MakeAgain);
                (main, icon, go) = ("녹음실로", "mic", screen.LeaveResult);
            }
            else
            {
                (side, sideIcon, sideGo) = ("다시 만들기", "replay", screen.MakeAgain);
                var weakest = screen.WeakestSlot;
                if (result.filledSessions < 4) (main, icon, go) = ("멤버 영입하러 가기", "userplus", () => UIRouter.Open("PaidRecruit"));
                else if (weakest != null) (main, icon, go) = (weakest.artistName + " 훈련하러 가기", "train", () => UIRouter.Open("Training"));
                else (main, icon, go) = ("녹음실로", "mic", screen.LeaveResult);
            }

            float y = page.FooterTop, sideWidth = 200;
            float mainWidth = page.Tall ? page.Width - 40 - sideWidth - 12 - 84 : 320;
            // SCR-030: the manager explains this result from the rules and the latest release.
            var ask = Ui.Button(body, "Ask manager", ButtonKind.Secondary, null, "info", null,
                () => AiManager.AiManagerScreen.Open("Release", "방금 발매 평점과 매출이 왜 이렇게 나왔어?"), 72, 72);
            Ui.Place(ask, page.Width - 20 - mainWidth - 12 - sideWidth - 12 - 72, y, 72, 72);
            Ui.Place(Ui.Button(body, side, ButtonKind.Secondary, side, sideIcon, null, () => sideGo()),
                page.Width - 20 - mainWidth - 12 - sideWidth, y, sideWidth, 72);
            Ui.Place(Ui.Button(body, main, ButtonKind.Primary, main, icon, null, () => go()), page.Width - 20 - mainWidth, y, mainWidth, 72);
        }
    }
}
