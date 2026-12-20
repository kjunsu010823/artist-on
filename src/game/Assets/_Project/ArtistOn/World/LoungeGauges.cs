using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // Use the clear strip above the lamp and record sleeves. Keep all four bars
        // level while their horizontal positions follow the walk to the turntable.
        internal Vector3 RecoveryAnchor(Vector3 lounge) =>
            new Vector3(root.position.x, lounge.y + 3.72f, lounge.z);
#if UNITY_EDITOR
        internal bool ActivityVisible => tag.gameObject.activeInHierarchy;
#endif
    }

    public sealed partial class AgencyWorld
    {
        LoungeGauges loungeGauges;

#if UNITY_EDITOR
        internal void VerifyRecoveryBar(int id, RectTransform bar)
        {
            var actor = System.Array.Find(people, p => p.OnStage && p.ArtistId == id);
            if (actor == null || actor.Room != 4 || actor.ActivityVisible)
                throw new System.InvalidOperationException("Unexpected activity badge or missing resting actor " + id);
            var area = image.rectTransform.rect;
            var top = lens.WorldToViewportPoint(actor.RecoveryAnchor(rooms[4].position));
            float gap = (1 - top.y) * area.height - (-bar.anchoredPosition.y + bar.rect.height);
            float dx = top.x * area.width - (bar.anchoredPosition.x + .5f * bar.rect.width);
            if (Mathf.Abs(gap) > .51f || Mathf.Abs(dx) > .51f || bar.rect.height > 8)
                throw new System.InvalidOperationException("Misplaced recovery bar " + id);
        }
#endif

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
            loungeGauges.Draw(agency, people, lens, area, rooms[4].position, bounds.width * area.width);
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

        internal void Draw(Agency agency, WorldPerformer[] people, Camera lens, Rect area, Vector3 lounge, float roomWidth)
        {
            // The closest two sofa centres are 1.51 units apart across a 12.5-unit room.
            float width = Mathf.Min(72, Mathf.Floor(roomWidth * .112f));
            if (width < 15) { Hide(); return; }
            float height = Mathf.Clamp(Mathf.Round(width * .15f), 4, 8);
            int visible = 0;
            foreach (var actor in people)
            {
                if (!actor.OnStage || actor.Room != 4) continue;
                int id = actor.ArtistId;
                var member = agency.Find(id);
                if (member == null || member.rest <= 0) continue;
                Vector3 anchor = lens.WorldToViewportPoint(actor.RecoveryAnchor(lounge));
                float x = Mathf.Round(anchor.x * area.width - width * .5f);
                float y = Mathf.Round((1 - anchor.y) * area.height - height);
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
                var track = Ui.Fill(Ui.Shape(root, "Track", pill, Theme.Hex(0x594758, .8f)).rectTransform);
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
                value.color = fraction < .25f ? Theme.Coral : fraction < .50f ? Theme.AmberTop :
                    fraction < .75f ? Theme.Hex(0xCCE588) : Theme.Hex(0x7BE2C3);
            }
        }
    }
}
