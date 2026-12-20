using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // A seat stays put while its occupant walks to the turntable.
        internal Vector3 RecoveryFoot => root.position;
    }

    public sealed partial class AgencyWorld
    {
        LoungeGauges loungeGauges;

        void UpdateLoungeGauges(Rect area)
        {
            // Home (including pinch and pan), or the whole building in focus mode.
            bool building = idle ? focus < 0 : Interactive && ArtistTapped != null;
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
            // The closest two sofa centres are 1.51 units apart across a 12.5-unit room.
            float width = Mathf.Min(72, Mathf.Floor(roomWidth * .112f));
            if (width < 15) { Hide(); return; }
            float height = width < 30 ? 9 : Mathf.Clamp(Mathf.Round(roomWidth * .075f), 21, 32);
            int visible = 0;
            foreach (var actor in people)
            {
                if (!actor.OnStage || actor.Room != 4) continue;
                int id = actor.ArtistId;
                var member = agency.Find(id);
                if (member == null || member.rest <= 0) continue;
                Vector3 foot = lens.WorldToViewportPoint(actor.RecoveryFoot);
                float x = Mathf.Round(foot.x * area.width - width * .5f);
                float y = Mathf.Round((1 - foot.y) * area.height + 2);
                if (foot.z <= 0 || x < 0 || y < 0 || x + width > area.width || y + height > area.height) continue;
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
            readonly RectTransform root, track;
            readonly Text label;
            readonly Image value;
            int previous = -1;
            float lastHeight;

            internal Gauge(Transform parent, int id)
            {
                root = Ui.Shape(parent, "Recovery " + id, Shapes.Fill(5), Theme.Hex(0x171722, .96f)).rectTransform;
                label = Ui.Label(root, "", 14, Theme.Ink, true, TextAnchor.MiddleCenter);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                track = Ui.Shape(root, "Track", Shapes.Fill(2), Theme.Hex(0x534B53)).rectTransform;
                value = Ui.Shape(track, "Energy", Shapes.Fill(2), Theme.Teal);
                Ui.Fill(value.rectTransform);
            }

            internal void Show(bool visible)
            {
                if (root.gameObject.activeSelf != visible) root.gameObject.SetActive(visible);
            }

            internal void Update(float x, float y, float width, float height, float fraction)
            {
                Ui.Place(root, x, y, width, height);
                if (height != lastHeight)
                {
                    lastHeight = height;
                    bool compact = height < 20;
                    label.enabled = !compact;
                    label.fontSize = Mathf.Clamp(Mathf.RoundToInt(height * .58f), 12, 17);
                    Ui.Fill(label.rectTransform, 0, 0, 0, 7);
                    Ui.Fill(track, 3, compact ? 2 : height - 7, 3, compact ? 2 : 3);
                }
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
