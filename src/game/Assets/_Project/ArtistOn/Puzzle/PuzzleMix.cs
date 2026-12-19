using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        // A recalled piece is still available for an explicit sale or mix.
        // Do not silently consume it while the player rearranges their board.
        static bool Allowed(PuzzleBlock block,int excluded,bool automatic=false) =>
            !block.locked && block.owner<0 && (!automatic || !block.heldForLayout) &&
            (excluded & (1<<block.shape))==0;

        // Freeze the inputs before any rolls. The FIFO prefix for each grade is
        // adjustable in triples; the outputs cannot become inputs in this pass.
        sealed class MixPlan
        {
            readonly List<PuzzleBlock>[] buckets=new List<PuzzleBlock>[4];
            readonly int excluded;
            readonly bool automatic;
            public readonly int[] count=new int[4];
            public int Total => count[0]+count[1]+count[2]+count[3];
            public int Available(int grade) => buckets[grade]?.Count??0;

            public MixPlan(Agency a,int gradeMask,int excludeMask,bool automatic=false)
            {
                excluded=excludeMask;
                this.automatic=automatic;
                int max=Manager(a);
                foreach(var p in a.puzzle.blocks) {
                    if ((uint)p.grade>=4 || p.grade>max || (gradeMask & (1<<p.grade))==0 || !Allowed(p,excluded,automatic)) continue;
                    (buckets[p.grade]??=new List<PuzzleBlock>()).Add(p);
                }
                for(int g=0;g<4;g++) {
                    int n=Available(g);
                    if(n<3) continue;
                    buckets[g].Sort((x,y)=>x.uid.CompareTo(y.uid));
                    count[g]=n-n%3;
                }
            }

            bool Valid(Agency a)
            {
                if(Total<=0)return false;
                var seen=new HashSet<int>();
                for(int g=0;g<4;g++) {
                    int n=count[g];
                    if (n==0)continue;
                    if (n<0 || n%3!=0 || n>Available(g) || g>Manager(a))return false;
                    for(int i=0;i<n;i++) {
                        var p=buckets[g][i];
                        if (p.grade!=g || !Allowed(p,excluded,automatic) || !seen.Add(p.uid) ||
                            !a.puzzle.blocks.Contains(p)) return false;
                    }
                }
                return true;
            }

            public bool Apply(Agency a,int[] results=null)
            {
                // A supply tick may have consumed a reserved piece while the
                // confirmation sheet was open. Never substitute another piece.
                if (!Valid(a))return false;
                for(int g=0;g<4;g++) {
                    var parts=buckets[g];
                    for(int i=0;i<count[g];i+=3) {
                        var output=ConsumeThree(a,parts[i],parts[i+1],parts[i+2]);
                        if(results!=null)results[output.grade]++;
                    }
                }
                return true;
            }
        }

        static void AutoCombine(Agency a)
        {
            int max=Math.Min(2,Math.Min(Manager(a),a.puzzle.autoMix));
            if(max<0)return;
            // With fewer than three eligible inputs no plan needs to be allocated.
            int ones=0,twos=0,threes=0;
            foreach(var p in a.puzzle.blocks) {
                if(p.grade>max || !Allowed(p,a.puzzle.autoExcluded,true))continue;
                int n=p.grade switch {0=>++ones,1=>++twos,2=>++threes,_=>0};
                if(n<3)continue;
                var plan=new MixPlan(a,(1<<(max+1))-1,a.puzzle.autoExcluded,true);
                plan.Apply(a);
                return;
            }
        }
    }
}
