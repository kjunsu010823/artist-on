using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Production.StudioText;

namespace MusicTycoon.Features.Production
{
    /// <summary>SCR-011. A turning record with the progress around it, the clock, then one 발매 button.</summary>
    internal sealed class RecordingView : IStudioView
    {
        private readonly ProductionScreen screen;
        private readonly bool done;
        private readonly RectTransform record;
        private readonly Image dial;
        private readonly Text clock;
        private int shown = -1;

        internal RecordingView(ProductionScreen screen, KitPage page)
        {
            this.screen = screen;
            var song = screen.Current;
            done = screen.CanRelease;
            var body = page.Clear(done ? "녹음 완료" : "녹음 중", .6f);
            bool tall = page.Tall;
            var slots = song.slots ?? System.Array.Empty<ProductionApi.CurrentSlot>();

            int columns = tall ? 2 : 4, rows = tall && slots.Length > 2 ? 2 : 1;
            float cell = (page.Width - 40 - 12 * (columns - 1)) / columns, castTop = page.Height - 20 - rows * 107 - (rows - 1) * 12;
            for (int i = 0; i < slots.Length; i++)
                Member(body, slots[i], i, 20 + i % columns * (cell + 12), castTop + i / columns * 119, cell);

            const float textHeight = 316;
            float area = castTop - 20 - page.Top;
            float size = tall ? Mathf.Clamp(area - textHeight - 60, 200, 360) : Mathf.Min(300, area - 8);
            float textWidth = tall ? page.Width - 40 : 520;
            float x = tall ? (page.Width - size) / 2 : (page.Width - size - 64 - textWidth) / 2;
            float y = tall ? page.Top + (area - size - 36 - textHeight) / 2 : page.Top + (area - size) / 2;

            var holder = Ui.Isolate(Ui.Place(Ui.Node(body, "Record area"), x, y, size, size));
            dial = Ui.Dial(holder, size, done ? 1 : 0, done ? Theme.Amber : Theme.Teal);
            Ui.Fill(dial.transform.parent as RectTransform);
            float inset = size * .08f;
            var turning = Ui.Fill(Ui.Node(holder, "Turning"), inset, inset, inset, inset);
            record = turning;
            float disc = size - inset * 2;
            var vinyl = Ui.Place(Ui.Record(turning, disc, Theme.Genre(screen.Genre?.code)), 0, 0, disc, disc);
            Ui.Place(Ui.Shape(vinyl, "Hole", Shapes.Circle, Theme.Bg, Image.Type.Simple), disc / 2 - 8, disc / 2 - 8, 16, 16);
            // A plain label gives no sign of turning. This notch does.
            Ui.Place(Ui.Shape(vinyl, "Notch", Shapes.Fill(3), Theme.Alpha(Theme.Bg, .45f)), disc / 2 - 3, disc * .35f, 6, disc * .07f);

            float tx = tall ? 20 : x + size + 64, ty = tall ? y + size + 36 : page.Top + (area - textHeight) / 2;
            var align = tall ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            float Left(float width) => tall ? (page.Width - width) / 2 : tx;
            var chip = Ui.Chip(body, done ? "녹음 완료" : "녹음 중", done ? Theme.Amber : Theme.Teal, done ? "check" : "mic");
            Ui.Place(chip, Left(chip.sizeDelta.x), ty, chip.sizeDelta.x, 40);
            if (done)
            {
                Ui.Line(body, "이제 발매할 수 있어요", 50, Theme.Ink, tx, ty + 56, textWidth, 60, false, align, Theme.Display);
                Ui.Line(body, "발매하면 평점과 매출이 바로 나와요.", Theme.Body, Theme.Muted, tx, ty + 124, textWidth, 36, false, align);
                float width = tall ? 300 : 320;
                var release = Ui.Button(body, "발매", ButtonKind.Primary, "발매", "send", null, screen.Release);
                Ui.Place(release, Left(width), ty + 184, width, 72);
                screen.GuidePrimary = (RectTransform)release.transform;
            }
            else if (screen.CheckingCompletion)
            {
                dial.fillAmount = 1;
                screen.GuideClock = Ui.Line(body, "녹음 상태를 확인하고 있어요", Theme.Heading, Theme.Ink,
                    tx, ty + 80, textWidth, 68, true, align).rectTransform;
            }
            else
            {
                clock = Ui.Line(body, "", 84, Theme.Ink, tx, ty + 46, textWidth, 96, false, align, Theme.Display);
                Ui.Line(body, $"{song.genreName} · {(screen.Genre != null ? Song(screen.Genre.target) : "???")}", Theme.Body, Theme.Muted,
                    tx, ty + 146, textWidth, 34, false, align);
                Ui.Line(body, "다른 곳을 둘러봐도 녹음은 계속돼요.", Theme.Body, Theme.Muted, tx, ty + 180, textWidth, 34, false, align);
                float left = Left(252 + 8 + 116);
                Ui.Place(Ui.Button(body, "지금 소리 듣기", ButtonKind.Sound, screen.Listening ? "소리 멈추기" : "지금 소리 듣기",
                    screen.Listening ? "pause" : "headphones", null, screen.ToggleListen), left, ty + 236, 252, 72);
                var cancel = Ui.Button(body, "제작 취소", ButtonKind.Quiet, "제작 취소", null, null, screen.AskCancel);
                cancel.GetComponentInChildren<Text>().fontSize = Theme.Caption;
                Ui.Place(cancel, left + 260, ty + 236, 116, 72);
                screen.GuideClock = clock.rectTransform;
            }
            if (screen.CurrentNotice != null)
                Ui.Line(body, screen.CurrentNotice, Theme.Caption, Theme.Coral, 20, castTop - 34, page.Width - 40, 30, true, TextAnchor.MiddleCenter);
            Tick();
        }

