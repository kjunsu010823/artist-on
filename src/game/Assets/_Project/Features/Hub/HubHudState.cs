using System;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    [Serializable] public sealed class HubActivity
    {
        public string kind, artistName, title;
        public long totalSeconds, remainingSeconds;
        public bool done;
    }

    [Serializable] public sealed class HubGoal
    {
        public string code, genreName;
        public long have, need, cost;
        public int unlockOrder;
    }

    public readonly struct HubHudSnapshot
    {
        public long Balance { get; }
        public long UnclaimedMail { get; }
        public long Notifications { get; }
        public string AgencyName { get; }
        public int AgencyLevel { get; }
        public int AgencyExp { get; }
        public int LevelStartExp { get; }
        public int? NextLevelExp { get; }
        public int ArtistCount { get; }
        public int ArtistCapacity { get; }
        // Missing data hides the card. An empty list means everyone is idle.
        public HubActivity[] Activities { get; }
        public HubGoal Goal { get; }
        public double ReceivedAt { get; }

        public bool HasAgency => !string.IsNullOrWhiteSpace(AgencyName) && AgencyLevel > 0 &&
            AgencyExp >= 0 && LevelStartExp >= 0 && (!NextLevelExp.HasValue || NextLevelExp.Value > LevelStartExp);
        public bool IsMaxLevel => HasAgency && !NextLevelExp.HasValue;
        public float LevelProgress => !HasAgency ? 0 : !NextLevelExp.HasValue ? 1 :
            Mathf.InverseLerp(LevelStartExp, NextLevelExp.Value, AgencyExp);
        public bool HasRoster => ArtistCount >= 0 && ArtistCapacity > 0;

        public HubHudSnapshot(long balance, long unclaimedMail, long notifications,
            string agencyName = null, int agencyLevel = 0, int agencyExp = -1, int levelStartExp = -1,
            int? nextLevelExp = null, int artistCount = -1, int artistCapacity = 0,
            HubActivity[] activities = null, HubGoal goal = null)
        {
            Balance = balance;
            UnclaimedMail = unclaimedMail;
            Notifications = notifications;
            AgencyName = agencyName;
            AgencyLevel = agencyLevel;
            AgencyExp = agencyExp;
            LevelStartExp = levelStartExp;
            NextLevelExp = nextLevelExp;
            ArtistCount = artistCount;
            ArtistCapacity = artistCapacity;
            Activities = activities;
            Goal = string.IsNullOrWhiteSpace(goal?.code) ? null : goal;
            ReceivedAt = Time.realtimeSinceStartupAsDouble;
        }

        // A read receipt must not restart activity timers or drop the other cards.
        private HubHudSnapshot(HubHudSnapshot source, long notifications)
        {
            this = source;
            Notifications = notifications;
        }

        public HubHudSnapshot With(long notifications) => new(this, notifications);
    }

    // The session owner publishes an authenticated snapshot and clears it on logout.
    public static class HubHudState
    {
        public static HubHudSnapshot? Current { get; private set; }
        public static bool ConnectionLost { get; private set; }
        /// <summary>The server's maintenance text (with its end time) while the HUD read is refused for maintenance.</summary>
        public static string Maintenance { get; private set; }
        public static event Action Changed;

        public static void Set(HubHudSnapshot? snapshot) => Publish(snapshot, false);

        internal static void Publish(HubHudSnapshot? snapshot, bool connectionLost, string maintenance = null)
        {
            Current = snapshot;
            ConnectionLost = connectionLost;
            Maintenance = connectionLost ? maintenance : null;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Current = null;
            ConnectionLost = false;
            Maintenance = null;
            Changed = null;
        }
    }
}
