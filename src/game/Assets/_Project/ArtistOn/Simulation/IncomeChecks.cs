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
            Debug.Log("INCOME MATH PASS checks="+checks+" cycles=12");
        }
    }
}
#endif
