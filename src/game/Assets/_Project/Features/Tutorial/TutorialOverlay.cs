using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Tutorial
{
    /// <summary>Four touch-blocking panels leave a hole over the real control, even on a separate canvas.</summary>
    internal sealed class TutorialOverlay
    {
        private readonly RectTransform root, ribbon, top, left, right, bottom, frame;
        private readonly Text step, instruction, skipText;
        private readonly Button skip;
        private readonly Image[] marks = new Image[7];
        private readonly Vector3[] corners = new Vector3[4];
        private readonly EventSystem events;
        private readonly bool navigation;
        private int lastStep = -1;
        internal float SaveWarningUntil { get; set; }

        internal TutorialOverlay(UnityAction onSkip)
        {
            // Above the recruitment confirmation (500), below login and the away summary.
            root = ScreenKit.OverlayCanvas("First release tutorial", 600);
            events = EventSystem.current;
            if (events != null)
            {
                navigation = events.sendNavigationEvents;
                events.sendNavigationEvents = false;
                events.SetSelectedGameObject(null);
            }
            top = Shade("Top");
            left = Shade("Left");
            right = Shade("Right");
            bottom = Shade("Bottom");
            frame = Surface(root, "Focus", Color.clear);
            for (int i = 0; i < 4; i++)
                Surface(frame, "Edge", Accent);

            var ui = new HubWidgets(Resources.Load<Font>("HubTypography/Korean"));
            ribbon = Surface(root, "Guide", new Color32(25, 33, 46, 255));
            ribbon.GetComponent<Image>().raycastTarget = true;
            step = ui.Text(ribbon, "Step", "", 19, Accent, TextAnchor.MiddleCenter);
            instruction = ui.Text(ribbon, "Instruction", "", 23, Ink, TextAnchor.MiddleLeft);
            skip = ui.CaptionButton(ribbon, "Skip", "건너뛰기", Control, Ink, onSkip, out skipText);
            for (int i = 0; i < marks.Length; i++)
                marks[i] = Surface(ribbon, "Progress", Control).GetComponent<Image>();
        }

        private RectTransform Shade(string name)
        {
            var panel = Surface(root, name, new Color32(5, 10, 20, 171));
            panel.GetComponent<Image>().raycastTarget = true;
            return panel;
        }

        internal void Show(int number, string message, RectTransform target, string action = "건너뛰기", bool enabled = true)
        {
            if (root == null || Screen.width < 1 || Screen.height < 1) return;
            if (number != lastStep)
            {
                lastStep = number;
                step.text = number > 0 ? $"첫 발매   {number} / 7" : "첫 발매";
                for (int i = 0; i < marks.Length; i++)
                    marks[i].color = i < number ? Accent : Control;
            }
            instruction.text = action == "건너뛰기" && Time.unscaledTime < SaveWarningUntil
                ? "저장하지 못했어요. 계속 진행하거나 다시 건너뛰세요." : message;
            skipText.text = action;
            skip.interactable = enabled;

            float w = root.rect.width, h = root.rect.height;
            float scale = root.GetComponent<Canvas>().scaleFactor;
            Rect safe = Screen.safeArea;
            float sx = safe.xMin / scale, sy = (Screen.height - safe.yMax) / scale;
            float sw = safe.width / scale;
            bool compact = sw < 760;
            float bar = compact ? 108 : 62;
            if (target != null)
            {
                target.GetWorldCorners(corners);
                if (h - corners[2].y / scale < sy + bar && h - corners[0].y / scale < h - bar)
                    sy = h - safe.yMin / scale - bar;
            }
            Place(ribbon, sx, sy, sw, bar);
            Place(step.rectTransform, 10, 0, 138, compact ? 54 : 58);
            Place(instruction.rectTransform, compact ? 20 : 160, compact ? 48 : 0,
                compact ? sw - 40 : sw - 324, compact ? 52 : 58);
            Place((RectTransform)skip.transform, sw - 150, compact ? 5 : 6, 136, 46);
            for (int i = 0; i < marks.Length; i++)
                Place(marks[i].rectTransform, i * sw / 7, bar - 4, sw / 7 - 2, 4);

            // The guide is over at this point: the first result stays bright and its buttons work.
            bool finished = action == "안내 마치기";
            bool focus = !finished && target != null && target.gameObject.activeInHierarchy;
            frame.gameObject.SetActive(focus);
            if (!focus)
            {
                Place(top, 0, 0, finished ? 0 : w, finished ? 0 : h);
                Place(bottom, 0, 0, 0, 0);
                Place(left, 0, 0, 0, 0);
                Place(right, 0, 0, 0, 0);
                return;
            }

            // Both canvases use ScreenSpaceOverlay; world corners are physical screen pixels.
            float x0 = Mathf.Clamp(corners[0].x / scale, 0, w);
            float x1 = Mathf.Clamp(corners[2].x / scale, x0, w);
            float y0 = Mathf.Clamp(h - corners[2].y / scale, 0, h);
            float y1 = Mathf.Clamp(h - corners[0].y / scale, y0, h);
            float fw = x1 - x0, fh = y1 - y0;
            Place(top, 0, 0, w, y0);
            Place(bottom, 0, y1, w, h - y1);
            Place(left, 0, y0, x0, fh);
            Place(right, x1, y0, w - x1, fh);
            Place(frame, x0, y0, fw, fh);
            Place((RectTransform)frame.GetChild(0), -3, -3, fw + 6, 3);
            Place((RectTransform)frame.GetChild(1), -3, fh, fw + 6, 3);
            Place((RectTransform)frame.GetChild(2), -3, 0, 3, fh);
            Place((RectTransform)frame.GetChild(3), fw, 0, 3, fh);
        }

        internal void Close()
        {
            if (events != null) events.sendNavigationEvents = navigation;
            if (root == null) return;
            root.gameObject.SetActive(false);
            Object.Destroy(root.gameObject);
        }
    }
}
