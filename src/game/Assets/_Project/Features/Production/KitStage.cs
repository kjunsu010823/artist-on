using System;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features
{
    /// <summary>
    /// A full-screen overlay above the Hub and its HUD (login, unlock reward, ending). <see cref="Back"/> reaches the
    /// screen edges for pictures, <see cref="Body"/> stays inside the safe area for text and buttons. The owner calls
    /// <see cref="Resized"/> every frame and draws again when it is true.
    /// </summary>
    internal sealed class KitStage
    {
        internal RectTransform Back { get; }
        internal RectTransform Body { get; }
        internal float Width { get; private set; }
        internal float Height { get; private set; }
        internal float FullWidth { get; private set; }
        internal float FullHeight { get; private set; }
        internal bool Tall => FullHeight > FullWidth;

        private readonly CanvasScaler scaler;

        internal KitStage(Transform canvas, Action back)
        {
            scaler = canvas.GetComponent<CanvasScaler>();
            Back = Ui.Fill(Ui.Node(canvas, "Back"));
            var cover = Back.gameObject.AddComponent<Image>();
            cover.color = Theme.Bg;
            cover.raycastTarget = true; // nothing behind may be pressed
            Body = Ui.Node(canvas, "Safe page");
            Body.gameObject.AddComponent<SafePage>();
            canvas.gameObject.AddComponent<BackKey>().Pressed = back;
            Resized();
        }

        /// <summary>Worked out from the screen: a new canvas has no size of its own before its first frame.</summary>
        internal bool Resized()
        {
            if (Screen.width < 1 || Screen.height < 1) return false;
            Vector2 reference = scaler.referenceResolution;
            float scale = Mathf.Pow(Screen.width / reference.x, 1 - scaler.matchWidthOrHeight)
                * Mathf.Pow(Screen.height / reference.y, scaler.matchWidthOrHeight);
            Rect safe = Screen.safeArea;
            float w = safe.width / scale, h = safe.height / scale;
            if (Mathf.Abs(w - Width) < .5f && Mathf.Abs(h - Height) < .5f) return false;
            (Width, Height) = (w, h);
            (FullWidth, FullHeight) = (Screen.width / scale, Screen.height / scale);
            return true;
        }

        internal void Clear()
        {
            ScreenKit.Clear(Back);
            ScreenKit.Clear(Body);
        }

        /// <summary>The agency building behind the text: dark on the right (wide) or at the bottom (tall).</summary>
        internal void Building()
        {
            var picture = Ui.Node(Back, "Building").gameObject.AddComponent<Picture>();
            picture.Texture = Resources.Load<Texture2D>("Hub/AgencyBuilding");
            picture.Radius = 0;
            picture.raycastTarget = false;
            if (Tall)
            {
                float height = Mathf.Min(FullHeight, FullWidth * 1.81f);
                Ui.Place(picture, 0, 0, FullWidth, height);
                picture.FocusY = 1;
                Shade(0, 0, FullWidth, height * .45f, .5f, .35f, false);
                Shade(0, height * .45f, FullWidth, height * .55f + 2, .35f, 1, false);
                return;
            }
            float width = FullWidth * .68f;
            Ui.Place(picture, 0, 0, width, FullHeight);
            picture.FocusY = .58f;
            Shade(0, 0, width * .4f, FullHeight, .25f, .25f, true);
            Shade(width * .4f, 0, width * .6f + 2, FullHeight, .25f, 1, true);
        }

        internal void Shade(float x, float y, float w, float h, float from, float to, bool sideways)
        {
            var shade = Ui.Shape(Back, "Shade", null, Color.white, Image.Type.Simple);
            Ui.Place(shade, x, y, w, h);
            var gradient = shade.gameObject.AddComponent<VerticalGradient>();
            gradient.Sideways = sideways;
            gradient.Top = Theme.Alpha(Theme.Bg, from);
            gradient.Bottom = Theme.Alpha(Theme.Bg, to);
        }
    }
}
