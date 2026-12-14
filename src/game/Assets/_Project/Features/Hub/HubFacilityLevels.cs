using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    // The session owner supplies authoritative facility levels and clears them on logout.
    public static class HubFacilityLevels
    {
        private static readonly Dictionary<HubRoomId, int> levels = new();
        public static event Action Changed;

        public static int GetLevel(HubRoomId room) => levels.TryGetValue(room, out int level) ? level : 1;

        public static void SetLevel(HubRoomId room, int level)
        {
            if (level < 1) throw new ArgumentOutOfRangeException(nameof(level));
            if (GetLevel(room) == level) return;
            levels[room] = level;
            Changed?.Invoke();
        }

        public static void Clear()
        {
            if (levels.Count == 0) return;
            levels.Clear();
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            levels.Clear();
            Changed = null;
        }
    }
}
