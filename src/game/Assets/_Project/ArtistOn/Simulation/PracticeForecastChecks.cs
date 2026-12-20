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
            for(int score=0;score<=117001;score++)
            {
                int level=Artist.LevelAt(score);
                float fill=Artist.LevelFill(score,level);
                if(level<previousLevel || level>previousLevel+1 || fill<0 || fill>1 ||
                   level!=previousLevel && level<100 && fill!=0)
                    throw new InvalidOperationException("Level continuity "+score);
                previousLevel=level;
            }
            if(previousLevel!=100 || Artist.LevelAt(460)!=21 || Artist.LevelAt(1200)!=41 || Artist.LevelAt(108000)!=71)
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

                // 用正常离线结算逐次对照，确认预计到达的前一刻尚未升级，且费用不含运营开支。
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

            // Exercise the actual founding handoff, starting cash, equipped pieces and rest.
            for(int id=0;id<Names.Length;id++)
            {
                var game=new Agency();
                game.BeginFounding(start);
                game.NextFounding(start,true);
                var pupil=game.Find(id);
                if(pupil.Rank!=0 || !game.Assign(pupil,2))throw new InvalidOperationException("Debut assignment");
                for(int grade=1;grade<=2;grade++)
                {
                    var plan=game.PlanPractice(pupil,pupil.Main,true,game.clock);
                    if(plan.goal!=PracticeGoal.Rank || (grade==1 ? plan.seconds!=600 : plan.seconds<1800 || plan.seconds>3600))
                        throw new InvalidOperationException($"MVP pacing {id} {Grades[grade]} {plan.seconds}s");
                    long finish=game.clock+plan.seconds;
                    game.Accrue(finish-1,true,out _);
                    if(pupil.Rank!=grade-1 || Puzzles.BoardProgress(game,pupil,grade).cells!=0)
                        throw new InvalidOperationException("Premature rank or board");
                    game.Accrue(finish,true,out _);
                    if(pupil.Rank!=grade || Puzzles.BoardProgress(game,pupil,grade).cells==0 || game.rank!=0)
                        throw new InvalidOperationException($"MVP settlement {id} {Grades[grade]} cash={game.money}");
                    Debug.Log($"MVP PACE {id} {Grades[grade]} seconds={plan.seconds} lessons={plan.lessons} rest={plan.restSeconds} tuition={plan.cost} score={pupil.Score}");
                    ++checks;
                }
            }

            var tired=Base();
            tired.artists[0].xp[0]=60;
            tired.artists[0].energy=1;
            tired.artists[0].progress=4;
            tired.Advance(start+13);
            var result=Check(tired,0,true,PracticeGoal.Rank);
            if(result.seconds!=977 || result.stamina!=29 || result.cost!=5000 || result.breaks!=1 || result.restSeconds!=240 || result.levelSeconds!=377)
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
            upper.artists[0].xp[0]=Milestones[2]-120;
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
