using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Features
{
    /// <summary>
    /// Building blocks for Junsu's screens (production, showcase, settings) and overlays (login, summary, reward,
    /// ending). Shapes, colors and fonts come from Core/UI/Kit; new screens use that kit directly. Layout groups stack the content, so a portrait screen
    /// simply gets a taller list and the action bar stays at the bottom (FR-020).
    /// </summary>
    internal sealed class ScreenKit
    {
        internal readonly HubWidgets Ui;
        internal readonly Font Font;

        internal ScreenKit()
        {
            Font = Theme.Regular;
            Ui = new HubWidgets(Font);
        }

        internal sealed class Frame
        {
            public RectTransform Root, Header, Body, Content, Footer;
            public Text Title;
            public ScrollRect Scroll;
        }

        /// <summary>
        /// Full-screen page: header (title + back), scrolling content, footer for the main actions.
        /// <paramref name="belowHud"/> leaves room for the Hub HUD that stays on top of routed screens.
        /// </summary>
        internal Frame Page(Transform parent, string title, string backLabel, UnityAction back, bool belowHud)
        {
            var frame = new Frame();
            var background = HubWidgets.Surface(parent, "Page background", Theme.Bg);
            HubWidgets.Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            frame.Root = HubWidgets.Node(background, "Safe page");
            frame.Root.gameObject.AddComponent<SafePage>().BelowHud = belowHud;

            var column = frame.Root.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(16, 16, 12, 12);
            column.spacing = 10;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            frame.Header = Row(frame.Root, 52);
            frame.Title = Label(frame.Header, title, 30, HubWidgets.Ink);
            frame.Title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            if (back != null) Button(frame.Header, backLabel, HubWidgets.Control, HubWidgets.Ink, back, 150);

            frame.Body = HubWidgets.Surface(frame.Root, "Body", Theme.Surface);
            Round(frame.Body.GetComponent<Image>(), 18);
            frame.Body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1;
            var viewport = HubWidgets.Node(frame.Body, "Viewport");
            HubWidgets.Fill(viewport);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            frame.Content = HubWidgets.Node(viewport, "Content");
            frame.Content.anchorMin = new Vector2(0, 1);
            frame.Content.anchorMax = frame.Content.pivot = new Vector2(1, 1);
            frame.Content.offsetMin = frame.Content.offsetMax = Vector2.zero;
            var list = frame.Content.gameObject.AddComponent<VerticalLayoutGroup>();
            list.padding = new RectOffset(14, 14, 12, 14);
            list.spacing = 8;
            list.childControlWidth = list.childControlHeight = true;
            list.childForceExpandWidth = true;
            list.childForceExpandHeight = false;
            frame.Content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            frame.Scroll = viewport.gameObject.AddComponent<ScrollRect>();
            frame.Scroll.viewport = viewport;
            frame.Scroll.content = frame.Content;
            frame.Scroll.horizontal = false;
            frame.Scroll.movementType = ScrollRect.MovementType.Clamped;

            frame.Footer = Row(frame.Root, 58);
            return frame;
        }

        /// <summary>A separate full-screen canvas above the Hub (and its HUD).</summary>
        internal static RectTransform OverlayCanvas(string name, int order)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.layer = LayerMask.NameToLayer("UI");
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = .5f;
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            return (RectTransform)go.transform;
        }

        internal RectTransform Row(Transform parent, float height)
        {
            var row = HubWidgets.Node(parent, "Row");
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 8;
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = true;
            // Fill the row with its buttons, but give extra page height to the scrollable body.
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.minHeight = element.preferredHeight = height;
            element.flexibleHeight = 0;
            return row;
        }

        internal Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft)
        {
            var label = Ui.Text(parent, "Label", text, size, color, align);
            label.supportRichText = false;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }

        /// <summary>A wrapped paragraph that grows with its text inside a vertical list.</summary>
        internal Text Paragraph(Transform parent, string text, int size, Color color)
        {
            var label = Label(parent, text, size, color, TextAnchor.UpperLeft);
            label.gameObject.AddComponent<LayoutElement>().minHeight = size + 8;
            return label;
        }

        internal Button Button(Transform parent, string caption, Color surface, Color ink, UnityAction click,
            float width = 0, float height = 0)
        {
            var button = Ui.CaptionButton(parent, caption, caption, surface, ink, click, out Text text);
            text.supportRichText = false;
            text.font = Theme.Bold;
            Round(button.image, 14);
            if (surface == HubWidgets.Accent)
            {
                button.image.color = Color.white;
                var gradient = button.gameObject.AddComponent<VerticalGradient>();
                gradient.Top = Theme.AmberTop;
                gradient.Bottom = Theme.AmberBottom;
                text.color = Theme.AmberInk;
            }
            var element = button.gameObject.AddComponent<LayoutElement>();
            if (width > 0) element.preferredWidth = width;
            else element.flexibleWidth = 1;
            if (height > 0) element.preferredHeight = height;
            return button;
        }

        private static void Round(Image image, int radius)
        {
            image.sprite = Shapes.Fill(radius);
            image.type = Image.Type.Sliced;
        }

        internal static void SetCaption(Button button, string caption) =>
            button.GetComponentInChildren<Text>().text = caption;

        internal static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Object.Destroy(child);
            }
        }
    }
}
