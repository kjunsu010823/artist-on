using System;
using System.Collections.Generic;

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
        public int[] startLevel=new int[4];
        public long[] workByArtist = new long[4], studioByArtist = new long[4];
        public int firstBlockId, mailedBlocks;
        public List<PuzzleBlock> pieces=new();
        public int[] blocks = new int[4];
        public long Gross => work + studio;
        public long Net => work + studio + refund - production - tuition - fixedCosts;

        // Net inventory change after supply and any automatic combinations.
        internal void Stock(PuzzleState state, int direction)
        {
            if (state?.blocks == null) return;
            foreach (var block in state.blocks)
                if ((uint)block.grade < 4) blocks[block.grade] += direction;
        }

        // 영수증이 열린 뒤의 실시간 보급은 제외한다. 자동 조합으로 사라진 재료도 빼고 결과만 보존한다.
        internal void RecordPieces(PuzzleState state,int first)
        {
            if(state?.blocks==null || firstBlockId<0 || state.nextId==first)return;
            pieces??=new List<PuzzleBlock>();
            var retained=new HashSet<int>();
            foreach(var block in state.blocks)if(block.uid>=firstBlockId)retained.Add(block.uid);
            pieces.RemoveAll(p=>!retained.Contains(p.uid));
            foreach(var block in state.blocks)
                if(block.uid>=first)
                    pieces.Add(new PuzzleBlock{uid=block.uid,grade=block.grade,shape=block.shape,session=block.session,trait=block.trait});
        }
    }

    public sealed partial class Agency
    {
        public RewardLedger rewards = new();

        internal void RestoreProgress()
        {
            RestoreRecovery();
            RestorePuzzleMail();
            // Original saves tracked only the first and last stop of the tour.
            if (!Founding && guided && artists.Count > 0)
            {
                lesson = 1;
                while (lesson < BuildOrder.Length && rooms[BuildOrder[lesson]] > 0) lesson++;
                if (lesson == BuildOrder.Length && Automated) FinishTour(clock);
            }
            if (rewards?.xp?.Length != 4 || rewards.blocks?.Length != 4 || Touring || artists.Count == 0)
                rewards = new RewardLedger();
            if(rewards.workByArtist?.Length!=4)rewards.workByArtist=new long[4];
            if(rewards.startLevel?.Length!=4)rewards.startLevel=new int[4];
            if(rewards.studioByArtist?.Length!=4)rewards.studioByArtist=new long[4];
            rewards.pieces??=new List<PuzzleBlock>();
            if(rewards.firstBlockId==0 && rewards.ticks>0)rewards.firstBlockId=-1;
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
        public int Accrue(long now, bool returning, out bool settled) => Accrue(now,returning,out settled,null);

        // 실시간 표시는 정산 내역과 분리한다. 복귀 중에는 누적된 이펙트를 재생하지 않는다.
        internal int Accrue(long now, bool returning, out bool settled, TickGains live)
        {
            bool running = rewards.focus && !rewards.pending;
            bool eligible = artists.Count > 0 && !Touring;
            RewardLedger report = eligible && (running || returning) ? rewards : null;
            live?.Clear();
            int steps = Advance(now, report, returning || !eligible || rewards.pending ? null : live,returning);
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