        public void Tick()
        {
            if (done || clock == null) return;
            float left = screen.SecondsLeft;
            dial.fillAmount = 1 - left / screen.TotalSeconds;
            record.localRotation = Quaternion.Euler(0, 0, -Time.unscaledTime * 90 % 360);
            int seconds = Mathf.CeilToInt(left);
            if (seconds == shown) return;
            shown = seconds;
            clock.text = Clock(seconds);
        }

        private void Member(Transform body, ProductionApi.CurrentSlot slot, int index, float x, float y, float w)
        {
            var card = Ui.Place(Ui.Card(body, "Member " + slot.artistName), x, y, w, 107);
            Ui.Place(Ui.Portrait(card, Portraits.Find(slot.artistName)), 12, 15, 76, 76);
            Ui.Icon(card, Icon(slot.sessionName), 20, Theme.Muted, 102, 14);
            Ui.Line(card, slot.sessionName, Theme.Caption, Theme.Muted, 128, 8, w - 140, 32);
            Ui.Line(card, slot.artistName, Theme.Body, Theme.Ink, 102, 38, w - 114, 34, true);
            ProductionBoardView.Sound(card, index + 1, !done, 102, 76, w - 118, 20, 10);
        }
    }

    /// <summary>The only confirmation in the studio: half of the cost is lost. Staying is the amber button.</summary>
    internal static class CancelDialog
    {
        internal static KitSheet Open(ProductionScreen screen, Component page, bool animate)
        {
            var song = screen.Current;
            var sheet = new KitSheet("Cancel production", page, 618, 356, true, screen.CloseCancel, animate);
            var panel = sheet.Panel;
            float w = sheet.Width - 56;
            Ui.Line(panel, "제작을 취소할까요?", Theme.Heading, Theme.Ink, 28, 24, w, 46, true);
            var box = Ui.Shape(panel, "Facts", Shapes.Fill(12), Theme.Alpha(Theme.Bg, .7f)).rectTransform;
            Ui.Place(box, 28, 84, w, 112);
            Fact(box, 0, "coin", "돌려받는 돈", Money(screen.Refund), w);
            Fact(box, 1, "users", "참여한 " + People(song.slots?.Length ?? 0), "바로 대기", w);
            Ui.Line(panel, song.cost > 0 ? $"제작비 {Money(song.cost)}의 절반만 돌아와요. 다시 시작하면 처음부터 녹음해요." : "다시 시작하면 처음부터 녹음해요.",
                Theme.Caption, Theme.Muted, 28, 206, w, 34);
            var quit = Ui.Button(panel, "제작 취소 확정", ButtonKind.Secondary, "제작 취소", null, null, screen.ConfirmCancel);
            quit.GetComponentInChildren<Text>().color = Theme.Coral;
            quit.transform.Find("Face/Line").GetComponent<Image>().color = Theme.Coral;
            Ui.Place(quit, 28, 256, 150, 72);
            Ui.Place(Ui.Button(panel, "계속 녹음", ButtonKind.Primary, "계속 녹음", "mic", null, screen.CloseCancel), 190, 256, w - 162, 72);
            return sheet;
        }

        private static void Fact(Transform box, int index, string icon, string label, string value, float w)
        {
            float y = 12 + index * 44;
            Ui.Icon(box, icon, 26, Theme.Muted, 18, y + 9);
            Ui.Line(box, label, Theme.Body, Theme.Muted, 56, y, w - 200, 44);
            Ui.Line(box, value, Theme.Body, Theme.Ink, w - 198, y, 180, 44, true, TextAnchor.MiddleRight);
        }
    }
}
