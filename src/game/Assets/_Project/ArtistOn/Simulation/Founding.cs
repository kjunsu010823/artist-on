using System;
using System.Linq;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        // A missing marker means a legacy save, including legacy tours with only one room.
        public bool founderAgency;
        public int founderStep, founderPayTicks;
        public long founderProfit, founderWorkPay;
        public int founderChoices, tutorialSeen;
        internal const int FounderScenes=15, FounderRelease=13;
        internal const int PayrollDay=24*60*2;
        internal bool Founding => founderAgency && founderStep>=0 && founderStep<FounderScenes;
        internal bool PayrollSupported => founderAgency && !Founding && founderPayTicks>0;
        internal int FoundingHire => founderStep switch {0=>0,3=>1,6=>2,11=>3,_=>-1};
        static readonly int[] DebutLineup={0,1,3,2};

        internal bool BeginFounding(long now)
        {
            if(founderAgency || !guided || lesson!=0 || artists.Count!=0 || published!=0 || rank!=0 ||
               staff.Any(g=>g>=0) || rooms[0]!=1 || rooms.Skip(1).Any(r=>r!=0))return false;
            Puzzles.Init(this);
            music??=new MusicState();
            music.Validate();
            founderAgency=true;
            founderStep=0;
            clock=Math.Max(now,clock);
            return true;
        }

        internal bool BeginNamedFounding(long now,string value)
        {
            string name=ValidTitle(value);
            if(name==null || !BeginFounding(now))return false;
            title=name;
            titleConfirmed=true;
            return true;
        }

        internal void PrepareFoundingRoom()
        {
            int room=founderStep switch {2=>2,5=>1,8=>4,_=>-1};
            if(!Founding || room<0 || rooms[room]>0)return;
            RequireGrant(ImproveRoom(room));
            if(room==1)Puzzles.Starter(this,false);
            if(room==4)Find(2).energy=24;
        }

        // Each guided selection is saved independently of the next story scene.
        internal bool ChooseFoundingPart(int slot,int member)
        {
            if(!Founding || (founderStep!=7 && founderStep!=12))return false;
            int[] expected=founderStep==7?new[]{0,1}:DebutLineup;
            if(slot<0 || slot>=expected.Length || expected[slot]!=member)return false;
            var x=Find(member);
            if(x==null)return false;
            if(founderStep==7)
            {
                x.session=x.Main;
                if(!Assign(x,2))return false;
            }
            else
            {
                music.genre=0;
                music.lineup[slot]=member;
                if(!Assign(x,3))return false;
            }
            founderChoices|=1<<slot;
            return true;
        }

        // The step identifies the next action. Skipping runs only actions that have not been saved.
        internal void NextFounding(long now,bool skip=false)
        {
            if(!Founding)return;
            do
            {
                int hire=FoundingHire;
                if(hire>=0 && staff[hire]<0)RequireGrant(Hire(hire));
                switch(founderStep)
                {
                    case 1: AddArtist(0,1); break;
                    case 2:
                        PrepareFoundingRoom();
                        Assign(Find(0),2);
                        break;
                    case 4: Assign(AddArtist(1,1),2); break;
                    case 5:
                        PrepareFoundingRoom();
                        Puzzles.EquipFoundingStarter(this);
                        if(!Assign(Find(0),1) || Work(Find(0))<=0)
                            throw new InvalidOperationException("첫 외주 블록을 배치해 주세요.");
                        founderWorkPay=Work(Find(0))/2;
                        Give(founderWorkPay);
                        break;
                    case 7:
                        Assign(AddArtist(2,1),2);
                        foreach(int id in new[]{0,1})
                        {
                            var pupil=Find(id);
                            pupil.xp[pupil.Main]=Math.Max(pupil.xp[pupil.Main],120);
                            Assign(pupil,2);
                        }
                        break;
                    case 8:
                        PrepareFoundingRoom();
                        var plum=Find(2);
                        plum.energy=24;
                        Assign(plum,4);
                        break;
                    case 9:
                        var rested=Find(2);
                        rested.rest=rested.progress=0;
                        rested.energy=120;
                        Assign(AddArtist(3,1),2);
                        break;
                    case 10: RequireGrant(ImproveRoom(3)); break;
                    case 12:
                        music.genre=0;
                        Array.Copy(DebutLineup,music.lineup,4);
                        music.arrangedFor[0]=4;
                        foreach(var member in artists)Assign(member,3);
                        music.studioRoster[0]=15;
                        break;
                    case FounderRelease: PublishDebut(now); break;
                    case FounderScenes-1:
                        if(published!=1 || !music.Available(1))throw new InvalidOperationException("첫 음반 기록을 확인해 주세요.");
                        foreach(var member in artists)
                        {
                            // Complete the late joiners' training only after scoring the debut.
                            member.xp[member.Main]=Math.Max(120,member.xp[member.Main]);
                            Assign(member,0);
                        }
                        music.studioRoster[0]=0;
                        var lead=Find(0);
                        if(Work(lead)>0)Assign(lead,1);
                        guided=false;
                        lesson=BuildOrder.Length+1;
                        founderPayTicks=PayrollDay;
                        break;
                }
                founderChoices=0;
                founderStep++;
                clock=Math.Max(now,clock);
            }while(skip && Founding);
        }

        static void RequireGrant(string error)
        {
            if(!string.IsNullOrEmpty(error))throw new InvalidOperationException(error);
        }

        internal int DebutScore
        {
            get
            {
                int score=0;
                for(int i=0;i<DebutLineup.Length;i++)
                    score+=PartPoints[Find(DebutLineup[i]).Skill(Parts[0][i])];
                return score;
            }
        }
        internal int DebutIndex(long at) =>
            MusicState.Index(DebutScore,rank,staff[3]);
        internal long DebutCost => RecordCost(DebutLineup);

        void PublishDebut(long now)
        {
            long at=Math.Max(1,now);
            int score=DebutScore,index=DebutIndex(at);
            if(published!=0 || music.releases!=0 || music.Target(0)!=1 || music.genre!=0 ||
               !music.lineup.Take(4).SequenceEqual(DebutLineup) || !MusicState.Qualifies(1,4,score,index))
                throw new InvalidOperationException("첫 음반 편성 및 해금 조건을 확인해 주세요.");
            if(!SettleRelease(DebutLineup,true,out long profit,out string reason))
                throw new InvalidOperationException(reason);
            if(!music.Commit(0,4,score,index,at))throw new InvalidOperationException("첫 음반을 보관하지 못했어요.");
            founderProfit=profit;
            music.current=1;
        }
    }
}
