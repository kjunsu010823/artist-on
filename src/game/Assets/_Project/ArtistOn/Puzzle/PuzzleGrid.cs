using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal sealed class Grid
        {
            internal Map map;
            internal PuzzleBlock[] filled = new PuzzleBlock[Size];
            internal int rank, occupied, minimum = 3;
            internal double pay, multiplier;
            internal readonly double[] bonus = new double[5];
            internal bool Complete => occupied == map.cells.Length;

            internal Grid(PuzzleState s, Artist member, int r, PuzzleBlock except = null,
                List<PuzzleBlock> displaced = null)
            {
                rank = r;
                map = Layout(member.id,r);
                foreach (var p in s.blocks) {
                    if (p.owner != member.id || p.board != r || p == except ||
                        (displaced!=null && displaced.Contains(p)) || !CanEquip(member,p)) continue;
                    if (!Fits(p,p.turn,p.anchor)) continue;
                    Add(p,p.turn,p.anchor);
                }
            }
            internal double BasePay(PuzzleBlock p) => (500 << rank) * (double)Count(p) / map.cells.Length *
                (1 + .02 * (Count(p)-2)) / (1 << Math.Max(0,rank-p.grade));

            internal void Add(PuzzleBlock p,int turn,int anchor)
            {
                foreach (int d in Shape(p,turn)) filled[anchor+d]=p;
                minimum=Math.Min(minimum,p.grade);
                occupied+=Count(p);
                pay+=BasePay(p);
            }
            internal double completion;
            internal static double CompletionRate(int grade) => .15 + .10*grade;
            internal static int CompletionLuck(int rank,int grade) => rank==3?grade+1:0;
            internal void Score(int encore)
            {
                Array.Clear(bonus,0,bonus.Length);
                foreach(int i in map.cells) {
                    var p = filled[i];
                    if (p == null) continue;
                    int j = map.zone[i];
                    bonus[j] += map.Multiplier(i,p.trait);
                }
                multiplier = Complete ? CompletionRate(minimum) : 0;
                bonus[4] = Complete ? CompletionLuck(rank,minimum)*.01 : 0;
                for(int j=0;j<4;j++)
                    bonus[j] *= (rank == 0 ? 2 : 1) * (j<2 ? .04 : .02) /
                        map.max[j];
                completion=bonus[encore]*multiplier;
                bonus[encore]+=completion;
            }

            internal bool Fits(PuzzleBlock p,int turn,int anchor)
            {
                if ((uint)turn>=4 || (uint)anchor>=Size) return false;
                foreach(int d in Shape(p,turn)) {
                    int i = anchor+d;
                    if ((uint)i >= Size || map.weight[i]==0 || filled[i]!=null) return false;
                }
                return true;
            }

            // Collect whole pieces touched by the candidate. Locked pieces and
            // cells outside the board invalidate the entire replacement.
            internal bool CollectOverlaps(PuzzleBlock p,int turn,int anchor,List<PuzzleBlock> overlaps)
            {
                overlaps.Clear();
                if((uint)turn>=4 || (uint)anchor>=Size)return false;
                foreach(int offset in Shape(p,turn))
                {
                    int cell=anchor+offset;
                    if((uint)cell>=Size || map.weight[cell]==0){overlaps.Clear();return false;}
                    var resident=filled[cell];
                    if(resident==null || resident==p)continue;
                    if(resident.locked){overlaps.Clear();return false;}
                    if(!overlaps.Contains(resident))overlaps.Add(resident);
                }
                return true;
            }
            // Check placement availability without filtering stored blocks.
            internal bool HasSpace(PuzzleBlock p)
            {
                if (Count(p) > map.cells.Length-occupied) return false;
                for (int t=0; t<4; t++)
                    foreach (int i in map.cells)
                        if (Fits(p,t,i)) return true;
                return false;
            }
        }

        static int RequiredSkill(int grade) => Math.Min(grade,2);
        static bool CanEquip(Artist member,PuzzleBlock block) =>
            member.Rank>=block.grade || member.Skill(block.session)>=RequiredSkill(block.grade);
        static bool Eligible(Artist x,PuzzleBlock p) => p.owner<0 && !p.locked && CanEquip(x,p);

        static string EquipRequirement(PuzzleBlock block) => block.grade==0?"장착 제한 없음":
            Sessions[block.session]+" "+Skills[RequiredSkill(block.grade)]+" 또는 종합 "+Grades[block.grade];

        // Both moving and removing are evaluated on a throwaway board. The real block
        // remains in its original slot (including after closing or rotating the app).
        static Grid Preview(PuzzleState s,Artist x,int rank,PuzzleBlock p,int turn,int anchor,bool remove)
        {
            if (p == null || p.locked || !s.blocks.Contains(p) || rank<0 || rank>x.Rank ||
                (p.owner>=0 && (p.owner!=x.id || p.board!=rank))) return null;
            var g=new Grid(s,x,rank,p);
            if (remove) {
                if (p.owner<0) return null;
            } else {
                if (!CanEquip(x,p) || !g.Fits(p,turn,anchor)) return null;
                g.Add(p,turn,anchor);
            }
            g.Score(s.encore[x.id*4+rank]);
            return g;
        }

        static void Put(PuzzleState s,Artist x,int r,PuzzleBlock p,int t,int anchor)
        {
            p.owner=x.id; p.board=r; p.anchor=anchor; p.turn=t;
            p.heldForLayout=false;
            s.revision++;
        }
        static bool Manual(PuzzleState s,Artist x,int r,PuzzleBlock p,int t,int anchor)
        {
            if (r<0 || r>x.Rank || p.locked || !CanEquip(x,p) ||
                (p.owner>=0 && (p.owner!=x.id || p.board!=r)) || !s.blocks.Contains(p)) return false;
            if (!new Grid(s,x,r,p).Fits(p,t,anchor)) return false;
            Put(s,x,r,p,t,anchor);
            return true;
        }

        /// <summary>Failure is reported to editor and CI callers through exceptions.</summary>
        public static void Smoke()
        {
#if UNITY_EDITOR
            VerifyUpgrades();
            GestureChecks(1460,720);
            GestureChecks(720,1460);
            GestureChecks(720,900);
#endif
            void Check(bool ok,string error) { if (!ok) throw new InvalidOperationException("Puzzle: "+error); }
            for(int i=0; i<Maps.Length; i++) {
                int rank = i/4;
                var map=Maps[i];
                Check(map.cells.Length==new[]{25,40,64,100}[rank],"area");
                int max=0;
                foreach(int w in map.max) { Check(w>0,"zone"); max+=w; }
                Check(max==2*(map.cells.Length+4),"stars");
            }
            for (int i=0;i<ShapesOf.Length;i++)
            for (int t=0;t<4;t++) {
                Check(Rotate(Rotate(Rotate(Rotate(t))))==t,"transform");
                Check(ShapesOf[i][t][0]==0 && ShapesOf[i][t].Length==ShapesOf[i][0].Length,"anchor");
            }
            var a = new Agency {artists = new System.Collections.Generic.List<Artist>(),
                staff = new[] {0}, rooms=new[] {1}, rank=0 };
            var x = new Artist { id=0 };
            a.artists.Add(x);
            Init(a);
            Starter(a); Starter(a);
            var s=a.puzzle;
            Check(s.blocks.Count==4 && Stock(s)==3 && Base(a,x)>500,"starter");
            Check(Progress(a,x)==(2,25) && Progress(a,null)==(0,0),"progress");
            var first=s.blocks[0];
            var preview=Preview(s,x,0,s.blocks[2],0,Origin,false);
            Check(preview!=null && preview.occupied==4 && s.blocks[2].owner<0 && Progress(a,x)==(2,25),"preview only");
            Check(Preview(s,x,0,first,0,0,true).occupied==0 && first.owner==0,"preview removal");
            Check(!Manual(s,x,0,s.blocks[2],0,first.anchor),"collision");
            first.locked=true;
            Check(!Recall(a,first) && !Sell(a,first),"lock");
            first.locked=false;
            Check(Recall(a,first) && Base(a,x)==0,"recall");
            Check(!Manual(s,x,0,first,0,Origin+4),"edge");
            Check(Manual(s,x,0,first,0,Origin),"place");
            s.blocks[1].locked=true;
            Check(Combine(a,0,null)==null,"protected");
            s.blocks[1].locked=false;
            Check(Combine(a,0,null)!=null && Stock(s)==1,"combine");
            Advance(a,86400);
            Check(Progress(a,x)==(2,25),"no manager auto-fitting");
            Check(Combine(a,0,s.blocks[2],new []{s.blocks[2],s.blocks[2],s.blocks[3]})==null,
                "duplicate ingredients");
            Check(Stock(s)==Capacity(a),"offline supply stops at capacity");
            var old=a.money;
            Check(Sell(a,s.blocks[1]) && a.money>old,"sell");
            s.blocks.Clear(); s.revision++;
            // A 5 x 5 starter board tiled by 5 straight pentominoes.
            for (int y=0; y<5; y++) {
                var p = Issue(s,0,0,9,0);
                Check(Manual(s,x,0,p,0,Origin+y*Step),"complete");
            }
            Check(Math.Abs(Bonus(a,x,0)-.092)<1e-8,"encore");
            var reduced=Preview(s,x,0,s.blocks[4],0,0,true);
            Check(reduced.multiplier==0 && reduced.completion==0 && !reduced.Complete,"preview drops encore");
            Check(!Stats(a,x).boards[0].HasSpace(first) && Progress(a,x)==(25,25),"full board");
            Check(Recall(a,s.blocks[4]) && Bonus(a,x,0)<.09,"encore removal");
            var premium=Issue(s,3,1,9,0);
            Check(!Manual(s,x,0,premium,0,Origin+4*Step),"session requirement");
            x.xp[1]=51562;
            Check(Eligible(x,premium) && Progress(a,x)==(20,129),"weighted progress");
            Check(Manual(s,x,0,premium,0,Origin+4*Step),"professional");
            Check(Math.Abs(Bonus(a,x,0)-.092)<1e-8,"minimum grade");
            foreach(var p in s.blocks) if (p.owner>=0) {p.session=1;p.grade=3;}
            s.revision++;
            Check(Math.Abs(Bonus(a,x,0)-.116)<1e-8,"S encore");
            s.encore[0]=1; s.revision++;
            Check(Math.Abs(Bonus(a,x,0)-.08)<1e-8 && Math.Abs(Bonus(a,x,1)-.058)<1e-8,"encore switch");
            a.rank=a.staff[0]=3; a.rooms=new[] {3,3,3,3,3};
            Check(SupplyRate(a)==147,"senior supply");
            for (int i=1;i<=4;i++) {
                var offer=Draw(a,3);
                if (i>1) Check(offer.session==1,"guided session");
            }
            for(int id=1;id<4;id++) {
                var other = new Agency();
                other.artists.Add(new Artist {id=id});
                Starter(other);
                Check(Base(other,other.artists[0])>500,"alternate starter");
            }
            // C-potential artists must be able to finish four-star boards through either route.
            var relaxed=new Agency();
            var learner=new Artist{id=0,potential=0};
            relaxed.artists.Add(learner);
            Init(relaxed);
            var relaxedState=relaxed.puzzle;
            var oneStar=Issue(relaxedState,0,2,9,1);
            var twoStar=Issue(relaxedState,1,2,9,1);
            var threeStar=Issue(relaxedState,2,2,9,1);
            var fourStar=Issue(relaxedState,3,2,9,1);
            Check(CanEquip(learner,oneStar) && !CanEquip(learner,twoStar) &&
                !CanEquip(learner,threeStar) && !CanEquip(learner,fourStar),"initial grade gates");
            learner.xp[2]=120;
            Check(CanEquip(learner,twoStar) && !CanEquip(learner,threeStar),"session Lv21");
            learner.xp[2]=1040;
            Check(CanEquip(learner,threeStar) && CanEquip(learner,fourStar) && learner.Skill(2)==2,
                "session Lv61 allows four stars");
            learner.xp[2]=0;
            learner.xp[0]=460;
            Check(CanEquip(learner,twoStar) && !CanEquip(learner,threeStar),"personal B alternative");
            learner.xp[0]=1160;
            Check(CanEquip(learner,threeStar) && !CanEquip(learner,fourStar),"personal A alternative");
            learner.xp[0]=learner.Cap(0);
            learner.xp[4]=learner.Cap(4);
            Check(learner.Rank==3 && learner.Skill(0)==2 && learner.Skill(2)==0 &&
                CanEquip(learner,fourStar),"C potential S rank bypass");
            for(int y=0;y<5;y++)
            {
                var piece=Issue(relaxedState,3,y+1,9,1);
                Check(Manual(relaxedState,learner,0,piece,0,Origin+y*Step),"four-star placement at personal S");
            }
            var completed=Stats(relaxed,learner).boards[0];
            Check(completed.Complete && completed.minimum==3 && Math.Abs(completed.multiplier-.45)<1e-9,
                "C potential full four-star bonus");
            Check(relaxed.Luck==0,"C board grants no luck");
#if UNITY_EDITOR
            VerifyCompletionLuck();
#endif
        }

