using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            class Counter
            {
                internal Text value,delta;
                internal float current,previous,goal,since;
                internal bool initialized,percent,points;
                string Format(float v,bool change=false) => percent
                    ? v.ToString("0.##")+(points || change?"%p":"%")
                    : v.ToString("#,0.##")+"원";
                internal void Set(double actual,double target,bool isPercent)
                {
                    percent=isPercent;
                    float next=(float)target;
                    if (!initialized || !Application.isPlaying) { current=goal=next; initialized=true; }
                    if (goal!=next) {
                        previous=current;
                        goal=next;
                        since=Time.unscaledTime;
                    }
                    value.text=Format(current);
                    var diff=(float)(target-actual);
                    delta.color=diff<0?Theme.Coral:Mint;
                    delta.text=Math.Abs(diff)<.0001?"":(diff>0?"+":"−")+Format(Math.Abs(diff),true);
                }
                internal void Tick()
                {
                    if (!value || current==goal) return;
                    float t=Mathf.Clamp01((Time.unscaledTime-since)/.36f);
                    current=t>=1?goal:Mathf.SmoothStep(previous,goal,t);
                    value.text=Format(current);
                }
            }

            readonly Counter[] counters=new Counter[7];
            Text reward;
            void AnimateStats() { foreach (var c in counters) c?.Tick(); }

            void Stat(RectTransform p,int index,string title,float y,float w,float h,Color c)
            {
                var meter=counters[index]??=new Counter();
                meter.points=index==6;
                Label(p,title,15,y,w*.4f,h,18,c,true);
                meter.value=Label(p,"",w*.43f,y,w*.57f-13,h,21,c,true,TextAnchor.MiddleRight);
                meter.delta=Label(p,"",w*.43f,y+h-6,w*.57f-13,21,16,c,true,TextAnchor.MiddleRight);
            }
            double Union(Grid g,int i) => 100*(g.bonus[i]-(i==Reward?g.completion:0));
            void UpdateValues()
            {
                var g=preview??grid;
                counters[0].Set(grid.pay,g.pay,false);
                for (int i=0;i<5;i++) counters[i+1].Set(Union(grid,i),Union(g,i),true);
                counters[6].Set(100*grid.completion,100*g.completion,true);
                reward.text=g.Complete?Stars(g.minimum)+"  ·  "+Effects[Reward]+" ×"+(1+g.multiplier).ToString("0.00"):
                    "미완성    ·    "+(g.map.cells.Length-g.occupied)+"칸 남음";
            }

            void Readout(RectTransform p,float w,float h)
            {
                Label(p,"이 판의 효과",15,7,w-30,42,22,Theme.Ink,true);
                Label(p,"블록   /   분당 기본액",15,50,w-30,33,18,Color.white,true);
                Stat(p,0,"보수",82,w,30,Color.white);
                Label(p,"유니온   /   같은 색 ×2",15,134,w-30,33,17,Sky,true);
                float row=Mathf.Min(68,(h-309)/5);
                for (int i=0;i<5;i++) {
                    float y=170+i*row;
                    Box(p,"Zone",13,y+10,7,14,Ink[i],3);
                    Stat(p,i+1,"   "+(i==2?"훈련비 절감":Effects[i]),y,w,30,Sky);
                }
                float end=170+row*5;
                Label(p,"완성 보너스",15,end,w-30,35,18,Gold,true);
                Stat(p,6,Effects[Reward]+" 추가",end+32,w,29,Gold);
                Btn(p,"전체 효과  ›",12,h-56,w-24,46,()=>{dialog=Dialog.Effects;Draw();});
            }

            void Completion(RectTransform p,float w,float y)
            {
                var card=Box(p,"Minimum star",10,y,w-20,78,Theme.Alpha(Gold,.095f),11);
                Label(card,"완성 보상 · 유니온 강화",12,4,w-152,31,18,Gold,true);
                Btn(card,"강화 선택",w-135,8,108,59,()=>{dialog=Dialog.Encore;Draw();},false,grid.Complete);
                reward=Label(card,"",12,35,w-152,38,17,Gold,true);
                UpdateValues();
            }
        }
    }
}
