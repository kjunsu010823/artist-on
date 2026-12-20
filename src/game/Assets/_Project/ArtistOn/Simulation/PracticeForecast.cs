using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        internal enum PracticeGoal { Rank, PartLimit, ManualStop, MaxRank, Unavailable }

        internal struct PracticePlan
        {
            internal PracticeGoal goal;
            internal int seconds, lessons, stamina, breaks, restSeconds, switches, levelSeconds;
            internal long cost;
        }

        // 只报价这位学员的学费，假定后续课时有足够资金。其它岗位的收支另列。
        // 与账本共用 Tick，保留结算偏移、剩余体力进度、熟练度解锁和自动转项顺序。
        internal PracticePlan PlanPractice(Artist source,int part,bool follow,long now)
        {
            var plan=new PracticePlan{goal=PracticeGoal.Unavailable};
            if(Touring || source.energy<=0 || source.xp[part]>=source.Cap(part))return plan;
            var future=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(this));
            future.artists.RemoveAll(m=>m.id!=source.id);
            var student=future.artists[0];
            future.money=long.MaxValue/4;
            student.session=part;
            student.follow=follow;
            if(student.Room!=2 && !future.Assign(student,2))return plan;
            int rank=source.Rank, skill=source.Skill(part);
            const int step=30;
            int elapsed=clock>0?(int)Math.Clamp(now-clock,0L,step-1):0;
            var ledger=new RewardLedger();
            // 单次离线结算最多 30 天。实际 A 到 S 约需四天，不能套用账本的一天窗口。
            for(int t=step-elapsed;t<=30*86400;t+=step)
            {
                int before=student.energy, session=student.session;
                double xp=student.xp[session];
                future.Tick(ledger,step,forecast:true);
                if(student.session==session && student.xp[session]==xp)
                {
                    if(student.job!=2)break;
                    continue;
                }
                ++plan.lessons;
                plan.seconds=t;
                plan.cost=ledger.tuition;
                plan.stamina+=before-student.energy;
                if(student.session!=session)++plan.switches;
                if(plan.levelSeconds==0 && student.Skill(part)>skill)plan.levelSeconds=t;
                if(student.Rank>rank){plan.goal=PracticeGoal.Rank;break;}
                if(rank==Grades.Length-1 && (plan.levelSeconds>0 || student.xp[part]>=student.Cap(part)))
                {plan.goal=PracticeGoal.MaxRank;break;}
                if(!CanTrain(student)){plan.goal=PracticeGoal.PartLimit;break;}
                if(student.job!=2){plan.goal=PracticeGoal.ManualStop;break;}
                if(student.rest>0)
                {
                    ++plan.breaks;
                    plan.restSeconds+=future.RestSecondsLeft(student);
                }
            }
            return plan;
        }
    }
}
