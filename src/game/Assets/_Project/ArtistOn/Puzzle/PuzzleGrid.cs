using System;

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

            internal Grid(PuzzleState s, Artist member, int r, PuzzleBlock except = null)
            {
                rank = r;
                map = Layout(member.id,r);
                foreach (var p in s.blocks) {
                    if (p.owner != member.id || p.board != r || p == except || member.Skill(p.session) < p.grade) continue;
                    if (!Fits(p,p.turn,p.anchor)) continue;
                    Stamp(p,p.turn,p.anchor);
                    minimum = Math.Min(minimum,p.grade);
                    occupied += Count(p);
                    pay += (500 << rank) * (double)Count(p) / map.cells.Length *
                        (1 + .02 * (Count(p)-2)) / (1 << Math.Max(0,rank-p.grade));
                }
            }
            internal void Score(int encore)
            {
                foreach(int i in map.cells) {
                    var p = filled[i];
                    if (p == null) continue;
                    int j = map.zone[i], w = map.weight[i];
                    bonus[j] += (p.trait == j ? 2 : 1) * w;
                    if (p.trait == 4 && w == 2) bonus[4] += .01;
                }
                multiplier = Complete ? .15 + .10*minimum : 0;
                for(int j=0;j<4;j++)
                    bonus[j] *= (rank == 0 ? 2 : 1) * (j<2 ? .04 : .02) /
                        map.max[j] * (encore == j ? 1+multiplier : 1);
            }

            internal bool Fits(PuzzleBlock p,int turn,int anchor)
            {
                foreach(int d in Shape(p,turn)) {
                    int i = anchor+d;
                    if ((uint)i >= Size || map.weight[i]==0 || filled[i]!=null) return false;
                }
                return true;
            }
            void Stamp(PuzzleBlock p,int turn,int anchor) {
                foreach(int d in Shape(p,turn)) filled[anchor+d]=p;
            }
            bool Empty(int i) => map.weight[i]!=0 && filled[i]==null;
            bool Single(int i) => Empty(i) && !Empty(i-1) && !Empty(i+1) && !Empty(i-Step) && !Empty(i+Step);

            // Consider only the perimeter of the candidate. Completing a board wins;
            // otherwise never create a single isolated cell during automatic placement.
            internal int Value(PuzzleBlock p,int t,int anchor)
            {
                if (!Fits(p,t,anchor)) return -1;
                if (Count(p) + occupied == map.cells.Length) return 100000 + p.grade;
                Stamp(p,t,anchor);
                int points = 100 * Count(p) + 12*p.grade;
                foreach(int d in Shape(p,t)) {
                    int i = anchor+d;
                    if (map.zone[i]==p.trait) points += 5*map.weight[i];
                    if (p.trait==4 && map.weight[i]==2) points += 10;
                    foreach(int offset in Neighbors) {
                        if (Single(i+offset)) points -= 1000;
                        if (!Empty(i+offset)) points++;
                    }
                }
                foreach(int d in Shape(p,t)) filled[anchor+d]=null;
                return points;
            }
        }

        static void Put(PuzzleState s,Artist x,int r,PuzzleBlock p,int t,int anchor)
        {
            p.owner=x.id; p.board=r; p.anchor=anchor; p.turn=t;
            s.revision++;
        }
        static bool Manual(PuzzleState s,Artist x,int r,PuzzleBlock p,int t,int anchor)
        {
            if (r<0 || r>x.Rank || p.locked || p.grade>x.Skill(p.session) ||
                (p.owner>=0 && (p.owner!=x.id || p.board!=r)) || !s.blocks.Contains(p)) return false;
            if (!new Grid(s,x,r,p).Fits(p,t,anchor)) return false;
            Put(s,x,r,p,t,anchor);
            return true;
        }
        static bool Best(PuzzleState s,Artist x,int r,PuzzleBlock p)
        {
            if (p.owner>=0 || p.locked || x.Skill(p.session)<p.grade) return false;
            var grid = new Grid(s,x,r);
            if (Count(p)>grid.map.cells.Length-grid.occupied) return false;
            int best = -1, turn=0, anchor=0;
            for (int t=0;t<8;t++)
            foreach (int i in grid.map.cells)
            {
                int value = grid.Value(p,t,i);
                if (value<=best) continue;
                best=value; turn=t; anchor=i;
            }
            if (best<0) return false;
            Put(s,x,r,p,turn,anchor);
            return true;
        }
        static void Distribute(Agency a, Artist preferred, PuzzleBlock p)
        {
            if (AutoOne(a.puzzle,preferred,p)) return;
            foreach (var other in a.artists)
                if (other!=preferred && AutoOne(a.puzzle,other,p)) return;
        }
        static bool AutoOne(PuzzleState s, Artist x, PuzzleBlock p)
        {
            if (p.locked || x.Skill(p.session)<p.grade) return false;
            int rank=x.Rank;
            for (int r=0;r<=rank;r++) if (Best(s,x,r,p)) return true;
            return false;
        }

        static int AutoBoard(PuzzleState s, Artist x, int r)
        {
            // Evaluate each eligible offer once. A full shared inventory should not
            // trigger a fresh search over all one hundred pieces after every move.
            var bag = s.blocks.FindAll(p=>p.owner<0 && !p.locked && x.Skill(p.session)>=p.grade);
            bag.Sort((a,b)=>{
                int grade=b.grade.CompareTo(a.grade);
                if (grade!=0) return grade;
                int size=Count(b).CompareTo(Count(a));
                return size!=0 ? size : a.uid.CompareTo(b.uid);
            });
            int n=0;
            foreach(var p in bag) if (Best(s,x,r,p)) n++;
            return n;
        }

        /// <summary>Failure is reported to editor and CI callers through exceptions.</summary>
        public static void Smoke()
        {
            void Check(bool ok,string error) { if (!ok) throw new InvalidOperationException("Puzzle: "+error); }
            for(int i=0; i<Maps.Length; i++) {
                int rank = i/4;
                var map=Maps[i];
                Check(map.cells.Length==new[]{25,40,64,100}[rank],"area");
                int max=0;
                foreach(int w in map.max) { Check(w>0,"zone"); max+=w; }
                Check(max==2*(map.cells.Length+4),"stars");
            }
            for (int i=0;i<20;i++)
            for (int t=0;t<8;t++) {
                Check(Mirror(Mirror(t))==t && Rotate(Rotate(Rotate(Rotate(t))))==t,"transform");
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
            var first=s.blocks[0];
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
            Check(Stock(s)==Capacity(a)+1,"offline");
            var old=a.money;
            Check(Sell(a,s.blocks[1]) && a.money>old,"sell");
            s.blocks.Clear(); s.revision++;
            // A 5 x 5 starter board tiled by 5 straight pentominoes.
            for (int y=0; y<5; y++) {
                var p = Issue(s,0,0,9,0);
                Check(Manual(s,x,0,p,0,Origin+y*Step),"complete");
            }
            Check(Math.Abs(Bonus(a,x,0)-.092)<1e-8,"encore");
            Check(Recall(a,s.blocks[4]) && Bonus(a,x,0)<.09,"encore removal");
            var premium=Issue(s,3,1,9,0);
            Check(!Manual(s,x,0,premium,0,Origin+4*Step),"session requirement");
            x.xp[1]=51562;
            Check(Manual(s,x,0,premium,0,Origin+4*Step),"professional");
            Check(Math.Abs(Bonus(a,x,0)-.092)<1e-8,"minimum grade");
            foreach(var p in s.blocks) if (p.owner>=0) {p.session=1;p.grade=3;}
            s.revision++;
            Check(Math.Abs(Bonus(a,x,0)-.116)<1e-8,"S encore");
            s.encore[0]=1; s.revision++;
            Check(Math.Abs(Bonus(a,x,0)-.08)<1e-8 && Math.Abs(Bonus(a,x,1)-.058)<1e-8,"encore switch");
            a.rank=a.staff[0]=3; a.rooms=new[] {3,3,3,3,3};
            Check(Interval(a)==270,"senior supply");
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
        }
    }
}
