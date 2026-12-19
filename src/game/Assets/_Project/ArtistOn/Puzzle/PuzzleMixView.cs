using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            MixPlan batch;
            bool automatic;
            int manualGrades, manualExclusions, autoLimit, autoExclusions;

            public void OpenMix()
            {
                picked.Clear(); inspected=null;
                Pick(null);
                batch=null; automatic=false;
                // Four-star rerolls require deliberate opt-in, even for bulk mixing.
                manualGrades=(1<<Mathf.Clamp(Manager(agency)+1,0,3))-1;
                manualExclusions=State.autoExcluded;
                autoExclusions=State.autoExcluded;
                autoLimit=State.autoMix;
                dialog=Dialog.Manager;
                Message();
            }

            bool CancelMixSelection()
            {
                if(batch==null)return false;
                batch=null;
                Message();
                return true;
            }

            static string MixCounts(int[] counts)
            {
                var parts=new List<string>(4);
                for(int i=0;i<4;i++) if(counts[i]>0)parts.Add((i+1)+"성 "+counts[i]+"개");
                return string.Join("   ·   ",parts);
            }

            void MixView(RectTransform shade,float width,float height)
            {
                float w=Mathf.Min(width-40,806),h=Mathf.Min(height-36,792);
                var p=Box(shade,"Mix sheet",(width-w)/2,(height-h)/2,w,h,Deep,21);
                Edge(p,Line,21);
                int cap=Capacity(agency), stock=Stock(State), manager=Manager(agency);
                Label(p,batch==null?"블록 조합":"일괄 조합 확인",24,9,185,49,25,Theme.Ink,true);
                string bag="공용 "+Math.Min(stock,cap)+" / "+cap+(stock>cap?"   ·   대기 "+(stock-cap)+"개":"");
                Label(p,(manager<0?"매니저 미채용":Grades[manager]+" 매니저")+"   /   "+bag,
                    216,10,w-356,47,19,stock>=cap?Gold:Sky,true,TextAnchor.MiddleRight);
                Btn(p,"닫기",w-117,10,96,48,()=>{batch=null;dialog=Dialog.None;Message();});
                if(batch!=null){BatchReview(p,w,h);return;}

                float tab=(w-60)/3;
                Btn(p,"일괄 조합",22,69,tab,52,()=>{automatic=false;Message();},!automatic);
                Btn(p,"자동 조합",30+tab,69,tab,52,()=>{automatic=true;Message();},automatic);
                Btn(p,"보관함 · 직접 선택",38+2*tab,69,tab,52,()=>OpenBag(null));

                string prompt=manager<0?"매니저를 채용하면 조합할 수 있어요":
                    automatic?"다음 외주 수급부터 자동 조합할 최고 별 개수를 정하세요. 4성은 보호돼요.":
                    "조합할 성급을 선택하세요. 매니저 등급까지 고를 수 있고 잠금·장착 블록은 보호돼요.";
                Label(p,prompt,24,128,w-48,37,19,Theme.Muted);
                int exclusions=automatic?autoExclusions:manualExclusions;
                var all=new MixPlan(agency,15,exclusions);
                float cell=(w-44)/4;
                for(int i=0;i<4;i++)
                {
                    int g=automatic?i-1:i;
                    bool chosen=automatic?autoLimit==g:(manualGrades&(1<<g))!=0;
                    string text=automatic?(g<0?"끔":g==0?"1성":"1 ~ "+(1+g)+"성"):
                        Stars(i)+"  "+(manager>=i?all.Available(i)+"개":Grades[i]+" 필요");
                    Btn(p,text,22+i*cell,169,cell-6,52,()=>{
                        if(automatic)autoLimit=g;
                        else manualGrades^=1<<g;
                        Message();
                    },chosen,manager>=g);
                }

                Label(p,"제외할 모양   /   선택한 모양은 재료로 쓰지 않아요",24,228,w-218,44,19,Sky,true);
                Btn(p,"제외 해제",w-183,228,157,44,()=>{
                    if(automatic)autoExclusions=0;
                    else manualExclusions=0;
                    Message();
                },false,exclusions!=0);
                int cols=7, rows=(ShapesOf.Length+cols-1)/cols;
                float cw=(w-44)/cols,ch=(h-428)/rows;
                int k=0;
                foreach(var group in ShapeGroups)
                foreach(int id in group)
                {
                    bool blocked=(exclusions&(1<<id))!=0;
                    var tile=Box(p,"Filter "+id,22+k%cols*cw,282+k/cols*ch,cw-6,ch-6,blocked?Theme.Hex(0x472D3C):Card,10);
                    var hit=tile.GetComponent<Image>();hit.raycastTarget=true;
                    var button=tile.gameObject.AddComponent<Button>();button.targetGraphic=hit;
                    button.onClick.AddListener(()=>{
                        if(!tile || !tile.gameObject.activeInHierarchy)return;
                        if(automatic)autoExclusions^=1<<id;
                        else manualExclusions^=1<<id;
                        Message();
                    });
                    Mini(tile,new PuzzleBlock{shape=id},0,(cw-6)/2,(ch-6)/2,cw-26,ch-18,blocked?Theme.Coral:Sky);
                    if(blocked)
                    {
                        Edge(tile,Theme.Coral,10);
                        Ui.Icon(tile,"close",15,Theme.Coral,cw-25,4);
                    }
                    k++;
                }

                if(automatic)
                {
                    Label(p,"낮은 별부터 먼저 들어온 순서로, 같은 별 3개씩 조합해요.",24,h-142,w-48,34,19,Mint,true);
                    Label(p,"승급 확률    1성 75%   ·   2성 50%   ·   3성 20%",24,h-108,w-48,30,18,Theme.Muted);
                    Btn(p,"자동 조합 설정 저장",22,h-72,w-44,56,()=>{
                        State.autoExcluded=autoExclusions;
                        State.autoMix=autoLimit;
                        dialog=Dialog.Bag;
                        Message(autoLimit<0?"자동 조합을 껐어요":"다음 외주 수급부터 "+(autoLimit+1)+"성까지 자동 조합해요",true);
                    },false,autoLimit<=manager,true);
                }
                else
                {
                    var plan=new MixPlan(agency,manualGrades,manualExclusions);
                    string summary=plan.Total>0?MixCounts(plan.count):"같은 별의 재료가 3개 이상 있어야 해요";
                    Label(p,hint??summary,24,h-142,w-48,34,20,hint==null?Gold:Theme.Coral,true);
                    Label(p,"같은 별 3개당 결과 1개   ·   다음 화면에서 재료 수를 조절할 수 있어요.",24,h-108,w-48,30,18,Theme.Muted);
                    Btn(p,"일괄 선택    "+plan.Total+"개",22,h-72,w-44,56,()=>{
                        batch=plan;
                        Message();
                    },false,plan.Total>0,true);
                }
            }

            void BatchReview(RectTransform p,float w,float h)
            {
                Label(p,"먼저 받은 블록부터 선택했어요. 성급별 재료 수를 3개씩 조절하세요.",24,72,w-48,42,20,Sky,true);
                float row=(h-382)/4;
                for(int i=0;i<4;i++)
                {
                    int g=i,n=batch.count[g],max=batch.Available(g);
                    float y=123+row*i;
                    var tile=Box(p,"Grade "+(i+1),22,y,w-44,row-6,Card,12);
                    Label(tile,Stars(i),16,0,102,row-6,22,n>0?Gold:Theme.Disabled,true);
                    Label(tile,OddsText(g),118,0,w-467,row-6,18,Theme.Muted);
                    float mid=(row-60)/2;
                    Btn(tile,"−",w-321,mid,62,54,()=>{batch.count[g]-=3;Draw();},false,n>=3);
                    Label(tile,n+"개 / "+max+"개",w-256,0,129,row-6,20,n>0?Mint:Theme.Muted,true,TextAnchor.MiddleCenter);
                    Btn(tile,"+",w-123,mid,62,54,()=>{batch.count[g]+=3;Draw();},false,n+3<=max);
                }
                Label(p,"조합 재료",24,h-241,w-48,37,20,Theme.Ink,true);
                Label(p,batch.Total>0?MixCounts(batch.count):"선택한 재료가 없어요",24,h-200,w-48,39,23,Gold,true);
                Label(p,"총 "+batch.Total+"개 소모   →   결과 "+batch.Total/3+"개 획득",24,h-158,w-48,39,23,Mint,true);
                Label(p,"조합 후에는 되돌릴 수 없어요. 방금 나온 결과는 이번 조합에서 제외돼요.",24,h-118,w-48,36,18,Theme.Muted);
                Btn(p,"필터로",22,h-73,w*.34f,56,()=>CancelMixSelection());
                Btn(p,"조합하기   "+batch.Total/3+"회",32+w*.34f,h-73,w*.66f-54,56,FinishBatch,false,batch.Total>0,true);
            }

            void FinishBatch()
            {
                var plan=batch;
                batch=null;
                var results=new int[4];
                if(plan==null || !plan.Apply(agency,results))
                {
                    Message("보관함이 바뀌었어요. 재료를 다시 선택해 주세요.");
                    return;
                }
                picked.Clear(); inspected=null; offset=0; dialog=Dialog.Bag;
                Sfx.Play("unlock");
                Message("재료 "+plan.Total+"개 소모   /   "+MixCounts(results)+" 획득",true);
            }
        }
    }
}
