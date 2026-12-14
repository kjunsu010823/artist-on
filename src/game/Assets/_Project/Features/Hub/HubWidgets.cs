using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Coordinates used by the hub layout and by the source artwork both start at the top left.
    internal sealed class HubWidgets
    {
        internal static readonly Color Ink = new Color32(240, 239, 226, 255);
        internal static readonly Color Muted = new Color32(178, 185, 189, 255);
        internal static readonly Color Accent = new Color32(247, 196, 118, 255);
        internal static readonly Color CanvasColor = new Color32(20, 24, 32, 255);
        internal static readonly Color Panel = new Color32(33, 39, 48, 255);
        internal static readonly Color Control = new Color32(48, 56, 67, 255);
        internal static readonly Color Selected = new Color32(85, 67, 53, 255);

        private readonly Font font;

        internal HubWidgets(Font font) => this.font = font;

        internal static float HudHeight(bool landscape) => landscape ? 62f : 112f;

        internal static RectTransform Node(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(RectTransform));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        internal static RectTransform Surface(Transform parent, string name, Color color)
        {
            RectTransform node = Node(parent, name);
            Image image = node.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return node;
        }

        internal static void Fill(RectTransform node)
        {
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.offsetMin = node.offsetMax = Vector2.zero;
        }

        internal static void Place(RectTransform node, float x, float y, float w, float h)
        {
            node.anchorMin = node.anchorMax = node.pivot = new Vector2(0, 1);
            node.anchoredPosition = new Vector2(x, -y);
            node.sizeDelta = new Vector2(Mathf.Max(w, 0), Mathf.Max(h, 0));
        }

        internal Text Text(Transform parent, string name, string copy, int size, Color color,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            var text = Node(parent, name).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = align;
            text.color = color;
            text.text = copy;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Min(15, size);
            text.resizeTextMaxSize = size;
            text.raycastTarget = false;
            return text;
        }

        internal Button Button(Transform parent, string name, Color color, UnityAction click)
        {
            RectTransform node = Surface(parent, name, color);
            Image image = node.GetComponent<Image>();
            image.raycastTarget = true;
            Button button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            if (click != null)
                button.onClick.AddListener(click);
            ColorBlock colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(.81f, .84f, .86f);
            button.colors = colors;
            return button;
        }

        internal Button CaptionButton(Transform parent, string name, string caption, Color surface,
            Color ink, UnityAction click, out Text text)
        {
            var button = Button(parent, name, surface, click);
            text = Text(button.transform, "Caption", caption, 22, ink, TextAnchor.MiddleCenter);
            Fill(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(6, 2);
            text.rectTransform.offsetMax = new Vector2(-6, -2);
            return button;
        }
    }
}
