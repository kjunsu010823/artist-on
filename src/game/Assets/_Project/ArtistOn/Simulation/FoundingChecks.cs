#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Exercise the serialized model and restoration hook without writing an actual player's slots.
    public static class FoundingChecks
    {
        const long Epoch=1800000000L;
        static Agency Restore(Agency a)
        {
            var copy=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
            copy.RestoreProgress();
            Puzzles.Init(copy);
            return copy;
        }

        public static int Run()
        {
            int checks=0;
            void Check(bool ok,string label)
            {
                if(!ok)throw new InvalidOperationException("FOUNDING failed "+label);
                checks++;
            }
            void Completed(Agency game,int from)
            {
                Check(!game.Touring && !game.Founding && game.founderStep==15 &&
                    game.artists.Count==4 && game.staff.All(s=>s==0) && game.rooms.All(r=>r==1),
                    "handoff "+from);
                Check(game.published==1 && game.music.releases==1 && game.music.Count==1 &&
                    game.music.Available(1) && game.music.current==1 &&
                    game.music.lineup.Take(4).SequenceEqual(new[]{0,1,3,2}),"album "+from);
                Check(game.money==192500+game.founderWorkPay && game.founderProfit==42500 &&
                    game.earned==game.founderProfit+game.founderWorkPay && game.spent==0,"single net payout "+from);
                Check(game.artists.All(x=>x.energy==100 && x.rest==0 && x.job!=3) &&
                    game.studioTicks==0 && game.Find(0).job==1 && game.puzzle.blocks.Count==4,
                    "no automatic recording "+from);
                Check(game.founderPayTicks==2880 && game.DailyBill==100000 && game.rank==0,
                    "salary grant "+from);
            }

            var named=new Agency();
            Check(!named.BeginNamedFounding(Epoch," ") && !named.BeginNamedFounding(Epoch,"가"),"reject empty or short name");
            Check(!named.BeginNamedFounding(Epoch,new string('가',13)),"reject overlong name");
            Check(named.BeginNamedFounding(Epoch,"  달빛뮤직  ") && named.title=="달빛뮤직" && named.titleConfirmed,
                "founding uses submitted name");
            named=Restore(named);
            Check(named.title=="달빛뮤직" && named.titleConfirmed && named.Founding,
                "name survives save and resume");
            Check(!named.BeginNamedFounding(Epoch,"다른 이름") && !named.RecoverInitialTitle("다른 이름"),
                "confirmed agency name never changes");
            var oldName=new Agency();
            Check(oldName.RecoverInitialTitle("별빛기획") && oldName.title=="별빛기획" &&
                Restore(oldName).titleConfirmed,"login name repairs placeholder once");
            Check(!oldName.RecoverInitialTitle("다른 이름"),"subsequent login cannot replace founding name");
            var legacyName=new Agency {title="기존 기획사"};
            Check(!legacyName.RecoverInitialTitle("다른 이름") && legacyName.title=="기존 기획사",
                "preserve legacy custom name");
            var defaultNamed=new Agency();
            Check(defaultNamed.BeginNamedFounding(Epoch,Agency.DefaultTitle) &&
                !defaultNamed.RecoverInitialTitle("다른 이름"),"explicit default name is also permanent");

            int[] staffAt={1,4,7,12}, memberAt={2,5,8,10}, roomAt={0,6,3,11,9};
            var a=new Agency();
            a.BeginFounding(Epoch);
            Check(!a.StartAgency(2) && a.Hire(2)!="" && !a.Automated,"no early contract");
            for(int i=0;i<15;i++)
            {
                a=Restore(a);
                Check(a.Founding && a.Touring && a.founderStep==i,"resume "+i);
                Check(a.staff.SequenceEqual(staffAt.Select(step=>i>=step?0:-1)),"staff "+i);
                Check(a.artists.Select(x=>x.id).SequenceEqual(Enumerable.Range(0,memberAt.Count(step=>i>=step))),"artists "+i);
                Check(a.rooms.SequenceEqual(roomAt.Select(step=>i>=step?1:0)),"rooms "+i);
                Check(a.money==(i<14?150000:192500)+a.founderWorkPay && a.published==(i<14?0:1) &&
                    a.music.Count==a.published && a.music.releases==a.published,"pre/post release "+i);
                long now=a.clock+3600;
                Check(a.Accrue(now,true,out bool settled)==0 && !settled && !a.rewards.pending &&
                    a.spent==0 && a.DailyBill==0 && !a.Spend(1) && !a.Loan(),"paused economy "+i);
                Check(i<6 ? !a.puzzle.starter : a.puzzle.starter && a.Work(a.Find(0))>0,"first block "+i);
                if(i==8)Check(a.Find(0).Skill(0)==1 && a.Find(1).Skill(1)==1,"founding practice");
                if(i==9)Check(a.Find(2).Room==4 && a.Find(2).job==2,"rest preview");
                if(i==10)Check(a.Find(2).Room==2 && a.Find(2).energy==120,"automatic return");
                if(i==13)
                {
                    Check(a.DebutCost==40000 && a.DebutScore==66 && a.DebutIndex(now)==660 &&
                        a.artists.All(x=>x.Room==3),"release requirements");
                    Check(!a.Release(new[]{0,1,3,2},out _,out _),"no regular spending during tour");
                    var blocked=Restore(a);
                    blocked.Find(0).energy=19;
                    bool rejected=false;
                    try{blocked.NextFounding(now);}
                    catch(InvalidOperationException){rejected=true;}
                    Check(rejected && blocked.published==0 && blocked.founderStep==13 &&
                        blocked.music.releases==0 && blocked.money==150000+blocked.founderWorkPay,"blocked release");
                }
                var skip=Restore(a);
                skip.NextFounding(now,true);
                skip=Restore(skip);
                skip.BeginFounding(now);
                skip.NextFounding(now,true);
                skip.AdvanceTour(now,true);
                Completed(skip,i);
                a.NextFounding(now);
            }
            // Exercise each additional saved interaction and skip from its intermediate state.
            var guided=new Agency();
            guided.title="우리 기획사";
            guided.BeginFounding(Epoch);
            for(int step=0;step<15;step++)
            {
                if(step==2 || step==5 || step==8)
                {
                    guided.PrepareFoundingRoom();
                    guided=Restore(guided);
                    int room=step==2?2:step==5?1:4;
                    Check(guided.rooms[room]==1 && guided.founderStep==step,"prepared room "+step);
                    if(step==5)
                    {
                        Check(guided.puzzle.starter && guided.puzzle.blocks.All(b=>b.owner<0),"unplaced starter");
                        Puzzles.EquipFoundingStarter(guided);
                    }
                }
                if(step==7 || step==12)
                {
                    int[] ids=step==7?new[]{0,1}:new[]{0,1,3,2};
                    for(int slot=0;slot<ids.Length;slot++)
                    {
                        Check(!guided.ChooseFoundingPart(slot,-1) && guided.ChooseFoundingPart(slot,ids[slot]),"selected part "+step+"/"+slot);
                        guided=Restore(guided);
                        Check((guided.founderChoices&(1<<slot))!=0,"saved part "+slot);
                    }
                }
                var skipped=Restore(guided);
                skipped.NextFounding(Epoch,true);
                Check(skipped.published==1 && skipped.founderWorkPay>0 && skipped.title=="우리 기획사","skip prepared "+step);
                guided.NextFounding(Epoch);
            }
            Check(guided.founderWorkPay>0 && guided.title=="우리 기획사","first payout and persisted name");
            Completed(guided,15);
            a=Restore(a);
            Completed(a,15);
            Check(a.Promote()!="" && a.Hire(1)!="" && a.money==192500+a.founderWorkPay,"ordinary progression gates");
            foreach(var member in a.artists)a.Assign(member,0);
            a.money=500000;
            long begin=a.clock;
            a.Advance(begin+12*3600);
            a=Restore(a);
            Check(a.founderPayTicks==1440 && Math.Abs(a.spent-50000)<=1,"midday grant survives save");
            a.Accrue(begin+24*3600,true,out _);
            Check(a.founderPayTicks==0 && a.spent==100000 && a.DailyBill==190000 &&
                a.money==400000,"24 hour cap");
            a=Restore(a);
            a.Advance(begin+48*3600);
            Check(a.founderPayTicks==0 && a.spent==290000 && a.money==210000,"full price thereafter");
            var legacy=new Agency{clock=Epoch};
            legacy.StartAgency(3);
            legacy.AdvanceTour(Epoch);
            legacy=Restore(legacy);
            legacy.BeginFounding(Epoch);
            Check(!legacy.Founding && legacy.Touring && legacy.lesson==2 && legacy.artists[0].id==3,
                "legacy mid-tour");
            legacy.AdvanceTour(Epoch,true);
            legacy=Restore(legacy);
            legacy.BeginFounding(Epoch);
            legacy.NextFounding(Epoch,true);
            Check(!legacy.founderAgency && !legacy.Touring && legacy.artists.Count==1 &&
                legacy.published==0 && legacy.staff[1]<0 && legacy.Hire(1)!="" &&
                !legacy.PayrollSupported && legacy.DailyBill==100000,"legacy completed");
            Debug.Log("FOUNDING PASS checks="+checks+" scenes=15 skip=15 score=66 index=660 profit=42500 payroll=100000/190000");
            return checks;
        }
    }
}
#endif