#if UNITY_EDITOR
        static void VerifyCompletionLuck()
        {
            void Check(bool ok,string error)
            {
                if(!ok)throw new InvalidOperationException("Puzzle luck: "+error);
            }
            var a=new Agency{rank=3,staff=new[]{3,3,3,3},rooms=new[]{3,3,3,3,3}};
            var x=new Artist{id=0,potential=0};
            a.artists.Add(x);
            var legacy=new PuzzleBlock{uid=9,trait=4,owner=0,board=0,shape=0,grade=2,turn=1,anchor=Origin,locked=true};
            a.puzzle=new PuzzleState();
            a.puzzle.blocks.Add(legacy);
            a.puzzleMail.Add(new PuzzleMail{block=new PuzzleBlock{uid=10,trait=4,shape=2,grade=3}});
            a.rewards.pieces.Add(new PuzzleBlock{uid=9,trait=4});
            Init(a);
            Check(legacy.trait==1 && legacy.uid==9 && legacy.owner==0 && legacy.board==0 && legacy.turn==1 &&
                legacy.anchor==Origin && legacy.grade==2 && legacy.shape==0 && legacy.locked &&
                a.puzzleMail[0].block.trait==2 && a.rewards.pieces[0].trait==1,"legacy inventory, mail and receipt");
            for(int i=0;i<64;i++)Check(Draw(a,i%4).trait<4,"standard effect supply");
            for(int grade=0;grade<4;grade++)
            {
                SeedLuckBoard(a,x,grade);
                var s=a.puzzle;
                var completed=Stats(a,x).boards[3];
                Check(completed.Complete && completed.occupied==100 && a.Luck==grade+1,"S completion grade "+grade);
                Check(Math.Abs(a.SChance-.001*(1+(grade+1)/64d))<1e-10 &&
                    Math.Abs(a.ScoutPromotionChance-.01*(1+(grade+1)/64d))<1e-10,"scout multiplier");
                var piece=s.blocks[0];
                int anchor=piece.anchor;
                Check(Preview(s,x,3,piece,0,anchor,true).bonus[4]==0 && a.Luck==grade+1,"preview removes luck only provisionally");
                Check(Recall(a,piece) && a.Luck==0,"incomplete S board");
                Check(Manual(s,x,3,piece,0,anchor) && a.Luck==grade+1,"restore completed board");
                s.encore[3]=2;s.revision++;
                Check(a.Luck==grade+1,"luck independent of chosen completion stat");
                a.misses=99;
                Check(a.SChance==1,"preserve guaranteed scouting");
                a.misses=0;
            }
            a.puzzle.blocks[0].grade=0;
            a.puzzle.revision++;
            Check(a.Luck==1,"mixed grades use minimum");
            SeedLuckTrial(a,x);
            var trial=a.puzzle;
            Check(BoardProgress(a,x,3)==(98,100) && a.Luck==0 && Stock(trial)==4,"manual device trial");
            int finalAnchor=Origin+11*Step+6;
            foreach(var candidate in trial.blocks)
            {
                if(candidate.owner>=0)continue;
                Check(Manual(trial,x,3,candidate,0,finalAnchor) && a.Luck==candidate.grade+1,"trial candidate grade");
                Check(Recall(a,candidate) && a.Luck==0,"trial reset");
            }
            SeedLuckTrial(a,x,500);
            Check(Storage(a)==(500,1000) && BoardProgress(a,x,3)==(98,100),"large storage trial");
        }
