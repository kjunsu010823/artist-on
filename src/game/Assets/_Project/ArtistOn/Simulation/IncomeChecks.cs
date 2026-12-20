#if UNITY_EDITOR
using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal static void VerifyIncome()
        {
            int checks=0;
            void Equal(double actual,double expected,string key,double tolerance=.0001)
            {
                checks++;
                if(Math.Abs(actual-expected)>tolerance)throw new InvalidOperationException("Income "+key+": "+actual+" != "+expected);
            }
            Agency Create()
            {
                var test=new Agency{clock=1000};
                Puzzles.Init(test);
                test.StartAgency(0);
                test.AdvanceTour(1000,true);
                for(int i=1;i<4;i++)test.artists.Add(new Artist{id=i,name=Names[i]});
                test.money=100000000;
                return test;
            }
            var a=Create();
            a.Assign(a.Find(1),2);
            a.Assign(a.Find(2),3);
            a.Find(3).energy=40;
            a.Assign(a.Find(3),2);a.Assign(a.Find(3),4);
            var now=a.Income();
            Equal(now.tuition,400,"two lessons / sleeping member excluded");
            Equal(now.work,558,"starter blocks");
            Equal(now.fee,12500,"fee");
            Equal(now.Studio,625,"recording");
            Equal(now.Fixed,100000/1440d,"daily");
            Equal(now.Net,558-400+625-100000/1440d,"net");
            a.BeginFocus();
            long cash=a.money;
            a.Accrue(a.clock+60,false,out _);
            Equal(a.rewards.work,now.work,"actual work");
            Equal(a.rewards.tuition,now.tuition,"actual tuition");
            Equal(a.money-cash,now.Net-now.Studio,"one minute without recording payout",1);
            a.staff[0]=-1;
            Equal(a.Income().Fixed,0,"no payroll");
            a.staff[0]=0;
            a.rooms[2]=0;
            Equal(a.Income().Fixed,0,"incomplete facilities");
            a.rooms[2]=1;
            a.founderAgency=true;a.founderStep=FounderScenes;a.founderPayTicks=2880;
            for(int i=0;i<4;i++)a.staff[i]=0;
            Equal(a.Income().Fixed,100000/1440d,"salary support");
            a.founderPayTicks=0;
            Equal(a.Income().Fixed,190000/1440d,"salary support ended");
            for(int level=1;level<=3;level++)
            for(int n=1;n<=4;n++)
            {
                var band=Create();
                band.rooms[3]=level;
                for(int i=0;i<n;i++)band.Assign(band.Find(i),3);
                band.Find(0).xp[1]=200;
                var r=band.Income();
                band.BeginFocus();
                long before=band.money;
                band.Accrue(band.clock+30*band.Cycle,false,out _);
                Equal(band.rewards.production,r.fee,"actual fee");
                Equal(band.rewards.studio-band.rewards.production,r.recording,"actual margin");
                Equal(band.money-before,r.Net*band.Cycle/2,"full cycle",1);
            }
            foreach(int source in new[]{0,1,2,3,4})
            foreach(int destination in new[]{0,1,2,3,4})
            {
                if(source==destination)continue;
                var office=Create();
                var moving=office.Find(0);
                moving.energy=80;
                office.Assign(moving,source);
                var old=office.Find(1);old.energy=80;
                if(destination!=0)office.Assign(old,destination);
                string original=JsonUtility.ToJson(office);
                var preview=office.Income(moving,destination,old);
                Equal(JsonUtility.ToJson(office)==original?1:0,1,"read-only quote");
                if(!office.Assign(moving,destination))throw new Exception("unexpected rejection");
                if(destination!=0)office.Assign(old,0);
                Equal(office.Income().Net,preview.Net,"apply "+source+"→"+destination);
            }
            var scheduled=Create();
            scheduled.Assign(scheduled.Find(2),3);
            scheduled.studioTicks=6;
            var predicted=scheduled.AfterBooking(scheduled.Find(0));
            Equal(scheduled.Find(0).job,1,"preview keeps work");
            Equal(scheduled.Find(0).joinNextRecording?1:0,0,"preview never books");
            scheduled.BookRecording(scheduled.Find(0));
            scheduled.Advance(scheduled.clock+14*30);
            Equal(predicted.Value.Net,scheduled.Income().Net,"actual next team");
            Debug.Log("INCOME MATH PASS checks="+checks+" cycles=12");
        }
    }
}
#endif
