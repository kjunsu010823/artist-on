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
        public int supplyProgress, storageUpgrades, sMixFailures;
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
                foreach (var block in s.blocks) NormalizeBlockTrait(block);
                if (a.puzzleMail != null)
                    foreach (var mail in a.puzzleMail) NormalizeBlockTrait(mail.block);
                if (a.rewards?.pieces != null)
                    foreach (var block in a.rewards.pieces) NormalizeBlockTrait(block);
                // 기존 타이머의 경과 비율을 새 생산 단위로 옮긴다.
                if(s.timer>0 && Manager(a)>=0)
                {
                    int period=Manager(a) switch {0=>60,1=>120,2=>180,_=>Senior(a)?270:300};
                    s.supplyProgress=Math.Min(s.timer,period-1)*3600/period;
                    s.timer=0;
                }
                s.cache = new Totals[4];
                for (int i=0;i<s.encore.Length;i++) if ((uint)s.encore[i]>=4) s.encore[i]=0;
                foreach (var p in s.blocks) s.nextId = Math.Max(s.nextId, p.uid + 1);
            }
        }

        // Legacy luck pieces retain their identity, shape and placement.
        internal static int StandardTrait(PuzzleBlock block) => block.trait==4 ? block.uid&3 : block.trait;
        internal static void NormalizeBlockTrait(PuzzleBlock block) => block.trait=StandardTrait(block);

        static Artist Member(Agency a, int id)
        {
            if (a.artists != null)
                foreach (var x in a.artists) if (x.id == id) return x;
            return null;
        }
        static int Manager(Agency a) => a.staff == null || a.staff.Length == 0 ? -1 : a.staff[0];
        static int Office(Agency a) => a.rooms == null || a.rooms.Length == 0 ? 1 : Math.Max(1, a.rooms[0]);
        internal const int MaxStorageCapacity=1000;
        static int BaseStorageCapacity(Agency a,int officeLevel) =>
            Math.Min(130,50+20*a.rank+10*(Math.Max(1,officeLevel)-1));
        static readonly int[] StorageSlots={50,50,60,70,70,100,100,100,100,100,90};
        static readonly int[] StorageCosts={
            10000,100000,200000,1000000,2000000,4000000,
            10000000,20000000,40000000,80000000,120000000
        };
        static readonly int[] StorageLimits={2,5,8,11};
        static int StorageCapacityAt(Agency a,int officeLevel,int upgrades)
        {
            int slots=BaseStorageCapacity(a,officeLevel);
            for(int i=0;i<Math.Clamp(upgrades,0,StorageSlots.Length);i++)slots+=StorageSlots[i];
            return Math.Min(MaxStorageCapacity,slots);
        }
        internal static int StorageCapacity(Agency a,int officeLevel) =>
            StorageCapacityAt(a,officeLevel,a.puzzle?.storageUpgrades??0);
        static int StorageCost(Agency a) =>
            a.puzzle.storageUpgrades>=0 && a.puzzle.storageUpgrades<StorageCosts.Length && Capacity(a)<MaxStorageCapacity
                ? StorageCosts[a.puzzle.storageUpgrades] : 0;
        static int RequiredStorageRank(Agency a) =>
            Array.FindIndex(StorageLimits,limit=>a.puzzle.storageUpgrades<limit);

        static bool ExpandStorage(Agency a,int expectedStep)
        {
            int cost=StorageCost(a);
            if(cost<=0 || expectedStep!=a.puzzle.storageUpgrades || RequiredStorageRank(a)>a.rank ||
                !a.Spend(cost))return false;
            a.puzzle.storageUpgrades++;
            a.puzzle.revision++;
            return true;
        }
        static int Capacity(Agency a) => StorageCapacity(a,Office(a));
        static int Stock(PuzzleState s)
        {
            int k = 0;
            foreach (var p in s.blocks) if (p.owner < 0) k++;
            return k;
        }
        static bool Senior(Agency a) => Manager(a) == 3 && a.Max;
        internal static int HourlySupply(int grade,int workshop) =>
            grade<0 ? 0 : (60+grade*15)*(4+Math.Clamp(workshop,1,3))/5;
        static int SupplyRate(Agency a) => HourlySupply(Manager(a),a.rooms?.Length>1 ? a.rooms[1] : 1);

        static int MixChance(Agency a,int grade)
        {
            if(grade!=2 || Manager(a)!=3)return Odds[grade];
            return a.puzzle.sMixFailures>=3 ? 100 : 50;
        }

        static PuzzleBlock Issue(PuzzleState s, int g, int session, int shape, int trait)
        {
            var p = new PuzzleBlock {uid = s.nextId++, grade = g, session = session, shape = shape, trait = trait};
            s.blocks.Add(p);
            s.revision++;
            return p;
        }
        static int DrawGrade(int rank,int roll) => rank>=1 && roll>=80 ? 1 : 0;
        static PuzzleBlock Draw(Agency a, int grade)
        {
            int shape = DrawShape(a);
            int session = a.Roll(6);
            if (grade == 3 && Senior(a) && ++a.puzzle.seniorDraws % 4 != 1)
            {
                foreach (var x in a.artists)
                    if (TrySession(x,out var best)) { session = best; break; }
            }
            return Issue(a.puzzle,grade,session,shape,a.Roll(4));
        }

        static bool TrySession(Artist x, out int session)
        {
            for (int i=0; i<6; i++) if (x.Skill(i) >= 3) { session = i; return true; }
            for (int i=0; i<6; i++) if (x.Skill(i) >= RequiredSkill(3)) { session = i; return true; }
            session = 0;
            return x.Rank==3;
        }

        internal static (int count,int capacity) Storage(Agency a) =>
            (a.puzzle?.blocks==null?0:Stock(a.puzzle),Capacity(a));

        public static bool IsFull(Agency a) =>
            a?.puzzle?.blocks!=null && Stock(a.puzzle)>=Capacity(a);

        public static void Starter(Agency a,bool equip=true)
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
            if(equip)Manual(s,x,0,first,turn,Origin+row*Step+col);
            Issue(s,0,job,1,1);
            Issue(s,0,(job+1)%6,0,2);
            Issue(s,0,job,2,3);
            s.starter = true;
        }

        internal static void EquipFoundingStarter(Agency a)
        {
            Starter(a,false);
            var lead=a.Find(0);
            if(lead==null || a.Work(lead)>0)return;
            var first=a.puzzle.blocks.Find(p=>p.owner<0 && !p.locked && p.shape==0 && p.session==lead.Main);
            if(first==null || !Manual(a.puzzle,lead,0,first,0,Origin+Step+3))
                throw new InvalidOperationException("첫 외주 조각을 배치할 수 없어요.");
        }

        // Capacity limits all new supply, including offline progression.
        public static void Advance(Agency a, int seconds)
        {
            if (seconds <= 0 || Manager(a) < 0) return;
            Init(a);
            var s = a.puzzle;
            // 초마다 시간당 생산량을 더해 3,600 단위마다 한 개를 지급한다.
            const int period=3600;
            int cap=Capacity(a), stock=Stock(s);
            if (stock >= cap && s.autoMix < 0) return;
            long available = s.supplyProgress + (long)seconds*SupplyRate(a);
            while (available >= period)
            {
                available -= period;
                if (stock < cap) Draw(a,DrawGrade(Manager(a),a.Roll(100)));
                if (s.autoMix>=0) AutoCombine(a);
                int next = Stock(s);
                if (next >= cap && s.autoMix < 0) { s.supplyProgress = 0; return; }
                // Auto mixing still runs on its regular tick. If no batch freed
                // space, the same inventory cannot change on later offline ticks.
                if (next >= cap && next == stock) { available %= period; break; }
                stock = next;
            }
            s.supplyProgress = (int)available;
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
            bool upgraded=a.Roll(100)<MixChance(a,x.grade);
            if(x.grade==2 && Manager(a)==3)
                a.puzzle.sMixFailures=upgraded ? 0 : a.puzzle.sMixFailures+1;
            return Draw(a,x.grade + (upgraded ? 1 : 0));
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
