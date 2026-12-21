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

        // 후속 연습비를 충분히 낼 수 있다고 가정하고 해당 멤버의 연습비만 계산한다. 다른 업무의 수입과 지출은 따로 집계한다.
        // 원장과 동일한 Tick을 사용하며 정산 시각 차이, 남은 체력 진행률, 숙련도 해금, 자동 파트 전환 순서를 유지한다.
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
            // 한 번의 오프라인 정산은 최대 30일이며 등급 도달 예측에는 장시간 연습과 휴식을 모두 반영한다.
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
