#if UNITY_EDITOR
using System;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static void VerifyUpgrades()
        {
            int checks=0;
            void Check(bool ok,string test)
            {
                if(!ok)throw new InvalidOperationException("Puzzle upgrade: "+test);
                checks++;
            }

            var a=new Agency();
            var x=new Artist{id=0};
            a.artists.Add(x);
            Init(a);
            var s=a.puzzle;
            x.xp[1]=120;
            // 첫 멤버의 5×5 퍼즐판에서 모든 모양을 탐색해 방향별 점유 칸이 실제 결과와 일치하는지 비교한다.
            for(int shape=0;shape<ShapesOf.Length;shape++)
            for(int turn=0;turn<4;turn++)
            {
                s.blocks.Clear();
                var old=Issue(s,0,0,shape,0);
                int anchor=Origin+FrameStart(old,turn);
                Check(Manual(s,x,0,old,turn,anchor),"initial placement");
                var next=Issue(s,1,1,shape,1);
                var g=Stats(a,x).boards[0];
                Check(HasUpgrade(a,x,0) && UpgradeFits(g,x,next,old,out int rotation) &&
                    rotation==turn,"rotated target");
                for(int t=0;t<4;t++)
                {
                    bool exact=Shape(old,turn).SequenceEqual(Shape(next,t));
                    Check((UpgradeAt(g,x,next,t,anchor)==old)==exact,"footprint");
                }
                Check(UpgradeAt(g,x,next,turn,anchor+1)==null,"shift");
            }

            s.blocks.Clear();
            var resident=Issue(s,0,0,3,0);
            Check(Manual(s,x,0,resident,0,Origin),"L shape");
            Issue(s,1,1,OriginalShapes,0);
            Issue(s,1,1,0,0);
            Issue(s,0,1,3,0);
            Check(!HasUpgrade(a,x,0),"reflection, smaller, equal stars");
            var candidate=Issue(s,1,2,3,2);
            Check(!HasUpgrade(a,x,0),"unqualified");
            x.xp[2]=120;
            Check(HasUpgrade(a,x,0) && !HasUpgrade(a,x,1),"skill and board");
            int version=s.revision;
            bool Apply()=>SwapUpgrade(s,x,0,candidate,0,Origin,resident);
            resident.locked=true;
            Check(!HasUpgrade(a,x,0) && !Apply(),"locked target");
            resident.locked=false;
            candidate.locked=true;
            Check(!HasUpgrade(a,x,0) && !Apply(),"locked stock");
            candidate.locked=false;
            candidate.owner=1;
            Check(!HasUpgrade(a,x,0) && !Apply(),"another member");
            candidate.owner=-1;
            Check(!SwapUpgrade(s,x,0,candidate,0,Origin,s.blocks[1]),"changed target");
            s.blocks.Remove(candidate);
            Check(!Apply() && s.revision==version && resident.owner==x.id,"stale inventory");

            // 보관함과 퍼즐판이 가득 차도 일대일 교체할 수 있다. 가장 낮은 성급 블록을 바꾸면 완성 보상에 영향을 준다.
            s.blocks.Clear();
            s.encore[0]=1;
            for(int y=0;y<5;y++)
            {
                var row=Issue(s,y==0?0:1,1,9,0);
                Check(Manual(s,x,0,row,0,Origin+y*Step),"complete row");
            }
            var low=s.blocks[0];
            var high=Issue(s,1,2,9,1);
            high.heldForLayout=true;
            while(!IsFull(a))Issue(s,0,0,0,0);
            var before=Stats(a,x).boards[0];
            version=s.revision;
            Check(before.Complete && !before.HasSpace(high) && HasUpgrade(a,x,0),"both full");
            var preview=PreviewUpgrade(s,x,0,high,2,Origin,out var found);
            Check(preview!=null && found==low && preview.Complete && preview.minimum==1 &&
                preview.multiplier>before.multiplier,"preview completion");
            Check(s.revision==version && low.owner==x.id && high.owner<0 &&
                before.minimum==0 && before.filled[Origin]==low,"read-only preview");
            Check(SwapUpgrade(s,x,0,high,2,Origin,low),"swap");
            var after=Stats(a,x).boards[0];
            Check(s.revision==version+1 && after.Complete && after.filled[Origin]==high &&
                after.bonus.SequenceEqual(preview.bonus) && after.completion==preview.completion &&
                after.pay==preview.pay,"single revision and preview parity");
            Check(Stock(s)==Capacity(a) && s.blocks.Count==Capacity(a)+5 &&
                low.owner<0 && !Allowed(low,0,true) && !high.heldForLayout,"protected return");
            Check(!HasUpgrade(a,x,0) && !SwapUpgrade(s,x,0,low,0,Origin,high) &&
                s.revision==version+1,"no downgrade");
            UnityEngine.Debug.Log("PUZZLE UPGRADE PASS checks="+checks);
        }
    }
}
#endif
