using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Account
{
    /// <summary>Reuse the approved poster at its original aspect, with the logotype and the studio laid out independently.</summary>
    internal static class LoginTitle
    {
        // Pixel coordinates from the top left of ArtistOnTitle.png. Keep the Korean subtitle in the logo slice.
        private static readonly Rect Logo = new(12, 294, 450, 322);
        private static readonly Rect Window = new(455, 0, 1215, 942);
        private static readonly Rect PortraitWindow = new(533, 0, 1130, 942);

        // Returns the button stack in safe-page units. Reserving space for the error keeps retry in place.
        internal static Rect Draw(KitStage stage, float buttons, bool failed)
        {
            var art = Resources.Load<Texture2D>("ArtistOnTitle");
            float w = stage.Width, h = stage.Height;
            bool tall = stage.Tall;
            float column = tall ? w : Mathf.Clamp(w * .345f, 414, 502);
            float buttonWidth = Mathf.Min(column - 56, tall ? 512 : 416);
            float bottom = tall ? Mathf.Clamp(h * .09f, 84, 144) : Mathf.Clamp(h * .11f, 40, 120);
            float y = h - bottom - 70 - buttons;
            // The logo and writing hand stay above the message, even when the safe area shrinks.
            float available = y - (failed ? 82 : 18);
            float sceneHeight = tall ? Mathf.Min(w * PortraitWindow.height / PortraitWindow.width, available * .62f) : 0;
            float header = available - sceneHeight;

            if (art == null)
            {
                Ui.Line(stage.Body, "ARTIST ON", 54, Theme.Amber, 0, header / 2 - 52, column, 72, true, TextAnchor.MiddleCenter);
                Ui.Line(stage.Body, "음악 기획사 경영 시뮬레이션", Theme.Body, Theme.Ink, 0, header / 2 + 20, column, 40, false, TextAnchor.MiddleCenter);
            }
            else
            {
                if (tall)
                {
                    Slice(stage.Body, art, "Title studio", PortraitWindow, new Rect(0, header, w, sceneHeight));
                }
                else
                {
                    // Use the same safe-area origin as the logo, including when the camera cutout changes sides.
                    Slice(stage.Body, art, "Title studio", Window, new Rect(column, 0, w - column, h));
                }
                Slice(stage.Body, art, "Title logo", Logo, new Rect(0, 0, column, header));
            }
            return new Rect((column - buttonWidth) / 2, y, buttonWidth, buttons);
        }

        private static void Slice(RectTransform parent, Texture2D art, string name, Rect source, Rect box)
        {
            // Fit without stretching. Only the landscape scene can bleed beyond its upper/lower brick margins.
            float maxHeight = source == Window ? box.height * 1.10f : box.height;
            float width = Mathf.Min(box.width, maxHeight * source.width / source.height);
            float height = width * source.height / source.width;
            var image = Ui.Node(parent, name).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.texture = art;
            image.uvRect = new Rect(source.x / art.width, 1 - source.yMax / art.height,
                source.width / art.width, source.height / art.height);
            var area = Ui.Place(image, box.center.x - width / 2, box.center.y - height / 2, width, height);
            // Blend the dark brick edges into the canvas instead of exposing a rectangular crop.
            float side = width * (source == Logo ? .085f : .038f);
            float edge = height * (source == Logo ? .16f : .10f);
            Fade(0, 0, width, edge, false, true);
            Fade(0, height - edge, width, edge, false, false);
            Fade(0, 0, side, height, true, true);
            Fade(width - side, 0, side, height, true, false);

            void Fade(float x, float y, float w, float h, bool horizontal, bool reverse)
            {
                var shade = Ui.Shape(area, "Edge", null, Color.white, Image.Type.Simple);
                Ui.Place(shade, x, y, w, h);
                var gradient = shade.gameObject.AddComponent<VerticalGradient>();
                gradient.Sideways = horizontal;
                gradient.Top = Theme.Alpha(Theme.Bg, reverse ? 1 : 0);
                gradient.Bottom = Theme.Alpha(Theme.Bg, reverse ? 0 : 1);
            }
        }
    }
}
