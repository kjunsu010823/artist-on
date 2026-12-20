using System;

namespace MusicTycoon.ArtistOn
{
    // A receipt for transactions already posted. Saving it with the agency also
    // preserves an interrupted focus session without applying any payment twice.
    [Serializable]
    public sealed class RewardLedger
    {
        public bool focus, pending;
        public long ticks, work, studio, production, tuition, fixedCosts, interest, refund, recordings;
        public string auction;
        public double[] xp = new double[4];
        public int[] blocks = new int[4];
        public long Net => work + studio + refund - production - tuition - fixedCosts;

        // Net inventory change after supply and any automatic combinations.
        internal void Stock(PuzzleState state, int direction)
        {
            if (state?.blocks == null) return;
            foreach (var block in state.blocks)
                if ((uint)block.grade < 4) blocks[block.grade] += direction;
        }
    }

    public sealed partial class Agency
    {
        public RewardLedger rewards = new();

        internal void RestoreProgress()
        {
            RestoreRecovery();
            // Original saves tracked only the first and last stop of the tour.
            if (!Founding && guided && artists.Count > 0)
            {
                lesson = 1;
                while (lesson < BuildOrder.Length && rooms[BuildOrder[lesson]] > 0) lesson++;
                if (lesson == BuildOrder.Length && Automated) FinishTour(clock);
            }
            if (rewards?.xp?.Length != 4 || rewards.blocks?.Length != 4 || Touring || artists.Count == 0)
                rewards = new RewardLedger();
        }

        public void BeginFocus()
        {
            if (artists.Count == 0 || Touring || rewards.pending || rewards.focus) return;
            rewards = new RewardLedger { focus = true };
        }

        public void EndFocus()
        {
            if (rewards.focus) rewards.pending = true;
        }

        public bool AcknowledgeRewards()
        {
            if (!rewards.pending) return false;
            rewards = new RewardLedger();
            return true;
        }

        // The same 30-second clock drives live, background and focus progress.
        public int Accrue(long now, bool returning, out bool settled)
        {
            bool running = rewards.focus && !rewards.pending;
            bool eligible = artists.Count > 0 && !Touring;
            RewardLedger report = eligible && (running || returning) ? rewards : null;
            int steps = Advance(now, report);
            long before = money;
            settled = eligible && Settle(now);
            if (report != null)
            {
                report.ticks += steps;
                if (settled)
                {
                    report.refund += money - before;
                    report.auction = settlement;
                }
                if (returning && !running && (steps > 0 || settled)) report.pending = true;
            }
            return steps;
        }
    }
}
