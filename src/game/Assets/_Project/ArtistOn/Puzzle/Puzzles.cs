using System;
using System.Collections.Generic;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class PuzzleBlock
    {
        public int uid, grade, session, shape, trait, owner = -1, board, turn, anchor;
        public bool locked, heldForLayout;
    }

    [Serializable]
    public class PuzzleState
    {
        public List<PuzzleBlock> blocks = new List<PuzzleBlock>();
        public int nextId = 1, timer, seniorDraws;
        public bool starter;
        public int autoMix = -1;
        // One bit per stable shape id. A mirrored piece has its own id.
        public int autoExcluded;
        public int[] encore = new int[16];
        [NonSerialized] internal int revision;
        [NonSerialized] internal Puzzles.Totals[] cache;
    }

    public static partial class Puzzles
    {
        static readonly string[] Grades = { "C","B","A","S" };
        static readonly string[] Sessions = { "보컬","피아노","스트링","드럼","신스패드","베이스" };
        static readonly string[] Skills = { "입문","실무","숙련","전문" };
        static readonly string[] Effects = { "보수","경험치","훈련비","발매량","운" };
        static readonly int[] Odds = {75,50,20,0};

        public static void Init(Agency a)
        {
            if (a.puzzle == null) a.puzzle = new PuzzleState();
            var s = a.puzzle;
            if (s.blocks == null) s.blocks = new List<PuzzleBlock>();
            if (s.encore == null || s.encore.Length != 16) Array.Resize(ref s.encore, 16);
            if (s.cache == null) {
                MigrateShapes(s);
                s.cache = new Totals[4];
                for (int i=0;i<s.encore.Length;i++) if ((uint)s.encore[i]>=4) s.encore[i]=0;
                foreach (var p in s.blocks) s.nextId = Math.Max(s.nextId, p.uid + 1);
            }
        }

        static Artist Member(Agency a, int id)
        {
            if (a.artists != null)
                foreach (var x in a.artists) if (x.id == id) return x;
            return null;
        }
        static int Manager(Agency a) => a.staff == null || a.staff.Length == 0 ? -1 : a.staff[0];
        static int Office(Agency a) => a.rooms == null || a.rooms.Length == 0 ? 1 : Math.Max(1, a.rooms[0]);
        internal static int StorageCapacity(Agency a,int officeLevel) =>
            Math.Min(130, 50 + 20 * a.rank + 10 * (officeLevel - 1));
        static int Capacity(Agency a) => StorageCapacity(a,Office(a));
        static int Stock(PuzzleState s)
        {
            int k = 0;
            foreach (var p in s.blocks) if (p.owner < 0) k++;
            return k;
        }
        static bool Senior(Agency a) => Manager(a) == 3 && a.Max;
        static int Interval(Agency a)=>SupplyInterval(Manager(a),Senior(a));
        internal static int SupplyInterval(int grade,bool senior)
        {
            switch (grade) {
                case 0: return 60;
                case 1: return 120;
                case 2: return 180;
                default: return senior ? 270 : 300;
            }
        }

        static PuzzleBlock Issue(PuzzleState s, int g, int session, int shape, int trait)
        {
            var p = new PuzzleBlock {uid = s.nextId++, grade = g, session = session, shape = shape, trait = trait};
            s.blocks.Add(p);
            s.revision++;
            return p;
        }
        static int DrawGrade(int rank, int roll)
        {
            switch(rank) {
                case 3: return roll < 10 ? 0 : roll < 35 ? 1 : roll < 80 ? 2 : 3;
                case 2: return roll < 25 ? 0 : roll < 70 ? 1 : 2;
                case 1: return roll < 60 ? 0 : 1;
                default: return 0;
            }
        }
        static PuzzleBlock Draw(Agency a, int grade)
        {
            int shape = DrawShape(a);
            int session = a.Roll(6);
            if (grade == 3 && Senior(a) && ++a.puzzle.seniorDraws % 4 != 1)
            {
                foreach (var x in a.artists)
                    if (TrySession(x,out var best)) { session = best; break; }
            }
            return Issue(a.puzzle,grade,session,shape,a.Roll(5));
        }

        static bool TrySession(Artist x, out int session)
        {
            for (int i=0; i<6; i++) if (x.Skill(i) >= 3) { session = i; return true; }
            session = 0;
            return false;
        }

        internal static (int count,int capacity) Storage(Agency a) =>
            (a.puzzle?.blocks==null?0:Stock(a.puzzle),Capacity(a));

        public static bool IsFull(Agency a) =>
            a?.puzzle?.blocks!=null && Stock(a.puzzle)>=Capacity(a);

        public static void Starter(Agency a)
        {
            Init(a);
            if (a.puzzle.starter || a.artists == null || a.artists.Count == 0) return;
            var s = a.puzzle;
            var x = a.artists[0];
            int job = x.Main;
            for (int i=0; i<6; i++) if (x.Skill(i)>x.Skill(job)) job=i;
            var first = Issue(s,0,job,0,0);
            // Starter contracts ship equipped in a fixed slot. Later offers never alter a board.
            var (col,row,turn) = x.id switch { 0=>(3,1,0), 3=>(6,2,1), _=>(5,1,1) };
            Manual(s,x,0,first,turn,Origin+row*Step+col);
            Issue(s,0,job,1,1);
            Issue(s,0,(job+1)%6,0,2);
            Issue(s,0,job,2,3);
            s.starter = true;
        }

        // Capacity gates new offers only. Returning pieces can put the bag over
        // its limit; never discard them or queue missed draws while it is full.
        public static void Advance(Agency a, int seconds)
        {
            if (seconds <= 0 || Manager(a) < 0) return;
            Init(a);
            var s = a.puzzle;
            int period = Interval(a), cap = Capacity(a), stock = Stock(s);
            if (stock >= cap && s.autoMix < 0) return;
            long available = (long)s.timer + seconds;
            while (available >= period)
            {
                available -= period;
                if (stock < cap) Draw(a,DrawGrade(Manager(a),a.Roll(100)));
                if (s.autoMix>=0) AutoCombine(a);
                int next = Stock(s);
                if (next >= cap && s.autoMix < 0) { s.timer = 0; return; }
                // Auto mixing still runs on its regular tick. If no batch freed
                // space, the same inventory cannot change on later offline ticks.
                if (next >= cap && next == stock) { available %= period; break; }
                stock = next;
            }
            s.timer = (int)available;
        }

        static bool Material(PuzzleBlock p, int grade) => p != null && p.owner < 0 && !p.locked && p.grade == grade;
        static PuzzleBlock[] Ingredients(PuzzleState s, int grade, PuzzleBlock chosen)
        {
            PuzzleBlock first = chosen, second = null;
            if (first != null && (!Material(first,grade) || !s.blocks.Contains(first))) return null;
            foreach(var p in s.blocks) {
                if (!Material(p,grade) || p == first) continue;
                if (first == null) first=p;
                else if (second == null) second=p;
                else return new [] {first,second,p};
            }
            return null;
        }
        static PuzzleBlock Combine(Agency a, int grade, PuzzleBlock chosen, PuzzleBlock[] picked = null)
        {
            if (grade<0 || grade>3 || Manager(a) < grade || (grade == 3 && chosen == null)) return null;
            var parts = picked ?? Ingredients(a.puzzle,grade,chosen);
            if (parts == null || parts.Length != 3) return null;
            if (picked != null)
                for (int i=0; i<3; i++)
                    if (!Material(parts[i],grade) || !a.puzzle.blocks.Contains(parts[i]) ||
                        Array.IndexOf(parts,parts[i]) != i) return null;
            return ConsumeThree(a,parts[0],parts[1],parts[2]);
        }

        static PuzzleBlock ConsumeThree(Agency a,PuzzleBlock x,PuzzleBlock y,PuzzleBlock z)
        {
            var bag=a.puzzle.blocks;
            bag.Remove(x); bag.Remove(y); bag.Remove(z);
            return Draw(a,x.grade + (a.Roll(100) < Odds[x.grade] ? 1 : 0));
        }
        static long Price(PuzzleBlock p) => (long)Count(p) * (100L << (p.grade*2));
        static bool Sell(Agency a, PuzzleBlock p)
        {
            if (p == null || p.locked || p.owner >= 0 || !a.puzzle.blocks.Remove(p)) return false;
            a.money += Price(p);
            a.earned += Price(p);
            a.puzzle.revision++;
            return true;
        }
        static bool Recall(Agency a, PuzzleBlock p)
        {
            if (p == null || p.locked || p.owner < 0 || !a.puzzle.blocks.Contains(p)) return false;
            p.owner = -1;
            p.heldForLayout = true;
            a.puzzle.revision++;
            return true;
        }

        internal sealed class Totals
        {
            internal int version, rank, qualifications;
            internal double pay;
            internal readonly double[] bonus = new double[5];
            internal readonly Grid[] boards = new Grid[4];
        }

        static Totals Stats(Agency a, Artist x)
        {
            Init(a);
            var s = a.puzzle;
            int skills = 0;
            for (int i=0; i<6; i++) skills = skills*4 + x.Skill(i);
            var result = s.cache[x.id];
            int rank = x.Rank;
            if (result != null && result.version == s.revision && result.rank == rank &&
                result.qualifications == skills) return result;
            result = s.cache[x.id] = new Totals {version=s.revision,rank=rank,qualifications=skills};
            for (int i=0;i<=rank;i++)
            {
                var board = result.boards[i] = new Grid(s,x,i);
                board.Score(s.encore[x.id*4+i]);
                result.pay += board.pay;
                for (int j=0;j<5;j++) result.bonus[j] += board.bonus[j];
            }
            if (result.pay>0) result.pay += 500;
            result.bonus[4] = Math.Min(.04,result.bonus[4]);
            return result;
        }

        public static double Base(Agency a, Artist x) => Stats(a,x).pay;
        public static double Bonus(Agency a, Artist x, int index) => Stats(a,x).bonus[index];

        internal static (int filled,int cells) BoardProgress(Agency a,Artist x,int grade)
        {
            if (x==null || grade<0 || grade>x.Rank) return (0,0);
            var board=Stats(a,x).boards[grade];
            return (board.occupied,board.map.cells.Length);
        }

        public static (int filled,int cells) Progress(Agency a,Artist x)
        {
            if (a == null || x == null || Member(a,x.id) == null) return (0,0);
            var stats=Stats(a,x);
            int filled=0, cells=0;
            foreach (var board in stats.boards)
                if (board != null) { filled+=board.occupied; cells+=board.map.cells.Length; }
            return (filled,cells);
        }
    }
}
