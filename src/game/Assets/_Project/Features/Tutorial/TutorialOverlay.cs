using MusicTycoon.Core.Telemetry;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Production;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Features.Tutorial
{
    /// <summary>The opening follows the real control, including an animated picker on another canvas.</summary>
    internal sealed class TutorialOverlay
    {
        private const float CardHeight = 126, ButtonWidth = 159, ButtonHeight = 60;
        private static readonly string[] Titles =
        {
            "안내를 저장하고 있어요", "첫 멤버를 만나러 가요", "마음에 드는 하람을 골라 주세요",
            "녹음실로 가 볼까요?", "하람을 보컬에 넣어 봐요", "첫 곡은 무료, 10초면 끝나요",
            "거의 다 됐어요", "첫 곡을 발매해요"
        };

        private readonly RectTransform root, ribbon, top, left, right, bottom, frame, face, progress, fill;
        private readonly Text step, instruction, help, skipText;
        private readonly Button skip;
        private readonly Image ring, topShade;
        private readonly Vector3[] corners = new Vector3[4];
        private readonly EventSystem events;
        private readonly bool navigation;
        private ProductionScreen production;
        private int lastStep = -1;
        internal float SaveWarningUntil { get; set; }

        internal TutorialOverlay(UnityAction onSkip)
        {
            // Above in-game dialogs, below login and the away summary.
            root = ScreenKit.OverlayCanvas("First release tutorial", 600);
            events = EventSystem.current;
            if (events != null)
            {
                navigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
                events.SetSelectedGameObject(null);
            }
            top = Shade("Top");
            topShade = top.GetComponent<Image>();
            left = Shade("Left");
            right = Shade("Right");
            bottom = Shade("Bottom");
            ring = Ui.Shape(root, "Focus", Shapes.Ring(18, 3), Theme.Amber);
            frame = ring.rectTransform;

            ribbon = Ui.Card(root, "Guide");
            Ui.Fill(Ui.Shape(ribbon, "Rim", Shapes.Ring(18, 1), Theme.Alpha(Theme.Amber, .68f)).rectTransform);
            face = Ui.Portrait(ribbon, Portraits.Find("하람"), 14);
            step = Ui.Label(ribbon, "", 20, Theme.Amber, true);
            step.name = "Step";
            progress = Ui.Bar(ribbon, 0, Theme.Amber, 8).rectTransform;
            progress.name = "Progress";
            fill = (RectTransform)progress.GetChild(0);
            instruction = Ui.Shrink(Ui.Label(ribbon, "", 26, Theme.Ink, true), 20);
            instruction.name = "Instruction";
            help = Ui.Label(ribbon, "", 20, Theme.Muted);
            help.name = "Help";
            skip = Ui.Button(root, "Skip", ButtonKind.Secondary, "건너뛰기", "skip",
                click: onSkip, width: ButtonWidth, height: ButtonHeight);
            skipText = skip.GetComponentInChildren<Text>(true);
            skipText.fontSize = 20;
        }

        private RectTransform Shade(string name)
        {
            var panel = Ui.Shape(root, name, null, Theme.Alpha(Theme.Bg, .81f), Image.Type.Simple);
            panel.raycastTarget = true;
            return panel.rectTransform;
        }

        // StudioGuide still owns the target. Remap only the displayed step, leaving server state untouched.
        internal void ShowStudio(StudioGuide studio, ProductionScreen screen)
        {
            production = screen;
            studio.Show(this);
            production = null;
        }

        // An interrupted recording can resume at the building. Step 6 must allow the route back to its clock.
        internal void ShowRoute(int number, string message, RectTransform target) =>
            Draw(number, message, target, "건너뛰기", true, false);

        internal void ShowRecruitment(RectTransform target)
        {
            // The first-recruit page exposes its choice container only after the offer has loaded.
            if (target == null || target.TryGetComponent<Button>(out _))
                Draw(2, target == null ? "영입 기록 확인 중" : "기록 다시 확인을 눌러 주세요",
                    target, "건너뛰기", true, false, "영입 기록을 확인해요");
            else
                Show(2, "카드 선택 후 무료 영입", target);
        }

        internal void Show(int number, string message, RectTransform target, string action = "건너뛰기", bool enabled = true)
        {
            if (production != null && production.HasBoard)
            {
                bool record = target != null && target == production.GuidePrimary;
                number = record ? 5 : 4;
                message = record ? "‘제작’을 눌러 녹음을 시작하세요"
                    : !production.GenreChosen ? "반짝이는 장르 탭을 눌러 주세요"
                    : production.GuideArtist != null ? "하람을 눌러 보컬에 배치하세요"
                    : "보컬의 ‘아티스트 투입’을 눌러 주세요";
            }
            else if (production != null && production.HasProgress)
            {
                bool release = target != null && target == production.GuidePrimary;
                number = release ? 7 : 6;
                message = release ? "‘발매’를 눌러 첫 곡을 공개하세요" : "녹음이 끝나면 직접 발매할 수 있어요";
            }
            Draw(number, message, target, action, enabled, number == 6);
        }

        private void Draw(int number, string message, RectTransform target, string action, bool enabled, bool wait, string title = null)
        {
            if (root == null || root.rect.width <= 0 || root.rect.height <= 0) return;
            bool finished = action == "안내 마치기";
            bool warning = action == "건너뛰기" && Time.unscaledTime < SaveWarningUntil;
            if (number != lastStep)
            {
                lastStep = number;
                PlayTracker.Guide(number);
                step.text = number > 0 ? $"첫 발매 {number} / 7" : "첫 발매";
                fill.anchorMax = new Vector2(number / 7f, 1);
            }
            instruction.text = finished ? "첫 발매 성공!" : title ?? Titles[number];
            help.text = warning ? "저장하지 못했어요. 다시 건너뛰세요." : message;
            help.color = warning ? Theme.Coral : Theme.Muted;
            skipText.text = action;
            skip.interactable = enabled;
            skipText.color = enabled ? Theme.Ink : Theme.Disabled;

            float w = root.rect.width, h = root.rect.height;
            Rect safe = new Rect(0, 0, w, h);
            if (Application.isPlaying && Screen.width > 0 && Screen.height > 0)
            {
                var pixels = Screen.safeArea;
                safe = new Rect(pixels.xMin * w / Screen.width, (Screen.height - pixels.yMax) * h / Screen.height,
                    pixels.width * w / Screen.width, pixels.height * h / Screen.height);
            }
            Rect hole = !finished && target != null && target.gameObject.activeInHierarchy
                ? Aperture(target, w, h) : default;
            bool focused = hole.width > 0 && hole.height > 0;
            topShade.color = Theme.Alpha(Theme.Bg, finished ? 1f : .81f);
            frame.gameObject.SetActive(focused);
            if (focused)
            {
                Ui.Place(top, 0, 0, w, hole.yMin);
                Ui.Place(bottom, 0, hole.yMax, w, h - hole.yMax);
                Ui.Place(left, 0, hole.yMin, hole.xMin, hole.height);
                Ui.Place(right, hole.xMax, hole.yMin, w - hole.xMax, hole.height);
                Ui.Place(frame, hole.x, hole.y, hole.width, hole.height);
                ring.raycastTarget = wait;
                float wave = .5f + .5f * Mathf.Cos(Time.unscaledTime * 2 * Mathf.PI / 1.2f);
                ring.color = Color.Lerp(Theme.Alpha(Theme.Amber, .62f), Theme.AmberTop, wave);
            }
            else
            {
                // The receipt replaces just the HUD. Keep the result actions below it playable.
                Ui.Place(top, 0, 0, w, finished ? Mathf.Min(h, safe.yMin + 84) : h);
                Ui.Place(bottom, 0, 0, 0, 0);
                Ui.Place(left, 0, 0, 0, 0);
                Ui.Place(right, 0, 0, 0, 0);
            }
            Arrange(safe, hole, focused, finished, warning);
        }

        private Rect Aperture(RectTransform target, float w, float h)
        {
            target.GetWorldCorners(corners);
            var lo = root.InverseTransformPoint(corners[0]);
            var hi = root.InverseTransformPoint(corners[2]);
            float x0 = lo.x - root.rect.xMin, x1 = hi.x - root.rect.xMin;
            float y0 = root.rect.yMax - hi.y, y1 = root.rect.yMax - lo.y;
            // Keep the HUD back button's expanded touch area without uncovering adjacent controls.
            if ((x1 - x0 < 82 || y1 - y0 < 76) && target.TryGetComponent(out Image hit))
            {
                var p = hit.raycastPadding;
                x0 += Mathf.Min(0, p.x);
                x1 -= Mathf.Min(0, p.z);
                y0 += Mathf.Min(0, p.w);
                y1 -= Mathf.Min(0, p.y);
            }
            return Rect.MinMaxRect(Mathf.Clamp(x0, 0, w), Mathf.Clamp(y0, 0, h),
                Mathf.Clamp(x1, 0, w), Mathf.Clamp(y1, 0, h));
        }

        private void Arrange(Rect safe, Rect hole, bool focused, bool finished, bool warning)
        {
            float l = safe.xMin + 20, r = safe.xMax - 20, t = safe.yMin + 20, b = safe.yMax - 20;
            float before = hole.xMin - l - 30, after = r - hole.xMax - 30;
            float above = hole.yMin - t, below = b - hole.yMax;
            bool wide = safe.width > safe.height;
            bool beside = wide && focused && Mathf.Max(before, after) >= 488;
            // On the first-recruit page all cards, reroll and signing must stay inside the same aperture.
            // A compact row fits above it in the existing HUD area and leaves the result readable as well.
            if (finished || focused && !beside && Mathf.Max(above, below) < CardHeight + 18)
            {
                float y = finished || above >= below ? safe.yMin + 6 : safe.yMax - 78;
                float compactWidth = Mathf.Min(692, r - l - ButtonWidth - 12);
                Ui.Place(ribbon, l, y, compactWidth, 72);
                Ui.Place(face, 9, 9, 54, 54);
                Ui.Place(step, 74, 3, 112, 30);
                float length = Mathf.Clamp(compactWidth - 398, 38, 110);
                Ui.Place(progress, 189, 15, length, 8);
                Ui.Place(instruction, 74, 32, compactWidth - 84, 34);
                float helpX = 200 + length;
                Ui.Place(help, helpX, 3, compactWidth - helpX - 8, 30);
                if (warning) help.text = "저장 실패 · 다시 시도";
                Ui.Place(skip, r - ButtonWidth, y + 6, ButtonWidth, ButtonHeight);
                return;
            }

            float width = Mathf.Min(wide ? 600 : 612, r - l);
            float x = l + (r - l - width) / 2;
            float y0 = t;
            if (beside)
            {
                bool onRight = after >= before;
                width = Mathf.Min(width, onRight ? after : before);
                x = onRight ? hole.xMax + 30 : hole.xMin - 30 - width;
                y0 = Mathf.Clamp(hole.center.y - CardHeight / 2, t, b - CardHeight);
            }
            else if (focused)
            {
                bool lower = below >= CardHeight + (wide ? 40 : 134) || below >= above;
                if (lower) y0 = Mathf.Min(hole.yMax + 42, b - CardHeight);
                else y0 = Mathf.Max(t, hole.yMin - CardHeight - 42);
            }

            var card = new Rect(x, y0, width, CardHeight);
            Ui.Place(ribbon, card.x, card.y, card.width, card.height);
            Ui.Place(face, 20, 17, 92, 92);
            Ui.Place(step, 128, 13, 114, 32);
            Ui.Place(progress, 250, 25, 120, 8);
            Ui.Place(instruction, 128, 44, width - 146, 38);
            Ui.Place(help, 128, 78, width - 146, 34);

            float buttonX = r - ButtonWidth;
            float buttonY = wide ? b - ButtonHeight : card.yMax + 34;
            if (!Fits(buttonX, buttonY)) buttonY = b - ButtonHeight;
            if (!Fits(buttonX, buttonY)) buttonX = l;
            if (!Fits(buttonX, buttonY)) { buttonX = r - ButtonWidth; buttonY = t; }
            if (!Fits(buttonX, buttonY)) buttonX = l;
            Ui.Place(skip, buttonX, buttonY, ButtonWidth, ButtonHeight);

            bool Fits(float sx, float sy)
            {
                var hit = new Rect(sx, sy - 11, ButtonWidth, 82);
                return hit.yMin >= safe.yMin && hit.yMax <= safe.yMax &&
                    !hit.Overlaps(card) && (!focused || !hit.Overlaps(hole));
            }
        }

        internal void Close()
        {
            if (events != null) events.sendNavigationEvents = navigation;
            if (root == null) return;
            root.gameObject.SetActive(false);
            if (Application.isPlaying) Object.Destroy(root.gameObject);
            else Object.DestroyImmediate(root.gameObject);
        }
    }
}