#endif

#if UNITY_EDITOR || (ARTIST_ON_STAGE && UNITY_ANDROID)
        internal static void SeedLuckBoard(Agency a,Artist x,int grade)
        {
            Init(a);
            x.xp[0]=x.Cap(0);
            x.xp[4]=x.Cap(4);
            var s=a.puzzle;
            s.blocks.Clear();
            s.revision++;
            var map=Layout(x.id,3);
            // LP board horizontal runs can be tiled by dominoes and triominoes.
            for(int y=0;y<map.h;y++)
            {
                int end=0;
                while(end<map.w)
                {
                    int start=end;
                    if(map.weight[Origin+y*Step+start]==0){end++;continue;}
                    while(end<map.w && map.weight[Origin+y*Step+end]>0)end++;
                    for(int col=start;col<end;)
                    {
                        int count=(end-col)%2==1?3:2;
                        var block=Issue(s,grade,x.Main,count==3?2:0,(col+y)%4);
                        if(!Manual(s,x,3,block,0,Origin+y*Step+col))
                            throw new InvalidOperationException("S completion fixture placement");
                        col+=count;
                    }
                }
            }
        }

        internal static void SeedLuckTrial(Agency a,Artist x,int stockCount=4)
        {
            SeedLuckBoard(a,x,3);
            var state=a.puzzle;
            var waiting=state.blocks[state.blocks.Count-1];
            if(!Recall(a,waiting))throw new InvalidOperationException("S completion trial recall");
            for(int grade=0;grade<3;grade++)
                Issue(state,grade,waiting.session,waiting.shape,waiting.trait);
            if(stockCount<=4)return;
            state.storageUpgrades=StorageSlots.Length;
            state.autoMix=-1;
            state.supplyProgress=0;
            int additional=Math.Min(stockCount,Capacity(a))-Stock(state);
            for(int i=0;i<additional;i++)
                Issue(state,i%4,(i/7)%6,(i/4)%ShapesOf.Length,(i/3)%4);
        }
#endif
    }
}
