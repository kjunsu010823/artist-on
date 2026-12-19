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
            readonly Text[] values=new Text[7];
            Text reward;
            RectTransform changes;
            float changesUntil;
            const float ChangeDuration=3.4f;
            readonly Text[] totals=new Text[7];
            readonly System.Collections.Generic.List<(string label,double first,double last,string suffix,string delta)> diff=new();
            bool settled;

            void Stat(RectTransform p,int index,string title,float y,float w,float h,Color c)
            {
                Label(p,title,15,y,w*.4f,h,18,c,true);
                values[index]=Label(p,"",w*.43f,y,w*.57f-13,h,21,c,true,TextAnchor.MiddleRight);
            }
            double Union(Grid g,int i) => 100*(g.bonus[i]-(i==Reward?g.completion:0));
            void UpdateValues()
            {
                // Until confirmation this column always represents saved placements.
                values[0].text=grid.pay.ToString("#,0.##")+"원";
                for(int i=0;i<5;i++)values[i+1].text=Union(grid,i).ToString("0.##")+"%";
                values[6].text=(100*grid.completion).ToString("0.##")+"%p";
                reward.text=grid.Complete?Stars(grid.minimum)+"  ·  "+Effects[Reward]+" ×"+(1+grid.multiplier).ToString("0.00"):
                    "미완성    ·    "+(grid.map.cells.Length-grid.occupied)+"칸 남음";
            }

            void ClearChanges()
            {
                if(changes)changes.gameObject.SetActive(false);
                diff.Clear();
                changesUntil=0;
            }

            void RecordChanges(Grid before,Grid after,long oldPay,long newPay)
            {
                diff.Clear();
                void Add(string label,double first,double last,string suffix,string unit)
                {
                    double d=last-first;
                    if(Math.Abs(d)<.005)return;
                    diff.Add((label,first,last,suffix,Math.Abs(d).ToString("#,0.##")+unit));
                }
                Add("외주 / 분",oldPay,newPay,"원","원");
                for(int i=0;i<5;i++)Add(i==2?"훈련비 절감":Effects[i],Union(before,i),Union(after,i),"%","%p");
                Add("완성 보너스",100*before.completion,100*after.completion,"%p","%p");
                changesUntil=Time.unscaledTime+ChangeDuration;
                settled=false;
            }

            void DrawChanges(RectTransform board,float w,float h)
            {
                if(diff.Count==0 || Time.unscaledTime>=changesUntil)return;
                float width=Mathf.Min(500,w-24);
                const float step=41;
                float height=step*diff.Count+12;
                changes=Box(board,"Confirmed changes",(w-width)/2,h-height-47,width,height,Theme.Hex(0x081929,.96f),16);
                Edge(changes,Line,16);
                for(int i=0;i<diff.Count;i++)
                {
                    var row=diff[i];
                    float y=6+i*step;
                    bool positive=row.last>row.first;
                    var c=positive?Mint:Theme.Coral;
                    Label(changes,row.label,14,y,width*.31f,step,19,Theme.Ink,true);
                    totals[i]=Label(changes,row.last.ToString("#,0.##")+row.suffix,width*.32f,y,width*.32f,step,19,Theme.Ink,true,TextAnchor.MiddleRight);
                    Label(changes,(positive?"▲  +":"▼  −")+row.delta,width*.65f,y,width*.35f-15,step,19,c,true,TextAnchor.MiddleRight);
                }
                if(Application.isPlaying) AnimateStats();
            }
            void AnimateStats()
            {
                if(!changes || !changes.gameObject.activeSelf)return;
                float remaining=changesUntil-Time.unscaledTime;
                if(remaining<=0){ClearChanges();return;}
                if(settled)return;
                float t=Mathf.Clamp01((ChangeDuration-remaining)/.28f);
                for(int i=0;i<diff.Count;i++)
                {
                    var row=diff[i];
                    double value=row.last+(row.first-row.last)*(1-t)*(1-t);
                    totals[i].text=value.ToString(row.suffix=="원"?"#,0":"#,0.##")+row.suffix;
                }
                settled=t>=1;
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
