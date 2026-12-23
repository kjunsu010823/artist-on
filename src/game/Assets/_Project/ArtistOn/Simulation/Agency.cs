using System;
using System.Collections.Generic;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    [Serializable]
    public sealed class Artist
    {
        public int id, potential, job, session, energy = 120, rest, progress, ticks;
        public int pendingPotential;
        public string name;
        public bool intensive, follow = true;
        // Absent (false) on existing format-1 saves. Consumed at the next settlement.
        public bool joinNextRecording;
        public int halfEnergy; // Half a point carried between level 1 recovery seconds.
        public double[] xp = new double[6];
        public int Room => rest > 0 ? 4 : job;
        public int Main => id == 2 ? 3 : id == 3 ? 2 : id;
        public int Score
        {
            get
            {
                double total=0;
                foreach(double part in xp)total+=part;
                return (int)total+(int)(Math.Min(480,xp[Main])/4);
            }
        }
        // Scores are authoritative, including legacy saves. Debut starts at 150 points.
        internal static readonly int[] SessionSteps={0,120,1040,51562};
        internal const int SessionMaxXp=56562;
        static readonly int[] LevelStarts=BuildLevels(150,Agency.Milestones,65000);
        static readonly int[] SessionLevels=BuildLevels(0,SessionSteps,SessionMaxXp);
        static int[] BuildLevels(int initial,int[] grades,int maximum)
        {
            var points=new int[101];
            void Span(int start,int end,int low,int high,bool ramp=false)
            {
                for(int level=start+1;level<=end;level++)
                {
                    double t=(level-start)/(double)(end-start);
                    points[level]=low+(int)Math.Floor((high-low)*(ramp?t*t:t));
                }
            }
            points[1]=initial;
            Span(1,21,initial,grades[1]);
            Span(21,61,grades[1],grades[2]);
            Span(61,91,grades[2],grades[3],true);
            Span(91,100,grades[3],maximum);
            return points;
        }
        internal static int LevelAt(int score) => LevelAt(LevelStarts,score);
        static int LevelAt(int[] starts,int score)
        {
            int index=Array.BinarySearch(starts,1,100,score);
            return index>=0?index:Math.Max(1,~index-1);
        }
        internal static float LevelFill(int score,int level)
        {
            if(level>=100)return 1;
            int from=level==1?150:LevelStarts[level];
            return Math.Max(0,score-from)/(float)(LevelStarts[level+1]-from);
        }
        public int Level=>LevelAt(Score);
        public int Rank
        {
            get
            {
                int score=Score;
                for(int i=Agency.Milestones.Length-1;i>0;--i)
                    if(score>=Agency.Milestones[i])return i;
                return 0;
            }
        }
        public int SessionLevel(int s) => LevelAt(SessionLevels,(int)xp[s]);
        public int Skill(int s) => xp[s]>=SessionSteps[3]?3:xp[s]>=SessionSteps[2]?2:xp[s]>=SessionSteps[1]?1:0;
        // A re-contract can only open additional caps. Sessions stay in the same order.
        static readonly int[][] Order = {
            new[]{0,4,1,2,3,5}, new[]{1,4,0,5,3,2}, new[]{3,0,5,2,1,4}, new[]{2,5,4,0,1,3}
        };
        public int Cap(int s)
        {
            int n = Array.IndexOf(Order[id],s);
            if (n < potential) return SessionMaxXp;
            if (potential == 3) return 13162;
            if (n == 0) return SessionSteps[3]-1;
            return n <= potential + 1 ? 13162 : SessionSteps[2]-1;
        }
        public bool SelectNext()
        {
            foreach (int i in Order[id])
                if (xp[i] < Cap(i)) {session = i; return true;}
            return false;
        }
    }

    [Serializable]
    public sealed partial class Agency
    {
        public const string Grades = "CBAS";
        // 종합 점수는 모든 세션의 경험치와 주력 보너스를 합산한다.
        internal static readonly int[] Milestones = {0,460,1160,55000};
        // 세션 Lv.21까지 10분, Lv.61까지 누적 60분, Lv.91까지 추가 1,000분 (휴식 포함).
        static readonly double[] BaseLessonXp = {6,10,27.221,27.221};
        internal const int CurrentGrowthCurveVersion = 2;
        public static readonly string[] Names = {"윤하람","세이지","플럼","네이비"};
        public static readonly string[] Sessions = {"보컬","피아노","스트링","드럼","신스패드","베이스"};
        public static readonly string[] Skills = {"입문","실무","숙련","전문"};
        public static readonly string[] Rooms = {"기획실","작업실","연습실","녹음실","휴게실"};
        public static readonly string[] Staff = {"매니저","스카우터","트레이너","프로듀서"};
        internal const string DefaultTitle="아티스트 온";
        public string title=DefaultTitle;
        public bool titleConfirmed;
        internal bool HasConfirmedTitle=>titleConfirmed ||
            (!string.IsNullOrWhiteSpace(title) && title!=DefaultTitle);

        internal static string ValidTitle(string value)
        {
            string name=value?.Trim();
            return name!=null && name.Length>=2 && name.Length<=12?name:null;
        }

        // Older saves may contain only the placeholder. Accept an authenticated name once.
        internal bool RecoverInitialTitle(string value)
        {
            string name=ValidTitle(value);
            if(HasConfirmedTitle || name==null)return false;
            title=name;
            titleConfirmed=true;
            return true;
        }
        public long money = 150000, clock, revision, earned, spent, debt, principal;
        public int format = 1, rank, seed = 20261219, idleDelay = 180, lesson, studioTicks;
        public int growthCurveVersion;
        public bool guided = true, noSleep;
        public int[] staff = {-1,-1,-1,-1}, rooms = {1,0,0,0,0};
        public List<Artist> artists = new();
        public long published, contracts;
        public double payrollRemainder, interestRemainder;
        public bool Max => rank==3 && rooms.All(x=>x==3);
        public bool Intensive => Max && staff[2]==3;
        public bool Automated => staff[0]>=0;
        public long LoanLimit => new long[]{150000,1000000,10000000,100000000}[rank];
        public int Roll(int max)
        {
            if (max<1) throw new ArgumentOutOfRangeException(nameof(max));
            uint x = (uint)seed;
            if (x==0) x=1967221;
            x ^= x<<13; x ^= x>>17; x ^= x<<5; seed=unchecked((int)x);
            return (int)((x*(ulong)max)>>32);
        }

        partial void Supply(int seconds);
        partial void Effect(Artist a, int key, ref double value);
        partial void FirstBlocks();
        public double Bonus(Artist a,int key)
        {
            double v = 0;
            Effect(a,key,ref v);
            return v;
        }
        public bool Spend(long amount)
        {
            if(amount<0 || amount>money || (amount>0 && Touring)) return false;
            spent+=amount; money-=amount; return true;
        }
        void Give(long amount) { money+=amount; earned+=amount; }
        public bool Loan()
        {
            if(Touring || principal>0 || debt>0) return false;
            principal=debt=LoanLimit;money+=principal;return true;
        }
        public long Repay()
        {
            if(Touring)return 0;
            long pay=Math.Min(debt,money);
            debt-=pay; money-=pay; principal=Math.Min(debt,principal);
            if(debt==0) interestRemainder=0;
            return pay;
        }
        public long DailyBill=>Touring?0:DailyPay()+Rent[rank]+DailyUpkeep();
        static readonly long[] Salary = {30000,450000,5000000,50000000};
        static readonly long[] Rent = {45000,500000,5000000,50000000};
        static readonly long[] Maintenance = {5000,50000,500000,5000000};
        static readonly long[] Tuition = {400,4000,40000,400000};
        static readonly int[] SessionPay = {15,18,21,25};
        internal static readonly int[] PartPoints = {15,18,21,25};
        internal static readonly int[][] Parts = { new[] {0,1,2,3}, new[] {0,4,5,3} };
        public static long StaffCost(int from) => from switch {-1=>100000,0=>200000,1=>2000000,2=>20000000,_=>0};
        internal long StaffPrice(int id)=>id==0 && staff[id]<0 ? 0 : StaffCost(staff[id]);
        internal int StaffRankNeeded(int id)=>staff[id]<0 && id!=0 ? 1 : staff[id]+1;
        // 정산과 직원 상세 화면은 같은 추가 효과 수치를 사용하며 등급별 효과는 중첩하지 않는다.
        internal static double ManagerBonus(int grade)=>.04*Math.Max(0,grade);
        internal static double TrainerBonus(int grade)=>.05*Math.Max(0,grade);
        internal static int ProducerPercent(int grade)=>Math.Max(0,grade)*3;
        public long RoomCost(int i)
        {
            if(rooms[i]==0) return 0; // first room of each kind is the onboarding grant
            if(rooms[i]==1) return new long[]{800000,900000,1000000,1300000,1000000}[i];
            return rooms[i]==2 ? new long[]{3200000000L,3600000000L,4000000000L,5200000000L,4000000000L}[i] : 0;
        }
        public string ImproveRoom(int i)
        {
            int level=rooms[i];
            if(level>=3)return "최고 시설이에요.";
            if(level>0 && rank < (level==1?1:3))return level==1?"기획사 B부터 개선할 수 있어요.":"기획사 S부터 개선할 수 있어요.";
            if(!Spend(RoomCost(i)))return "개선비가 부족해요.";
            rooms[i]++;
            return "";
        }
        public string Hire(int i)
        {
            if(Founding)
            {
                if((uint)i>=staff.Length || i!=FoundingHire || staff[i]>=0)return "창립 계약 순서를 확인해 주세요.";
                staff[i]=0;
                return "";
            }
            if(artists.Count==0)return "첫 아티스트를 먼저 선택해 주세요.";
            if(staff[i]>=rank)return "기획사를 먼저 승급해 주세요.";
            if(rank<StaffRankNeeded(i))return "기획사 B부터 채용할 수 있어요.";
            if(!Spend(StaffPrice(i)))return "채용 또는 승급 비용이 부족해요.";
            staff[i]++;return "";
        }
        public long Permit => new long[]{120000,13000000,300000000,0}[rank];
        public string Promote()
        {
            if(rank==3)return "최고 랭크예요.";
            if(rooms.Any(v=>v<1) || !Automated) return "시설 다섯 곳과 매니저가 필요해요.";
            if(!artists.Any(x=>x.Rank>rank))return $"종합 {Grades[rank+1]} 아티스트가 필요해요.";
            if(rank>0 && artists.Count<4)return "네 명을 모두 영입해 주세요.";
            if(!Spend(Permit))return "승급 비용이 부족해요.";
            rank++; return "";
        }
        internal bool RegularRecordingActive=>!Producing && artists.Exists(member=>member.Room==3);

        public bool BookRecording(Artist member)
        {
            if(!RegularRecordingActive || member.job==3 || member.rest>0 || member.energy<=0 ||
               member.joinNextRecording || !artists.Contains(member))return false;
            member.joinNextRecording=true;
            return true;
        }
        void ResetRecording()
        {
            studioTicks=0;
            foreach(var member in artists)member.joinNextRecording=false;
        }
        public bool Assign(Artist a,int job)
        {
            if(Held(a) || (Producing && job==3) || job<0||job>4||(job>0 && rooms[job]==0))return false;
            if(job==3 && a.Room==3)return true;
            if(a.rest>0 && job>0 && job<4 && a.energy<=0)return false;
            if(job==4)
            {
                if(a.energy>=120||a.rest>0)return false;
                if(a.Room==3)ResetRecording();
                Rest(a);
                return true;
            }
            if(job==2 && a.xp[a.session]>=a.Cap(a.session) && !a.SelectNext()) return false;
            if(a.Room==3 || job==3)ResetRecording();
            a.rest=0; // Keep any half point already earned before a manual move.
            a.joinNextRecording=false;
            a.job=job;a.ticks=0;return true;
        }
        void Rest(Artist a)
        {
            if(a.rest>0)return;
            recoveryClock=Math.Max(clock,recoveryClock);
            UpdateRestTicks(a);
            a.joinNextRecording=false;
            if(a.job==3 && studioTicks>0)ResetRecording();
            if(!Automated) a.job=0;
        }
        public long Work(Artist a) => WorkRate(Bonus(a,5),Bonus(a,0));
        internal long WorkRate(double rate,double bonus) =>
            (long)(rate*(1L<<(rank*2))*(1+bonus+.1*(rooms[1]-1)+ManagerBonus(staff[0]))*(1+.1*rank)*(100+CatalogPercent)/100d);
        public long LessonCost(Artist a) => Touring ? 0 : (long)Math.Ceiling(Tuition[a.Rank]*.5*(1-Bonus(a,2))*(Intensive&&a.intensive?2:1));
        public double LessonXp(Artist a) => LessonXp(a,a.session);
        public double LessonXp(Artist a,int session) => BaseLessonXp[a.Skill(session)]*(1+Bonus(a,1)+.1*Math.Max(0,rooms[2]-1)+TrainerBonus(staff[2]))*(Intensive&&a.intensive?2:1);
        public int Cycle => rooms[3]>=3 ? 10 : rooms[3]==2 ? 15 : 20;
        long Cut(Artist a) => 1000L*(1L<<(rank*2))*(1L<<a.Rank)/8;
        static double RecordingFee(double cuts,int count) =>
            cuts/count*(count==1?100:count==2?180:count==3?250:320);

        // Keep empty parts in place. A soloist in slot 3 still plays drums.
        public long RecordCost(int[] ids)
        {
            if(ids==null || ids.Length<1 || ids.Length>4)return 0;
            long sum=0;
            int count=0;
            for(int slot=0;slot<ids.Length;slot++)
            {
                int id=ids[slot];
                if(id==-1)continue;
                if(id<0 || Array.IndexOf(ids,id,0,slot)>=0)return 0;
                var member=Find(id);
                if(member==null)return 0;
                sum+=Cut(member);
                count++;
            }
            return count==0 ? 0 : (long)RecordingFee(sum,count);
        }
        // 정기 녹음의 수익은 각 멤버의 최고 숙련도에 따라 결정된다.
        // 같은 등급이면 주 세션을 우선해 배치 화면의 표기를 안정적으로 유지한다.
        internal static int RegularRecordingPart(Artist member)
        {
            int best=Math.Clamp(member.Main,0,Sessions.Length-1);
            for(int session=0;session<Sessions.Length;session++)
                if(member.Skill(session)>member.Skill(best))best=session;
            return best;
        }

        long Margin(List<Artist> team,int[] lineup=null)
        {
            bool formal=lineup!=null;
            double gross=0,baseSum=0;
            foreach(var a in team)
            {
                int session=formal?Parts[music.genre][Array.IndexOf(lineup,a.id)]:RegularRecordingPart(a);
                int part=a.Skill(session);
                baseSum+=Cut(a);
                gross+=10*SessionPay[part]*Cut(a)*(1+Bonus(a,3)+ProducerPercent(staff[3])/100d);
            }
            double fee=RecordingFee(baseSum,team.Count);
            double volume=formal?1:StudioScale;
            return (long)((gross-fee)*volume*(1+rank*.1));
        }
        public long EstimateReleaseProfit(int[] ids)
        {
            return QuoteRelease(ids,clock).profit;
        }
        public bool Release(int[] ids,out long profit,out string reason)
        {
            if(Producing){profit=0;reason="정식 제작이 진행 중이에요.";return false;}
            return ReleaseAt(ids,clock,out profit,out reason,out _);
        }

        bool SettleRelease(int[] ids,bool sponsored,out long profit,out string reason)
        {
            profit=0;reason="";
            if(rooms[3]==0){reason="녹음실을 먼저 지어 주세요.";return false;}
            long fee=RecordCost(ids);
            if(fee==0){reason="서로 다른 멤버를 1~4명 배정해 주세요.";return false;}
            var team=artists.FindAll(x=>Array.IndexOf(ids,x.id)>=0);
            if(team.Any(x=>x.energy<20||x.rest>0)){reason="참여 멤버는 휴식을 마치고 체력 20 이상이 필요해요.";return false;}
            if(!sponsored && !Spend(fee)){reason="제작비가 부족해요.";return false;}
            profit=ReleaseNet(team,ids,out long extra,sponsored);
            LastDuetBonus=extra;
            // The first production fee is paid directly by the grant. Never reimburse it as income.
            Give(sponsored ? profit : fee+profit);published++;
            int participants=0;
            foreach(var member in team)participants|=1<<member.id;
            if(team.Count==2)
            {
                Invite(ids,Duet(ids,out _,out _),fee);
                Together(participants,6);
            }
            else if(team.Count==4 && !sponsored)InviteBand(ids,fee);
            OfferMoment(participants);
            if(team.Any(x=>x.job==3))ResetRecording();
            foreach(var a in team){a.energy-=20;if(a.energy==0)Rest(a);}
            return true;
        }
        [NonSerialized] List<Artist> group;
        public int Advance(long now) => Advance(now,null);
        int Advance(long now, RewardLedger report, TickGains live=null)
        {
            restCompleted=false;
            if(clock==0){clock=recoveryClock=now;return 0;}
            if(now<=Math.Max(clock,recoveryClock))return 0;
            if(Touring){clock=recoveryClock=now;return 0;}
            int steps=(int)Math.Min(2880L*30,(now-clock)/30);
            int partial=(int)((now-clock)%30);
            int consumed=(int)Math.Clamp(recoveryClock-clock,0L,29L);
            if(steps>0 && artists.Count>0)
            {
                int first=puzzle?.nextId??1;
                if(report!=null && report.firstBlockId==0)report.firstBlockId=first;
                report?.Stock(puzzle,-1);
                for(int i=0;i<steps;i++) Tick(report,i==0 ? 30-consumed : 30,live:live,at:clock+30L*(i+1));
                report?.Stock(puzzle,1);
                report?.RecordPieces(puzzle,first);
            }
            int remaining=partial-(steps==0 ? consumed : 0);
            if(remaining>0)
                foreach(var member in artists)if(member.rest>0)Recover(member,remaining);
            clock=now-partial;
            recoveryClock=now;
            return steps;
        }
        string Tick(RewardLedger report,int restSeconds,bool forecast=false,TickGains live=null,long at=0)
        {
            // Inventory drops do not change the equipped puzzle or the cash flow.
            if(!forecast)Supply(30);
            string missedPayment=null;
            group??=new List<Artist>(4);
            group.Clear();
            int learners=0,workers=0;
            foreach(var a in artists)
            {
                if(a.rest>0 && Recover(a,restSeconds))continue;
                if(a.job==0)continue;
                if(a.energy<=0){Rest(a);continue;}
                if(a.job==3){group.Add(a);continue;}
                if(a.job==1)
                {
                    long rate=Work(a);
                    if(rate<=0){a.job=0;continue;}
                    long payment=(rate+(a.ticks%2))/2;
                    Give(payment);
                    workers|=1<<a.id;
                    if(report!=null){report.work+=payment;report.workByArtist[a.id]+=payment;}
                    if(live!=null)live.work[a.id]+=payment;
                    // Five half-minute ticks consume four points of stamina.
                    a.progress+=4;
                }
                if(a.job==2)
                {
                    if(a.xp[a.session]>=a.Cap(a.session)&&(!a.follow||!a.SelectNext())){a.job=0;continue;}
                    long cost=LessonCost(a);
                    if(!Spend(cost)){missedPayment??="연습비";a.job=0;continue;}
                    double before=a.xp[a.session];
                    if(live!=null && live.xp[a.id]==0)live.startScore[a.id]=a.Score;
                    if(report!=null && report.xp[a.id]==0)report.startLevel[a.id]=a.Level;
                    a.xp[a.session]=Math.Min(a.Cap(a.session),before+LessonXp(a));
                    if(live!=null)live.xp[a.id]+=a.xp[a.session]-before;
                    if(report!=null)
                    {
                        report.tuition+=cost;
                        report.xp[a.id]+=a.xp[a.session]-before;
                    }
                    learners |= 1<<a.id;
                    a.progress+=6;
                }
                a.energy=Math.Max(0,a.energy-a.progress/5);
                a.progress%=5;
                if(++a.ticks>=10&&!Automated)a.job=0;
                if(a.energy==0)Rest(a);
            }
            Together(learners,1);
            MomentTick(learners|workers);
            if(Producing)ProductionTick(at,report,live);
            else if(group.Count>0 && ++studioTicks>=Cycle)
            {
                studioTicks=0;
                long fee=StudioCost(group);
                if(Spend(fee))
                {
                    long gross=fee+Margin(group);
                    if(live!=null)live.recorded=true;
                    Give(gross); contracts++;
                    int band=0;
                    foreach(var artist in group) band |= 1<<artist.id;
                    Together(band,6);
                    OfferMoment(band);
                    if(report!=null)
                    {
                        report.studio+=gross;
                        report.production+=fee;
                        report.recordings++;
                        // 공동 녹음의 기여 표시는 실제 참여자에게만 균등 배분한다. 잔액은 이미 한 번 지급됐다.
                        for(int i=0;i<group.Count;i++)
                            report.studioByArtist[group[i].id]+=gross/group.Count+(i<gross%group.Count?1:0);
                    }
                    foreach(var a in group)
                    {
                        a.energy=Math.Max(0,a.energy-Cycle);
                        if(!Automated)a.job=0;
                        if(a.energy==0)Rest(a);
                    }
                }
                else
                {
                    missedPayment??="녹음 제작비";
                    foreach(var a in group)a.job=0;
                    ResetRecording();
                }
                // Settle the existing team's fee, payout and stamina first. The
                // booked members only take part from the next tick, also offline.
                foreach(var member in artists)
                {
                    if(!member.joinNextRecording)continue;
                    member.joinNextRecording=false;
                    if(member.rest>0 || member.energy<=0)continue;
                    member.job=3;
                    member.ticks=0;
                }
            }
            // No bankruptcy loop while the studio is empty. No late charges or forced debt.
            if(ChargesOperatingCosts)
            {
                payrollRemainder+=DailyBill/2880d;
                if(PayrollSupported && --founderPayTicks==0)
                    payrollRemainder=Math.Round(payrollRemainder,9);
                long bill=(long)payrollRemainder;
                payrollRemainder-=bill;
                long paid=Math.Min(money,bill);
                Spend(paid);
                if(report!=null)report.fixedCosts+=paid;
            }
            interestRemainder+=principal*.02/2880;
            if(report!=null)report.interest+=(long)interestRemainder;
            debt+=(long)interestRemainder;interestRemainder-=(long)interestRemainder;
            return missedPayment;
        }
    }
}
