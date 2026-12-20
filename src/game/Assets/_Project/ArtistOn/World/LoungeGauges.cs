using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // Opaque crown and hair centre in the four 1024 x 1536 resting portraits.
        // The first strip spans the full portrait width and moves with the head.
        static readonly Vector3[] Hair = {
            new(562,15,508), new(569,15,548), new(495,16,498), new(493,10,513)
        };

        internal Vector3 RecoveryAnchor
        {
            get
            {
                if(walkCell>=0)return root.TransformPoint(walkAnchor);
                var sample = Hair[identity];
                Vector3 across = (points[1] - points[0]) / 1024f;
                Vector3 down = (points[2] - points[0]) / Band[1];
                Vector3 crown = points[0] + across * sample.x + down * sample.y;
                // A second curl can become the highest point when Sage tilts.
                if (identity == 1)
                    crown.y = Mathf.Max(crown.y, (points[0] + across * 659 + down * 21).y);
                crown.x = (points[0] + across * sample.z + down * 200).x;
                return root.TransformPoint(crown);
            }
        }
    }

    public sealed partial class AgencyWorld
    {
        LoungeGauges loungeGauges;

        void UpdateLoungeGauges(Rect area)
        {
            // Home (including pinch and pan), or the whole building in focus mode.
            bool building = idle ? focus < 0 : Interactive && ArtistTapped != null && (SelectedRoom<0 || SelectedRoom==4);
            if (!building || roomView || RainVisible || show != null || assigned[4] == 0 ||
                !TryRoomRect(4, out var bounds))
            {
                loungeGauges?.Hide();
                return;
            }
            loungeGauges ??= new LoungeGauges(image.rectTransform);
            loungeGauges.Draw(agency, people, lens, area, bounds.width * area.width);
        }
    }

    internal sealed class LoungeGauges
    {
        internal static Color EnergyColor(float fraction) =>
            fraction < .25f ? Theme.Hex(0xFF4F72) : fraction < .50f ? Theme.AmberTop :
            fraction < .75f ? Theme.Hex(0xCCE588) : Theme.Hex(0x7BE2C3);

        readonly RectTransform layer;
        readonly Gauge[] gauges = new Gauge[4];

        internal LoungeGauges(RectTransform parent)
        {
            layer = Ui.Isolate(Ui.Fill(Ui.Node(parent, "Lounge recovery")));
        }

        internal void Hide()
        {
            if (layer.gameObject.activeSelf) layer.gameObject.SetActive(false);
        }

        internal void Draw(Agency agency, WorldPerformer[] people, Camera lens, Rect area, float roomWidth)
        {
            // Leave space between neighbouring heads even as the actors lean.
            float width = Mathf.Min(76, Mathf.Round(roomWidth * .084f));
            if (width < 15) { Hide(); return; }
            float height = Mathf.Clamp(Mathf.Round(width * .16f), 4, 7);
            float gap = Mathf.Clamp(Mathf.Round(width * .095f), 3, 5);
            int visible = 0;
            foreach (var actor in people)
            {
                if (!actor.OnStage || actor.Room != 4) continue;
                int id = actor.ArtistId;
                var member = agency.Find(id);
                if (member == null || member.rest <= 0) continue;
                Vector3 anchor = lens.WorldToViewportPoint(actor.RecoveryAnchor);
                float x = Mathf.Round(anchor.x * area.width - width * .5f);
                float y = Mathf.Round((1 - anchor.y) * area.height - gap - height);
                if (anchor.z <= 0 || x < 0 || y < 0 || x + width > area.width || y + height > area.height) continue;
                var gauge = gauges[id] ??= new Gauge(layer, id);
                gauge.Update(x, y, width, height, agency.RecoveryEnergy(member) / 120f);
                visible |= 1 << id;
            }
            for (int i = 0; i < gauges.Length; i++)
                gauges[i]?.Show((visible & (1 << i)) != 0);
            if (visible == 0) { Hide(); return; }
            if (!layer.gameObject.activeSelf) layer.gameObject.SetActive(true);
        }

        sealed class Gauge
        {
            readonly RectTransform root;
            readonly Image value;

            internal Gauge(Transform parent, int id)
            {
                root = Ui.Node(parent, "Recovery " + id);
                var pill = Shapes.Fill(4);
                var track = Ui.Fill(Ui.Shape(root, "Track", pill, Theme.Hex(0x544557, .96f)).rectTransform);
                value = Ui.Shape(track, "Energy", pill, Theme.Teal);
                Ui.Fill(value.rectTransform);
            }

            internal void Show(bool visible)
            {
                if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            }

            internal void Update(float x, float y, float width, float height, float fraction)
            {
                Ui.Place(root, x, y, width, height);
                value.rectTransform.anchorMax = new Vector2(fraction, 1);
                value.color = EnergyColor(fraction);
            }
        }
    }
}
