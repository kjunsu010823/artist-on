using System;
using MusicTycoon.Core.Telemetry;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Ending
{
    /// <summary>
    /// The true ending (FR-010, SCR-015): congratulates on all six songs, then play continues. Its story comes later,
    /// and the page says so. Shown right after the release that unlocks the last song, and again from the showcase.
    /// </summary>
    public sealed class EndingOverlay : MonoBehaviour
    {
        private KitStage stage;
        private Action closed;
        private RectTransform[] records;
        private float openedAt;

        /// <param name="onClosed">What [계속 플레이] does next. Null goes back to the Hub.</param>
        public static void Show(Action onClosed)
        {
            var root = ScreenKit.OverlayCanvas("True ending", 950);
            PlayTracker.Cover("Ending", root.gameObject);
            root.gameObject.AddComponent<EndingOverlay>().Begin(onClosed);
        }

        private void Begin(Action onClosed)
        {
            closed = onClosed ?? UIRouter.CloseAll;
            openedAt = Time.unscaledTime;
            stage = new KitStage(transform, Continue);
            Draw();
        }

        private void Update()
        {
            if (stage.Resized()) Draw();
            for (int i = 0; i < records.Length; i++)
            {
                // One record after another rises into its place.
                float t = Mathf.Clamp01((Time.unscaledTime - openedAt - i * .1f) / .4f);
                records[i].localScale = Vector3.one * (1 - (1 - t) * (1 - t));
            }
        }

        private void Draw()
        {
            stage.Clear();
            var picture = Ui.Fill(Ui.Node(stage.Back, "Roof")).gameObject.AddComponent<Picture>();
            picture.Texture = Resources.Load<Texture2D>("Hub/AgencyBuilding");
            (picture.Radius, picture.FocusY, picture.raycastTarget) = (0, 1, false);
            stage.Shade(0, 0, stage.FullWidth, stage.FullHeight, .5f, .95f, false);

            var body = stage.Body;
            float w = stage.Width, middle = w / 2;
            int columns = stage.Tall ? 3 : 6, rows = 6 / columns;
            float disc = stage.Tall ? Mathf.Min(170, (w - 88) / 3) : Mathf.Min(150, (w - 160) / 6);
            float shelf = rows * disc + (rows - 1) * 24, total = 40 + 14 + 92 + 40 + 36 + shelf + 30 + 34;
            float y = Mathf.Max(16, (stage.Height - 108 - total) / 2);

            var chip = Ui.Chip(body, "진엔딩", Theme.Amber, "award");
            Ui.Place(chip, middle - chip.sizeDelta.x / 2, y, chip.sizeDelta.x, 40);
            const string heading = "모든 곡을 해금했어요";
            Ui.Line(body, heading, stage.Tall ? 64 : 76, Theme.Ink, 0, y + 54, w, 92, false, TextAnchor.MiddleCenter, Ui.DisplayFor(heading));
            Ui.Line(body, "여섯 곡이 모두 진열장에 놓였어요", Theme.Body, Theme.Ink, 0, y + 146, w, 36, false, TextAnchor.MiddleCenter);

            y += 222;
            records = new RectTransform[6];
            float left = middle - (columns * disc + (columns - 1) * 20) / 2;
            for (int i = 0; i < 6; i++)
            {
                var record = records[i] = Ui.Record(body, disc, i < 3 ? Theme.Ballad : Theme.Rnb);
                Ui.Place(record, left + i % columns * (disc + 20) + disc / 2, y + i / columns * (disc + 24) + disc / 2, disc, disc);
                record.pivot = new Vector2(.5f, .5f);
                Ui.Place(Ui.Shape(record, "Hole", Shapes.Circle, Theme.Bg, Image.Type.Simple), disc / 2 - 7, disc / 2 - 7, 14, 14);
            }
            Ui.Line(body, "엔딩 이야기는 준비 중이에요. 기획사는 계속 운영할 수 있어요.", Theme.Caption, Theme.Muted,
                0, y + shelf + 30, w, 34, false, TextAnchor.MiddleCenter);

            float side = 220, main = stage.Tall ? w - 40 - side - 12 : 260, row = stage.Height - 92, x = middle - (side + 12 + main) / 2;
            Ui.Place(Ui.Button(body, "음반 진열장", ButtonKind.Secondary, "음반 진열장", "disc", null, OpenShowcase), x, row, side, 72);
            Ui.Place(Ui.Button(body, "계속 플레이", ButtonKind.Primary, "계속 플레이", "play", null, Continue), x + side + 12, row, main, 72);
        }

        private void OpenShowcase()
        {
            closed = () =>
            {
                UIRouter.CloseAll();
                UIRouter.Open("Showcase");
            };
            Continue();
        }

        private void Continue()
        {
            var next = closed;
            closed = null;
            gameObject.SetActive(false);
            Destroy(gameObject);
            next?.Invoke();
        }
    }
}
