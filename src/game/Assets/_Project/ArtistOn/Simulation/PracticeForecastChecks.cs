#if UNITY_EDITOR
using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        public static void VerifyPracticeForecast()
        {
            const long start=10000;
            int previousLevel=1;
            for(int score=0;score<=65001;score++)
            {
                int level=Artist.LevelAt(score);
                float fill=Artist.LevelFill(score,level);
                if(level<previousLevel || level>previousLevel+1 || fill<0 || fill>1 ||
                   level!=previousLevel && level<100 && fill!=0)
                    throw new InvalidOperationException("Level continuity "+score);
                previousLevel=level;
            }
            if(previousLevel!=100 || Artist.LevelAt(459)!=20 || Artist.LevelAt(460)!=21 ||
                Artist.LevelAt(1159)!=60 || Artist.LevelAt(1160)!=61 ||
                Artist.LevelAt(54999)!=90 || Artist.LevelAt(55000)!=91)
                throw new InvalidOperationException("Level gates");
            Agency Base()
            {
                var a=new Agency{clock=start,recoveryClock=start,guided=false,money=200};
                a.rooms=new[]{1,1,1,1,1};
                a.staff[0]=0;
                a.artists.Add(new Artist{id=0,name=Names[0],potential=1});
                return a;
            }
            int checks=0;
            double longest=0;
            PracticePlan Check(Agency a,int part,bool follow,PracticeGoal expected)
            {
                var member=a.artists[0];
                string source=JsonUtility.ToJson(a);
                var timer=System.Diagnostics.Stopwatch.StartNew();
                var plan=a.PlanPractice(member,part,follow,a.recoveryClock);
                timer.Stop();
                longest=Math.Max(longest,timer.Elapsed.TotalMilliseconds);
                if(JsonUtility.ToJson(a)!=source || plan.goal!=expected)
                    throw new InvalidOperationException($"Practice forecast {checks}: mutated state or goal {plan.goal}/{expected}");
                ++checks;
                if(expected==PracticeGoal.Unavailable)return plan;

                // 일반 오프라인 정산과 차례로 대조해 목표 직전까지 승급하지 않았고 비용에 운영비가 포함되지 않았는지 검증한다.
                var live=JsonUtility.FromJson<Agency>(source);
                var pupil=live.artists[0];
                live.money=10000000000L;
                pupil.session=part;
                pupil.follow=follow;
                if(pupil.Room!=2 && !live.Assign(pupil,2))throw new InvalidOperationException("Forecast assignment");
                long finish=live.recoveryClock+plan.seconds;
                live.Accrue(finish-1,true,out _);
                if(pupil.Rank!=member.Rank || plan.lessons<1)
                    throw new InvalidOperationException("Practice completed too early");
                live.Accrue(finish,true,out _);
                if(live.rewards.tuition!=plan.cost || plan.cost<=0 || live.clock!=finish ||
                    pupil.Rank!=member.Rank+(expected==PracticeGoal.Rank?1:0) ||
                    expected==PracticeGoal.PartLimit && pupil.xp[part]<pupil.Cap(part) ||
                    expected==PracticeGoal.ManualStop && pupil.job!=0 ||
                    expected==PracticeGoal.MaxRank && pupil.Skill(part)==member.Skill(part) && pupil.xp[part]<pupil.Cap(part))
                    throw new InvalidOperationException($"Practice forecast {checks}: {plan.seconds}s {plan.cost}/{live.rewards.tuition}");
                return plan;
            }

            // 보너스 없는 세션을 Lv.1에서 수련하며 실제 오프라인 정산과 해금 조건을 검증한다.
            for(int id=0;id<Names.Length;id++)
            {
                var game=Base();
                var pupil=game.artists[0];
                pupil.id=id;
                pupil.session=pupil.Main;
                game.money=100000000;
                if(!game.Assign(pupil,2))throw new InvalidOperationException("Session assignment");
                var expectedSeconds=new[]{0,600,3600,63600};
                var expectedLevels=new[]{1,21,61,91};
                for(int grade=1;grade<=3;grade++)
                {
                    long finish=start+expectedSeconds[grade];
                    game.Accrue(finish-1,true,out _);
                    if(pupil.Skill(pupil.Main)!=grade-1)
                        throw new InvalidOperationException($"Premature session {id} {Grades[grade]} XP={pupil.xp[pupil.Main]}");
                    game.Accrue(finish,true,out _);
                    if(pupil.Skill(pupil.Main)!=grade || pupil.SessionLevel(pupil.Main)!=expectedLevels[grade])
                        throw new InvalidOperationException($"Session pacing {id} {Grades[grade]} XP={pupil.xp[pupil.Main]} level={pupil.SessionLevel(pupil.Main)}");
                    if(grade==2 && (pupil.Rank!=2 || Puzzles.BoardProgress(game,pupil,2).cells==0))
                        throw new InvalidOperationException("A session and aggregate unlock");
                    Debug.Log($"SESSION PACE {id} {Grades[grade]} seconds={expectedSeconds[grade]} xp={pupil.xp[pupil.Main]} score={pupil.Score}");
                    ++checks;
                }
            }
            var sessionCurve=new Artist{id=0,potential=1};
            int last=1;
            for(int xp=0;xp<=Artist.SessionMaxXp;xp++)
            {
                sessionCurve.xp[0]=xp;
                int level=sessionCurve.SessionLevel(0);
                if(level<last || level>last+1)throw new InvalidOperationException("Session continuity "+xp);
                last=level;
            }
            if(last!=100)throw new InvalidOperationException("Session max level");

            var tired=Base();
            tired.artists[0].xp[0]=60;
            tired.artists[0].energy=1;
            tired.artists[0].progress=4;
            tired.Advance(start+13);
            var result=Check(tired,0,true,PracticeGoal.Rank);
            if(result.stamina<=0 || result.breaks<1 || result.restSeconds<240 || result.levelSeconds<=0)
                throw new InvalidOperationException($"Stamina carry {result.seconds}s {result.stamina} points {result.breaks} breaks");
            tired.artists[0].energy=0;
            Check(tired,0,true,PracticeGoal.Unavailable);

            var limits=Base();
            var x=limits.artists[0];
            x.xp[2]=x.Cap(2)-1;
            Check(limits,2,false,PracticeGoal.PartLimit);
            if(Check(limits,2,true,PracticeGoal.Rank).switches<1)throw new InvalidOperationException("Missing part switch");
            x.xp[2]=x.Cap(2);
            Check(limits,2,true,PracticeGoal.Unavailable);

            var manual=Base();
            manual.staff[0]=-1;
            manual.artists[0].job=2;
            manual.artists[0].ticks=7;
            if(Check(manual,3,true,PracticeGoal.ManualStop).lessons!=3)throw new InvalidOperationException("Session change reset");
            var upper=Base();
            upper.artists[0].xp[0]=Milestones[2]-121;
            Check(upper,0,true,PracticeGoal.Rank);
            var intensive=Base();
            intensive.rank=3;
            intensive.staff[2]=3;
            intensive.rooms=new[]{3,3,3,3,3};
            var student=intensive.artists[0];
            student.intensive=true;
            student.energy=9;
            intensive.Assign(student,4);
            Check(intensive,2,true,PracticeGoal.Rank);
            student.potential=3;
            student.xp[0]=student.xp[1]=51562;
            student.xp[4]=5000;
            Check(intensive,2,true,PracticeGoal.MaxRank);
            Debug.Log($"PRACTICE FORECAST PASS {checks} cases, longest quote {longest:F1}ms");
        }
    }
}
#endif
