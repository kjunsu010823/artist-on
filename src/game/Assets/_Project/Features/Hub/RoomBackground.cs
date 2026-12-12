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
