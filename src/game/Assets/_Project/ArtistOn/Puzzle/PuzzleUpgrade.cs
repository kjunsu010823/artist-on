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

        // 每种形状在旋转后仍有唯一 ID，镜像另有 ID。锚点始终是首行的第一个占用格。
        static bool UpgradeFits(Grid g,Artist x,PuzzleBlock candidate,PuzzleBlock resident,out int turn)
        {
            turn=resident?.turn??0;
            return resident!=null && UpgradeAt(g,x,candidate,turn,resident.anchor)==resident;
        }

        // 拖动期间只查当前棋盘，不建立预览副本。对称图形转半圈也可能完全吻合。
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
            // 换出的旧块按回收规则保护。由 Put 统一更新版本，满仓时也不丢块。
            current.owner=-1;
            current.heldForLayout=true;
            Put(s,x,rank,next,turn,anchor);
            return true;
        }
    }
}
