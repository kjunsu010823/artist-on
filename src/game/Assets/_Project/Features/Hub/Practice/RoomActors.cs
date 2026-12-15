using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Detailed rooms share the hub's walk clips. Only the server's assigned members
    // switch to the full-body performance artwork, independent of HUD polling.
    internal sealed class RoomActors
    {
        private readonly RectTransform layer;
        private readonly List<Performer> performers = new();
        private readonly HashSet<long> assigned = new();
        private PracticeWalkerGraphic haram, plum;
        private HubRoomId room;
        private int count;
        private float width, height;

        internal RoomActors(RectTransform parent) => layer = Ui.Fill(Ui.Node(parent, "Room actors"));

        internal void Refresh(HubRoomId room, TrainingApi.Board team, ProductionApi.Current song)
        {
            this.room = room;
            assigned.Clear();
            count = 0;
            if (room == HubRoomId.Studio && song?.status == "IN_PROGRESS" && song.slots != null)
                foreach (var slot in song.slots)
                    if (slot != null) Perform(slot.artistId, slot.artistName);
            if (room == HubRoomId.Practice && team?.active != null)
                foreach (var trainee in team.active)
                    if (trainee != null) Perform(trainee.artistId, trainee.artistName);
            for (int i = count; i < performers.Count; i++) performers[i].Root.gameObject.SetActive(false);

            bool haramIdle = false, plumIdle = false;
            if ((room == HubRoomId.Practice || room == HubRoomId.Lounge) && team?.artists != null)
                foreach (var artist in team.artists)
                {
                    if (artist == null || artist.id <= 0 || artist.status != "IDLE" || assigned.Contains(artist.id))
                        continue;
                    haramIdle |= artist.name is "하람" or "윤하람";
                    plumIdle |= artist.name == "플럼";
                }
            // Never borrow another artist's rig for an unillustrated roster member.
            Walk(ref haram, "Haram", haramIdle, plumIdle ? -1 : 0);
            Walk(ref plum, "Plum", plumIdle, haramIdle ? 1 : 0);
            Arrange(width, height);
        }

        private void Perform(long id, string name)
        {
            // A single recording artist can fill more than one part.
            if (id <= 0 || !assigned.Add(id)) return;
            if (count == performers.Count) performers.Add(new Performer(layer));
            performers[count++].Show(name, room == HubRoomId.Practice);
        }

        private void Walk(ref PracticeWalkerGraphic actor, string id, bool visible, int lane)
        {
            if (!visible)
            {
                if (actor) actor.gameObject.SetActive(false);
                return;
            }
            if (!actor)
            {
                var node = Ui.Node(layer, id + " walk");
                node.gameObject.SetActive(false);
                actor = node.gameObject.AddComponent<PracticeWalkerGraphic>();
                actor.Initialize(id);
            }
            actor.Begin(lane);
        }

        internal void Arrange(float w, float h)
        {
            width = w;
            height = h;
            if (w <= 0 || h <= 0) return;
            bool portrait = w < h + Theme.Hud;
            bool walking = (haram && haram.gameObject.activeSelf) || (plum && plum.gameObject.activeSelf);
            // The floor follows the cards below the scene, including shoe shadows.
            // In landscape the training list uses at most two rows.
            float top = portrait ? h * (room == HubRoomId.Lounge ? .45f : .36f)
                : room == HubRoomId.Lounge ? 202 : room == HubRoomId.Studio ? 162 : 140;
            float bottom = room switch
            {
                HubRoomId.Practice when portrait && count >= 3 => count == 4 ? 450 : 384,
                HubRoomId.Practice when portrait && count == 2 => 286,
                _ when portrait => 212,
                HubRoomId.Studio => 145,
                HubRoomId.Practice when count > 1 => 190,
                _ => 114
            };
            float feet = portrait ? Mathf.Min(h - bottom, h * .79f) : h - bottom;
            float available = Mathf.Max(0, feet - top);
            float span = w * (portrait ? .96f : .77f);
            float left = (w - span) / 2;
            bool stacked = portrait && walking && count > 0;
            float rowHeight = stacked ? Mathf.Max(0, (available - 64) / 2) : available;
            float walkWidth = !walking ? 0 : stacked || count == 0 ? span : span * 3 / (3 + count);
            if (walking)
            {
                float size = Mathf.Min(rowHeight, portrait ? 326 : 280);
                haram?.FitRoom(left, feet, walkWidth, size);
                plum?.FitRoom(left, feet, walkWidth, size);
            }
            if (count == 0) return;
            float start = left + (stacked ? 0 : walkWidth);
            float cell = (w - left - start) / count;
            float headroom = room == HubRoomId.Practice && !stacked ? 48 : 0;
            float body = Mathf.Max(0, Mathf.Min(portrait ? 326 : 280, rowHeight - headroom, cell * 1.5f));
            float baseline = stacked ? feet - rowHeight - 16 : feet;
            for (int i = 0; i < count; i++)
            {
                float x = start + (i + .5f) * cell;
                if (room == HubRoomId.Studio)
                {
                    if (portrait && count == 1) x = w * .34f;
                    else if (!portrait)
                    {
                        // Keep the console clear. Add a second person beside each speaker.
                        int firstGroup = (count + 1) / 2;
                        bool onLeft = i < firstGroup;
                        int index = onLeft ? i : i - firstGroup;
                        int groupSize = onLeft ? firstGroup : count - firstGroup;
                        x = w * (onLeft ? .19f : .81f) + (index - .5f * (groupSize - 1)) * body * .72f;
                    }
                }
                performers[i].Place(x, baseline, body);
            }
        }

        internal void Tick()
        {
            if (room != HubRoomId.Practice) return;
            for (int i = 0; i < count; i++)
            {
                float phase = Time.unscaledTime * 3.4f + i * 1.9f;
                performers[i].Note.anchoredPosition = new Vector2(2 * Mathf.Cos(phase), 25 + 4 * Mathf.Sin(phase));
            }
        }

        private sealed class Performer
        {
            internal readonly RectTransform Root, Note;
            private readonly RawImage art;
            private readonly RectTransform silhouette, shadow;

            internal Performer(RectTransform parent)
            {
                Root = Ui.Node(parent, "Performer");
                shadow = Ui.Shape(Root, "Shadow", Shapes.Circle, Theme.Alpha(Theme.Bg, .36f), Image.Type.Simple).rectTransform;
                art = Ui.Fill(Ui.Node(Root, "Cartoon")).gameObject.AddComponent<RawImage>();
                art.raycastTarget = false;
                silhouette = Ui.Portrait(Root, null);
                Note = Ui.Shape(Root, "Training note", Shapes.Circle, Theme.Surface, Image.Type.Simple).rectTransform;
                Note.anchorMin = Note.anchorMax = new Vector2(.5f, 1);
                Note.sizeDelta = new Vector2(34, 34);
                Note.anchoredPosition = new Vector2(0, 25);
                Ui.Icon(Note, "music", 24, Theme.Teal);
            }

            internal void Show(string name, bool training)
            {
                string key = name switch
                {
                    "하람" or "윤하람" => "Haram", "플럼" => "Plum", "세이지" => "Sage", "네이비" => "Navy",
                    _ => null
                };
                art.texture = key == null ? null : Resources.Load<Texture2D>("Cartoons/" + key);
                art.enabled = art.texture != null;
                silhouette.gameObject.SetActive(!art.enabled);
                Note.gameObject.SetActive(training);
                Root.name = name + (training ? " training" : " recording");
                Root.gameObject.SetActive(true);
            }

            internal void Place(float x, float feet, float size)
            {
                // Four confirmed cartoons have a transparent 2:3 canvas.
                float w = size * 2 / 3;
                Ui.Place(Root, x - w / 2, feet - size, w, size);
                Ui.Place(shadow, w * .22f, size * .95f, w * .56f, size * .07f);
                Ui.Place(silhouette, w * .1f, size * .05f, w * .8f, size * .9f);
            }
        }
    }
}
