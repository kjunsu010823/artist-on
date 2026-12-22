using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static bool HasUpgrade(Agency a,Artist x,int rank)
        {
            if(a==null || x==null || rank<0 || rank>x.Rank || Member(a,x.id)!=x)return false;
            var grid=Stats(a,x).boards[rank];
            if(grid.occupied==0)return false;
            foreach(var candidate in a.puzzle.blocks)
            {
                if(candidate.grade==0 || !Eligible(x,candidate))continue;
                foreach(int cell in grid.map.cells)
                {
                    var resident=grid.filled[cell];
                    if(resident!=null && resident.anchor==cell &&
                        UpgradeFits(grid,x,candidate,resident,out _))return true;
                }
            }
            return false;
        }

        // 각 모양은 회전 후에도 고유 ID를 가지며 반전 모양은 별도 ID를 쓴다. 기준점은 항상 첫 행의 첫 점유 칸이다.
        static bool UpgradeFits(Grid g,Artist x,PuzzleBlock candidate,PuzzleBlock resident,out int turn)
        {
            turn=resident?.turn??0;
            return resident!=null && UpgradeAt(g,x,candidate,turn,resident.anchor)==resident;
        }

        // 드래그 중에는 현재 퍼즐판만 검사하며 미리보기 복제본을 만들지 않는다. 대칭 도형은 반 바퀴 돌려도 일치할 수 있다.
        static PuzzleBlock UpgradeAt(Grid g,Artist x,PuzzleBlock candidate,int turn,int anchor)
        {
            if(g==null || x==null || candidate==null || (uint)turn>=4 || (uint)anchor>=Size)return null;
            var resident=g.filled[anchor];
            if(resident==null || resident.anchor!=anchor || resident.locked ||
                resident.owner!=x.id || resident.board!=g.rank || resident.shape!=candidate.shape ||
                resident.grade>=candidate.grade || !Eligible(x,candidate) || g.rank>x.Rank)return null;
            foreach(int offset in Shape(candidate,turn))
            {
                int cell=anchor+offset;
                if((uint)cell>=Size || g.filled[cell]!=resident)return null;
            }
            return resident;
        }

        static Grid PreviewExchange(PuzzleState s,Artist x,int rank,PuzzleBlock next,int turn,int anchor,
            List<PuzzleBlock> overlaps)
        {
            overlaps.Clear();
            if(s==null || x==null || rank<0 || rank>x.Rank || next==null ||
                next.locked || !CanEquip(x,next) || !s.blocks.Contains(next) ||
                (next.owner>=0 && (next.owner!=x.id || next.board!=rank)))return null;
            var current=new Grid(s,x,rank);
            if(!current.CollectOverlaps(next,turn,anchor,overlaps) || overlaps.Count==0)return null;
            var after=new Grid(s,x,rank,next,overlaps);
            if(!after.Fits(next,turn,anchor)){overlaps.Clear();return null;}
            after.Add(next,turn,anchor);
            after.Score(s.encore[x.id*4+rank]);
            return after;
        }

        static bool SwapExchange(PuzzleState s,Artist x,int rank,PuzzleBlock next,int turn,int anchor,
            List<PuzzleBlock> expected)
        {
            var current=new List<PuzzleBlock>();
            if(PreviewExchange(s,x,rank,next,turn,anchor,current)==null || current.Count!=expected.Count)return false;
            foreach(var piece in current)if(!expected.Contains(piece))return false;
            // Return every whole displaced piece and update the board once.
            foreach(var piece in current)
            {
                piece.owner=-1;
                piece.heldForLayout=true;
            }
            Put(s,x,rank,next,turn,anchor);
            return true;
        }
    }
}
