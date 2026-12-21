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

        static Grid PreviewUpgrade(PuzzleState s,Artist x,int rank,PuzzleBlock next,int turn,int anchor,
            out PuzzleBlock resident)
        {
            resident=null;
            if(s==null || x==null || rank<0 || rank>x.Rank || next==null ||
                !Eligible(x,next) || !s.blocks.Contains(next))return null;
            var current=UpgradeAt(new Grid(s,x,rank),x,next,turn,anchor);
            if(current==null)return null;
            var after=new Grid(s,x,rank,current);
            if(!after.Fits(next,turn,anchor))return null;
            after.Add(next,turn,anchor);
            after.Score(s.encore[x.id*4+rank]);
            resident=current;
            return after;
        }

        static bool SwapUpgrade(PuzzleState s,Artist x,int rank,PuzzleBlock next,int turn,int anchor,
            PuzzleBlock expected)
        {
            if(expected==null || PreviewUpgrade(s,x,rank,next,turn,anchor,out var current)==null ||
                current!=expected)return false;
            // 교체된 기존 블록은 회수 규칙에 따라 보호한다. Put에서 버전을 일괄 갱신하며 보관함이 가득 차도 블록을 잃지 않는다.
            current.owner=-1;
            current.heldForLayout=true;
            Put(s,x,rank,next,turn,anchor);
            return true;
        }
    }
}
