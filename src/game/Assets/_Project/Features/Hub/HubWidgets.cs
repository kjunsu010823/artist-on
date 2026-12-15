using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Shared adapter for the screens that still place hub controls with absolute coordinates.
    internal sealed class HubWidgets
    {
        internal static readonly Color Ink = Theme.Ink;
        internal static readonly Color Muted = Theme.Muted;
        internal static readonly Color Accent = Theme.Amber;
        internal static readonly Color CanvasColor = Theme.Bg;
        internal static readonly Color Panel = Theme.Surface;
        internal static readonly Color Control = Theme.Raised;
        internal static readonly Color Selected = Color.Lerp(Theme.Raised, Theme.Amber, .16f);

        private readonly Font font;

        internal HubWidgets(Font font) => this.font = Theme.Regular != null ? Theme.Regular : font;

        internal static float HudHeight(bool landscape) => Theme.Hud;

        internal static RectTransform Node(Transform parent, string name) => Ui.Node(parent, name);

        internal static RectTransform Surface(Transform parent, string name, Color color)
        {
            // Keep the graphic on the root. Dialogs set its raycastTarget and lists add layout groups here.
            var sprite = color == Panel ? Shapes.Fill(18) :
                color == Control || color == Selected ? Shapes.Fill(14) : null;
            return Ui.Shape(parent, name, sprite, color, sprite == null ? Image.Type.Simple : Image.Type.Sliced).rectTransform;
        }

        internal static void Fill(RectTransform node) => Ui.Fill(node);

        internal static void Place(RectTransform node, float x, float y, float w, float h)
        {
            Ui.Place(node, x, y, w, h);
            // These buttons get their dimensions after construction. Pad the hit image, never the artwork.
            if (!node.TryGetComponent<Button>(out _) || !node.TryGetComponent<Image>(out var hit)) return;
            float dx = Mathf.Min(0, (w - Theme.MinTouchWidth) / 2);
            float dy = Mathf.Min(0, (h - Theme.MinTouch) / 2);
            hit.raycastPadding = new Vector4(dx, dy, dx, dy);
        }

        internal Text Text(Transform parent, string name, string copy, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = Ui.Label(parent, copy, Mathf.Max(Theme.Caption, size), color,
                align: align, font: size >= Theme.Title ? Theme.Bold : font);
            text.name = name;
            return text;
        }

        internal Button Button(Transform parent, string name, Color color, UnityAction click)
        {
            // Transparent room hotspots and roll columns rely on button.image being the hit image itself.
            var node = Node(parent, name);
            var button = Ui.Touch(node, click);
            var hit = node.GetComponent<Image>();
            hit.color = color;
            if (color.a > 0)
            {
                hit.sprite = Shapes.Fill(14);
                hit.type = Image.Type.Sliced;
            }
            button.targetGraphic = hit;
            button.transition = Selectable.Transition.ColorTint;
            return button;
        }

        internal Button CaptionButton(Transform parent, string name, string caption, Color surface,
            Color ink, UnityAction click, out Text text)
        {
            bool primary = surface == Accent;
            // Kit omits the Text for an empty caption. Room actions receive their first label later.
            var button = Ui.Button(parent, name, primary ? ButtonKind.Primary : ButtonKind.Secondary,
                string.IsNullOrEmpty(caption) ? " " : caption, click: click);
            var face = button.GetComponent<Press>().Face;
            var fill = face.GetComponentInChildren<Image>(true);
            if (!primary) fill.color = surface;
            // Selection and unread state changes recolor the visible face via button.image.
            button.targetGraphic = fill;
            text = face.GetComponentInChildren<Text>(true);
            text.name = "Caption";
            text.text = caption;
            text.color = primary ? Theme.AmberInk : ink;
            text.fontSize = 22;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            Ui.Fill((RectTransform)text.transform.parent, 6, 2, 6, 2);
            return button;
        }
    }
}
