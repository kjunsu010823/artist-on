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

    [Serializable] public sealed class HubIdleIncome
    {
        public int goldPerMinute, secondsToTick, workTicks, restTicks, dailyBill, billCarry, supportTicks;
        public bool working;
    }

    // A display-only cursor. Neither the snapshot balance nor any outgoing request is changed.
    internal sealed class IdleEstimate
    {
        private const int TicksPerDay = 2880, MaxTicks = 30 * TicksPerDay;
        private const int WorkPeriod = 150, RestPeriod = 8, RegularBill = 190000;
        private readonly int pay;
        private readonly bool working;
        private int work, rest, bill, carry, support, ticks;
        private double next;
        private long value;

        private IdleEstimate(HubIdleIncome income, long balance, double receivedAt)
        {
            value = balance;
            next = receivedAt + income.secondsToTick;
            pay = income.goldPerMinute / 2;
            working = income.working;
            work = income.workTicks;
            rest = income.restTicks;
            bill = income.dailyBill;
            carry = income.billCarry;
            support = income.supportTicks;
        }

        internal static IdleEstimate Create(HubIdleIncome income, long balance, double receivedAt)
        {
            if (income == null || balance < 0 || income.goldPerMinute < 0 || income.secondsToTick is < 1 or > 30 ||
                income.workTicks is < 0 or >= WorkPeriod || income.restTicks is < 0 or > RestPeriod ||
                income.restTicks > 0 && income.workTicks != 0 || income.billCarry is < 0 or >= TicksPerDay ||
                income.dailyBill < 0 || income.supportTicks is < 0 or > TicksPerDay)
                return null;
            return new IdleEstimate(income, balance, receivedAt);
        }

        internal long At(double now)
        {
            // Consume each elapsed tick once, including on return from background.
            while (ticks < MaxTicks && now >= next)
            {
                if (rest > 0) rest--;
                else if (working)
                {
                    value += Math.Min(long.MaxValue - value, pay);
                    if (++work == WorkPeriod)
                    {
                        work = 0;
                        rest = RestPeriod;
                    }
                }
                long accrued = (long)carry + bill;
                value = Math.Max(0, value - accrued / TicksPerDay);
                carry = (int)(accrued % TicksPerDay);
                if (support > 0 && --support == 0) bill = RegularBill;
                ticks++;
                next += 30;
            }
            return value;
        }
    }

    public readonly struct HubHudSnapshot
    {
        public long Balance { get; }
        internal IdleEstimate Estimate { get; }
        internal long DisplayBalance => Estimate?.At(Time.realtimeSinceStartupAsDouble) ?? Balance;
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
            HubActivity[] activities = null, HubGoal goal = null, HubIdleIncome idle = null)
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
            Estimate = IdleEstimate.Create(idle, balance, ReceivedAt);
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
        public static event Action Changed;

        public static void Set(HubHudSnapshot? snapshot) => Publish(snapshot, false);

        // This only enables a quote. A newer debit must not be masked by an older estimate.
        internal static long QuoteBalance(long balance) =>
            Current is { } hud && hud.Estimate != null
                ? QuoteBalance(balance, hud.Balance, hud.DisplayBalance) : balance;

        internal static long QuoteBalance(long board, long confirmed, long displayed) =>
            board >= confirmed ? Math.Max(board, displayed) : board;

        // A notification may confirm a server-side change while the client is in another screen.
        internal static bool NeedsReconciliation(string type, HubActivity[] jobs) => type switch
        {
            "AUCTION_OUTBID" or "AUCTION_WON" => true,
            "GIG_DONE" => jobs != null && Array.Exists(jobs, job => job?.kind == "GIG"),
            "TRAINING_DONE" => jobs != null && Array.Exists(jobs, job => job?.kind == "TRAINING"),
            "PRODUCTION_DONE" => jobs != null && Array.Exists(jobs, job => job?.kind == "PRODUCTION" && !job.done),
            _ => false
        };

        internal static void Publish(HubHudSnapshot? snapshot, bool connectionLost)
        {
            Current = snapshot;
            ConnectionLost = connectionLost;
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession()
        {
            Current = null;
            ConnectionLost = false;
            Changed = null;
        }
    }
}
