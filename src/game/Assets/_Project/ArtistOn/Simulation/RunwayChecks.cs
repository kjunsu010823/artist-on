#if UNITY_EDITOR
using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal static void VerifyRunway()
        {
            const long start=10000;
            int checks=0;
            long elapsed=0;
            Agency Case(long funds,int job=0)
            {
                var a=new Agency{clock=start,recoveryClock=start,guided=false,money=funds};
                a.rooms=new[]{1,1,1,1,1};
                a.staff[0]=0;
                a.artists.Add(new Artist{id=0,name=Names[0],job=job});
                return a;
            }
            void Check(Agency a,string test,int? expected,int denied=-1,string fee="")
            {
                long now=a.recoveryClock;
                var original=JsonUtility.ToJson(a);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var result=a.Runway(now);
                timer.Stop();
                elapsed+=timer.ElapsedTicks;
                if(JsonUtility.ToJson(a)!=original)throw new InvalidOperationException("Forecast modified "+test);

                // 일반 시간 진행과 비교하며 블록 드롭, 자동 조합, 30초 미만 회복 시간까지 포함한다.
                var live=JsonUtility.FromJson<Agency>(original);
                int empty=live.money==0?0:-1;
                while(empty<0 && live.clock+30<=now+ForecastHours*3600)
                {
                    live.Advance(live.clock+30);
                    if(live.money==0)empty=(int)(live.clock-now);
                }
                if(result.emptySeconds!=empty || expected.HasValue && empty!=expected.Value ||
                   result.blockedSeconds!=denied || result.blockedCost!=fee)
                    throw new InvalidOperationException($"Runway {test} forecast={result} actual={empty} expected={expected}/{denied}/{fee}");
                checks++;
            }

            Check(Case(0),"empty",0);
            Check(Case(234,2),"first settlement",30);
            var mid=Case(234,2);
            mid.Advance(start+13);
            Check(mid,"partial interval",17);
            var unpaid=Case(199,2);
            unpaid.staff[0]=-1;
            Check(unpaid,"failed lesson, positive cash",-1,30,"연습비");
            var recovery=Case(268,2);
            recovery.artists[0].energy=105;
            recovery.Assign(recovery.artists[0],4);
            recovery.Advance(start+15);
            Check(recovery,"rest and return",45);
            var supported=Case(100);
            supported.founderAgency=true;
            supported.founderStep=FounderScenes;
            supported.founderPayTicks=1;
            supported.staff=new[]{0,0,0,0};
            Check(supported,"salary support ends",60);
            var studio=Case(500,3);
            studio.studioTicks=studio.Cycle-1;
            Check(studio,"failed recording",450,30,"녹음 제작비");
            studio.money=12500;
            Check(studio,"fee equals cash, proceeds arrive",-1);
            var guest=new Artist{id=1,name=Names[1]};
            studio.artists.Add(guest);
            if(!studio.BookRecording(guest))throw new InvalidOperationException("Runway booking setup");
            Check(studio,"fee after booking",null,630,"녹음 제작비");
            var worker=Case(200,1);
            Puzzles.Starter(worker);
            worker.puzzle.autoMix=0;
            Check(worker,"equipped work and rest",-1);
            var guided=Case(5,2);
            guided.guided=true;
            Check(guided,"tutorial paused",-1);
            Check(Case(99999),"end of horizon",86400);
            Check(Case(100001),"outside horizon",-1);
            Debug.Log($"RUNWAY PASS cases={checks} horizon={ForecastHours}h snapshot=unchanged forecastMs={elapsed*1000d/System.Diagnostics.Stopwatch.Frequency:F2}");
        }
    }
}
#endif
