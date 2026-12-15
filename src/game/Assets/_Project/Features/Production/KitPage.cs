using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features
{
    /// <summary>
    /// A routed screen built from the kit: room artwork behind everything, one title row, and a body the screen fills
    /// with fixed positions. Positions are canvas units from the top left of the safe area below the HUD. The screen
    /// rebuilds its body when <see cref="Resized"/> says the size changed (rotation, notch).
    /// </summary>
    internal sealed class KitPage
    {
        internal const float Pad = 20, Footer = Theme.ButtonHeight;
        // The one-line HUD (AgencyHub.SetTitle) takes the title row over. Then this becomes 8 and the row goes away.
        private const float TitleRow = 84;

        internal RectTransform Body { get; private set; }
        internal float Width { get; private set; }
        internal float Height { get; private set; }
        internal bool Tall => Height > Width;
        internal float Top => TitleRow;
        /// <summary>Top of the button row.</summary>
        internal float FooterTop => Height - Pad - Footer;

        private readonly RectTransform root;
        private readonly SafePage safe;
        private readonly Picture room;
        private readonly Image shade;
        private readonly Text title;

        internal KitPage(Transform parent, HubRoomId artwork, Action back)
        {
            var background = Ui.Fill(Ui.Node(parent, "Page background"));
            room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(artwork)?.GetTexture(HubFacilityLevels.GetLevel(artwork));
            room.Radius = 0;
            room.raycastTarget = true; // nothing behind the page may be pressed
            shade = Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .7f), Image.Type.Simple);
            Ui.Fill(shade.rectTransform);

            root = Ui.Node(background, "Safe page");
            safe = root.gameObject.AddComponent<SafePage>();
            safe.BelowHud = true;
            Ui.Place(Ui.Button(root, "뒤로", ButtonKind.Secondary, null, "back", null, () => back(), 64, 64), Pad, 10, 64, 64);
            title = Ui.Line(root, "", Theme.Heading, Theme.Ink, 98, 10, 400, 64, true);
            Body = Ui.Fill(Ui.Node(root, "Body"));
            Resized();
        }

        internal bool Resized()
        {
            safe.Fit();
            var size = root.rect.size;
            if (Mathf.Abs(size.x - Width) < .5f && Mathf.Abs(size.y - Height) < .5f) return false;
            Width = size.x;
            Height = size.y;
            room.FocusY = Tall ? 1 : .76f;
            title.fontSize = Tall ? Theme.Title : Theme.Heading;
            return true;
        }

        /// <summary>Empties the body. A darker room keeps a busy page readable.</summary>
        internal RectTransform Clear(string heading, float dark = .7f)
        {
            title.text = heading;
            shade.color = Theme.Alpha(Theme.Bg, dark);
            ScreenKit.Clear(Body);
            return Body;
        }

        /// <summary>The same full-page message for every failed or empty screen.</summary>
        internal void Message(string icon, string copy, string detail, string action, string actionIcon, Action click)
        {
            float y = Top + (Height - Top) / 2 - 170, w = Mathf.Min(Width - 40, 640), x = (Width - w) / 2;
            var circle = Ui.Shape(Body, "Message icon", Shapes.Circle, Theme.Raised, Image.Type.Simple);
            Ui.Place(circle, Width / 2 - 48, y, 96, 96);
            Ui.Icon(circle.transform, icon, 48, Theme.Muted, 24, 24);
            Ui.Line(Body, copy, Theme.Title, Theme.Ink, x, y + 112, w, 36, true, TextAnchor.MiddleCenter);
            Ui.Line(Body, detail, Theme.Body, Theme.Muted, x, y + 154, w, 72, false, TextAnchor.UpperCenter);
            if (action != null)
                Ui.Place(Ui.Button(Body, action, ButtonKind.Primary, action, actionIcon, null, () => click()),
                    Width / 2 - 140, y + 244, 280, Theme.ButtonHeight);
        }
    }

    /// <summary>
    /// A panel or a dialog above the screen and the HUD: from the right on a wide screen, from the bottom on a tall
    /// one, or a card in the middle. Pressing outside closes it.
    /// </summary>
    internal sealed class KitSheet
    {
        internal RectTransform Panel { get; private set; }
        internal float Width { get; private set; }
        internal float Height { get; private set; }

        private readonly RectTransform root;
        private readonly Vector2 rest, away;
        private readonly float openedAt = Time.unscaledTime;

        /// <param name="height">Used on a tall screen and for a dialog. A wide side panel fills the height.</param>
        internal KitSheet(string name, Component page, float width, float height, bool dialog, Action close, bool animate = true,
            int order = 500) // below the first-release guide (600)
        {
            var canvas = ((RectTransform)page.GetComponentInParent<Canvas>().rootCanvas.transform).rect.size;
            float scale = Screen.width / canvas.x;
            Rect area = Screen.safeArea;
            float right = (Screen.width - area.xMax) / scale, bottom = area.yMin / scale, top = (Screen.height - area.yMax) / scale;
            bool tall = canvas.y > canvas.x;

            root = ScreenKit.OverlayCanvas(name, order);
            root.gameObject.AddComponent<BackKey>().Pressed = close;
            var dim = Ui.Fill(Ui.Node(root, "Dim"));
            Ui.Touch(dim, () => close()).name = name + " dim";
            dim.GetComponent<Image>().color = new Color(.02f, .024f, .04f, .74f);
            Panel = Ui.Node(root, "Panel");
            var face = Ui.Shape(Panel, "Face", Shapes.Fill(26), Theme.Alpha(Theme.Surface, 1));
            face.raycastTarget = true; // a press on the panel itself must not close it
            var line = Ui.Shape(Panel, "Line", Shapes.Ring(26, 1.5f), Theme.Line);
            if (tall)
            {
                Width = canvas.x;
                Height = Mathf.Min(height, canvas.y - top - 120);
                // The rounded bottom stays outside the screen.
                Anchor(new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, bottom));
                foreach (var part in new[] { face, line }) Ui.Fill(part.rectTransform, 0, 0, 0, -bottom - 30);
                away = new Vector2(0, -Height - bottom);
            }
            else if (dialog)
            {
                Width = width;
                Height = height;
                Anchor(new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero);
                foreach (var part in new[] { face, line }) Ui.Fill(part.rectTransform);
                away = new Vector2(0, -40);
            }
            else
            {
                Width = width;
                Height = canvas.y;
                Anchor(new Vector2(1, 0), new Vector2(1, 0), new Vector2(-right, 0));
                foreach (var part in new[] { face, line }) Ui.Fill(part.rectTransform, 0, -2, -right - 30, -2);
                away = new Vector2(Width + right, 0);
            }
            rest = Panel.anchoredPosition;
            if (animate) Tick(); else openedAt -= 1;
        }

        private void Anchor(Vector2 corner, Vector2 pivot, Vector2 position)
        {
            Panel.anchorMin = Panel.anchorMax = corner;
            Panel.pivot = pivot;
            Panel.sizeDelta = new Vector2(Width, Height);
            Panel.anchoredPosition = position;
        }

        /// <summary>Slides in for 0.2 s.</summary>
        internal void Tick()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / .2f);
            Panel.anchoredPosition = rest + away * ((1 - t) * (1 - t));
        }

        internal void Close()
        {
            if (root == null) return;
            root.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
