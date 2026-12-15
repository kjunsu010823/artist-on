using MusicTycoon.Features.Training;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    // Only display an owned artist whose room and matching walk rig are known.
    internal sealed class HubWalkers
    {
        private readonly RectTransform studio, lounge, practice;
        private PracticeWalkerGraphic haram, plum;

        internal HubWalkers(RectTransform studio, RectTransform office, RectTransform lounge, RectTransform practice)
        {
            this.studio = studio;
            this.lounge = lounge;
            this.practice = practice;
            // Recruitment is not an owned artist state, so the office has no assigned walker.
        }

        internal void Refresh(TrainingApi.Artist[] artists)
        {
            var first = RoomFor(artists, "하람");
            var second = RoomFor(artists, "플럼");
            bool together = first && first == second;
            Place(ref haram, first, "Haram", together ? -1 : 0);
            Place(ref plum, second, "Plum", together ? 1 : 0);
        }

        private RectTransform RoomFor(TrainingApi.Artist[] artists, string name)
        {
            if (artists == null) return null;
            foreach (var artist in artists)
            {
                if (artist == null || artist.id <= 0 || artist.name != name) continue;
                return artist.status switch
                {
                    "IDLE" or "ON_GIG" => lounge,
                    "PRODUCING" => studio,
                    "TRAINING" => practice,
                    _ => null
                };
            }
            return null;
        }

        private static void Place(ref PracticeWalkerGraphic actor, RectTransform room, string id, int lane)
        {
            if (!room)
            {
                if (actor) actor.gameObject.SetActive(false);
                return;
            }
            if (!actor)
            {
                var node = HubWidgets.Node(room, id + " walk");
                node.gameObject.SetActive(false);
                HubWidgets.Fill(node);
                actor = node.gameObject.AddComponent<PracticeWalkerGraphic>();
                actor.Initialize(id);
            }
            else if (actor.transform.parent != room)
                actor.transform.SetParent(room, false);
            actor.Begin(lane);
        }
    }
}
