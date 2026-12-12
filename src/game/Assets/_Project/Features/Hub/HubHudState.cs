using System;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    public readonly struct HubHudSnapshot
    {
        public long Balance { get; }
        public long UnclaimedMail { get; }
        public long Notifications { get; }

        public HubHudSnapshot(long balance, long unclaimedMail, long notifications)
        {
            Balance = balance;
            UnclaimedMail = unclaimedMail;
            Notifications = notifications;
        }
    }

    // The session owner publishes an authenticated snapshot and clears it on logout.
    public static class HubHudState
    {
        public static HubHudSnapshot? Current { get; private set; }
        public static event Action Changed;

        public static void Set(HubHudSnapshot? snapshot)
        {
            Current = snapshot;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Current = null;
            Changed = null;
        }
    }
}
