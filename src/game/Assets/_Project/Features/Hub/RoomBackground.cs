using System;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    public enum HubRoomId { Lounge, Practice, Studio, Office }

    [CreateAssetMenu(menuName = "Music Tycoon/Hub/Room Background")]
    public sealed class RoomBackground : ScriptableObject
    {
        [Serializable]
        private struct LevelArtwork
        {
            [Min(2)] public int fromLevel;
            public Texture2D artwork;
            [Tooltip("Transparent overlay fitted to this room's rectangle in the building overview.")]
            public Texture2D overviewOverlay;
        }

        [SerializeField] private Texture2D baseArtwork;
        [SerializeField] private LevelArtwork[] upgrades = Array.Empty<LevelArtwork>();

        public static RoomBackground Load(HubRoomId room) =>
            Resources.Load<RoomBackground>("Hub/Rooms/" + room);

        public Texture2D GetTexture(int facilityLevel) => Resolve(facilityLevel, overview: false);

        public Texture2D GetOverviewOverlay(int facilityLevel) => Resolve(facilityLevel, overview: true);

        // Keep the notice board, console and practice floor in view without stretching the art.
        internal static Rect Cover(HubRoomId room, Texture source, float w, float h)
        {
            if (source == null || w <= 0 || h <= 0) return new Rect(0, 0, 1, 1);
            float ratio = (w / h) / ((float)source.width / source.height);
            float width = Mathf.Min(1, ratio), height = Mathf.Min(1, 1 / ratio);
            Vector2 focus = room switch
            {
                HubRoomId.Office => new Vector2(.43f, .47f),
                HubRoomId.Studio => new Vector2(.5f, .36f),
                HubRoomId.Practice => new Vector2(.5f, .45f),
                _ => new Vector2(.51f, .67f)
            };
            return new Rect(Mathf.Clamp(focus.x - width / 2, 0, 1 - width),
                Mathf.Clamp(1 - focus.y - height / 2, 0, 1 - height), width, height);
        }

        private Texture2D Resolve(int facilityLevel, bool overview)
        {
            Texture2D result = overview ? null : baseArtwork;
            int bestLevel = 1;
            foreach (LevelArtwork upgrade in upgrades)
            {
                Texture2D candidate = overview ? upgrade.overviewOverlay : upgrade.artwork;
                if (candidate != null && upgrade.fromLevel > bestLevel && upgrade.fromLevel <= facilityLevel)
                {
                    result = candidate;
                    bestLevel = upgrade.fromLevel;
                }
            }
            return result;
        }
    }
}
