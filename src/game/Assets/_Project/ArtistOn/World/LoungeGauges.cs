using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainFacility
    {
        // Follow the current seat or walk, including trips to the turntable.
        internal bool LoungePoint(int id, out Vector2 point)
        {
            if (walks[id].z != 0)
            {
                point = new Vector2(walks[id].x, walks[id].y);
                return true;
            }
            for (int i = 0; i < 4; i++)
                if (seats[i] == id + 1)
                {
                    point = Rooms[4].Feet[i];
                    return true;
                }
            point = default;
            return false;
        }
    }

    public sealed partial class AgencyWorld
    {
        LoungeGauges loungeGauges;

        void UpdateLoungeGauges(Rect area)
        {
            if (!idle || !roomView || focus != 4 || !RainVisible || facility == null)
            {
                loungeGauges?.Hide();
                return;
            }
            loungeGauges ??= new LoungeGauges(image.rectTransform);
            loungeGauges.Draw(agency, facility, area, (float)surface.width / surface.height);
        }
    }

    internal sealed class LoungeGauges
    {
        // Match the canvas and widescreen crop in Facilities.shader.
        const float CanvasWidth = 1672, CanvasHeight = 941, CropHeight = 847;
        const float RowHeight = 50, Gutter = 8;
        readonly RectTransform layer;
        readonly Gauge[] gauges = new Gauge[4];
        readonly Gauge[] ordered = new Gauge[4];

        internal LoungeGauges(RectTransform parent)
        {
            layer = Ui.Isolate(Ui.Fill(Ui.Node(parent, "Lounge recovery")));
        }

        internal void Hide()
        {
            if (layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
        }

        internal void Draw(Agency agency, RainFacility room, Rect area, float aspect)
        {
            float height = Mathf.Max(CropHeight, CanvasWidth / aspect);
            float scaleX = area.width / (height * aspect), scaleY = area.height / height;
            float width = Mathf.Clamp(200 * scaleX, 130, 150);
            int count = 0, mask = 0;
            foreach (var artist in agency.artists)
            {
                if (artist == null || artist.rest <= 0 || !room.LoungePoint(artist.id, out var point)) continue;
                float x = area.width * .5f + (point.x - CanvasWidth * .5f) * scaleX;
                if (x < 0 || x > area.width) continue;
                mask |= 1 << artist.id;
                var gauge = gauges[artist.id] ??= new Gauge(layer, artist);
                gauge.X = x;
                gauge.Update(agency.RecoveryEnergy(artist) / 120f);
                int index = count++;
                while (index > 0 && ordered[index - 1].X > x)
                {
                    ordered[index] = ordered[index - 1];
                    index--;
                }
                ordered[index] = gauge;
            }
            for (int i = 0; i < gauges.Length; i++)
                if (gauges[i] != null) gauges[i].Show((mask & (1 << i)) != 0);
            if (count == 0) { Hide(); return; }
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);

            // Reserve room on the right, then separate members entering at the left edge.
            float limit = area.width - width * .5f - Gutter;
            for (int i = count - 1; i >= 0; i--)
            {
                ordered[i].X = Mathf.Min(ordered[i].X, limit);
                limit = ordered[i].X - width - Gutter;
            }
            float left = Gutter;
            float y = Mathf.Min(area.height - RowHeight - Gutter, area.height * .5f + (807 - CanvasHeight * .5f) * scaleY);
            for (int i = 0; i < count; i++)
            {
                float x = Mathf.Max(left, ordered[i].X - width * .5f);
                Ui.Place(ordered[i].Root, x, y, width, RowHeight);
                left = x + width + Gutter;
            }
        }

        sealed class Gauge
        {
            internal readonly RectTransform Root;
            internal float X;
            readonly Text label;
            readonly Image value;
            int previous = -1;

            internal Gauge(Transform parent, Artist artist)
            {
                Root = Ui.Shape(parent, "Recovery " + artist.id, Shapes.Fill(12), Theme.Hex(0x211D26, .94f)).rectTransform;
                Ui.Fill(Ui.Shape(Root, "Edge", Shapes.Ring(12, 1.5f), Theme.Hex(0xFFDEAE, .43f)).rectTransform);
                var name = Ui.Label(Root, artist.name, 18, Theme.Ink, true);
                Ui.Fill(name.rectTransform, 11, 3, 57, 18);
                label = Ui.Label(Root, "", 18, Theme.Ink, true, TextAnchor.MiddleRight);
                Ui.Fill(label.rectTransform, 69, 3, 11, 18);
                var track = Ui.Fill(Ui.Shape(Root, "Track", Shapes.Fill(4), Theme.Hex(0x554951)).rectTransform, 11, 31, 11, 11);
                value = Ui.Shape(track, "Energy", Shapes.Fill(4), Theme.Teal);
                Ui.Fill(value.rectTransform);
            }

            internal void Show(bool visible)
            {
                if (Root.gameObject.activeSelf != visible) Root.gameObject.SetActive(visible);
            }

            internal void Update(float fraction)
            {
                value.rectTransform.anchorMax = new Vector2(fraction, 1);
                int percent = Mathf.FloorToInt(fraction * 100);
                if (previous == percent) return;
                previous = percent;
                label.text = percent + "%";
                label.color = value.color = percent < 25 ? Theme.Coral : percent < 50 ? Theme.AmberTop :
                    percent < 75 ? Theme.Hex(0xCCE588) : Theme.Hex(0x7BE2C3);
            }
        }
    }
}
