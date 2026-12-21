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
                batch=null; automatic=false; shapeScroll=null;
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

            ScrollRect shapeScroll;

            void MixView(RectTransform shade,float width,float height)
            {
                float w=Mathf.Min(width-36,batch==null?1240:806);
                float h=Mathf.Min(height-32,batch==null?1100:792);
                var p=Box(shade,"Mix sheet",(width-w)/2,(height-h)/2,w,h,Deep,21);
                Edge(p,Line,21);
                int cap=Capacity(agency), stock=Stock(State), manager=Manager(agency);
                Label(p,batch==null?"블록 조합":"일괄 조합 확인",24,9,185,49,25,Theme.Ink,true);
                string bag="공용 "+stock+" / "+cap+(stock>=cap?"   ·   수급 일시정지":"");
                Label(p,(manager<0?"매니저 미채용":Grades[manager]+" 매니저")+"   /   "+bag,
                    188,10,w-444,47,18,stock>=cap?Gold:Sky,true,TextAnchor.MiddleRight);
                if(batch==null)Btn(p,"창고 확장",w-244,10,118,48,OpenExpansion,true);
                Btn(p,"닫기",w-117,10,96,48,()=>{batch=null;CloseInventory();});
                if(batch!=null){BatchReview(p,w,h);return;}

                // The controls stay in sight while only the catalogue of shapes scrolls.
                bool wide=w>=990 && w>=h;
                float left=wide?Mathf.Clamp(.45f*w,454,550):w-40;
                float tab=(left-16)/3;
                Btn(p,"일괄 조합",20,72,tab,54,()=>{automatic=false;Message();},!automatic);
                Btn(p,"자동 조합",28+tab,72,tab,54,()=>{automatic=true;Message();},automatic);
                Btn(p,"보관함 · 직접 선택",36+2*tab,72,tab,54,()=>OpenBag(null));

                int max=automatic?Math.Min(manager,2):manager;
                int enabled=(1<<(max+1))-1;
                int grades=automatic?(1<<(autoLimit+1))-1:manualGrades;
                int excluded=automatic?autoExclusions:manualExclusions;
                Label(p,automatic?"자동 조합 범위":"재료 성급",22,138,152,40,22,Theme.Ink,true);
                string limit=manager<0?"매니저가 필요해요":automatic?"선택한 별까지   ·   4★ 보호":
                    manager==3?"4★ 선택 시 같은 성급으로 재추첨":Grades[manager]+" 매니저   ·   "+(manager+1)+"★까지 선택";
                if(manager==3)limit=$"3★ → 4★  {MixChance(agency,2)}%   ·   연속 실패 {State.sMixFailures}/3";
                Label(p,limit,176,138,left-156,40,18,Sky,false,TextAnchor.MiddleRight);
                StarChecklist(p,20,183,left,56,grades,enabled,mask=>{
                    if(automatic)
                    {
                        autoLimit=-1;
                        while(mask>0){autoLimit++;mask>>=1;}
                    }
                    else manualGrades=mask;
                    Message();
                },automatic);

                // Filters change the candidates, never the displayed agency stock.
                var held=new int[4];
                foreach(var b in State.blocks)if(b.owner<0)held[b.grade]++;
                var plan=new MixPlan(agency,grades,excluded,automatic);
                if(wide) GradeSummary(p,left,h-424,grades,enabled,held,plan);
                else
                {
                    float step=(left+6)/5;
                    var row=Box(p,"Grade stock",20,245,left,37,Theme.Hex(0x102C3C),10);
                    for(int i=0;i<=4;i++)
                        Label(row,i==0?"보유":held[i-1]+"개",i*step,0,step-6,37,18,i==0?Sky:Theme.Ink,true,TextAnchor.MiddleCenter);
                }
                float paneX=wide?left+36:20, paneY=wide?72:294;
                ShapeFilters(p,paneX,paneY,w-paneX-20,h-paneY-(wide?20:168),grades&enabled,excluded);
                MixFooter(p,left,h,plan);
            }

            void GradeSummary(RectTransform p,float width,float height,int grades,int enabled,int[] held,MixPlan plan)
            {
                var table=Box(p,"Mix estimates",20,258,width,height,Theme.Hex(0x102C3C));
                string[] labels={"성급","보유","조합 재료","승급 확률"};
                float col=width/4,step=(height-49)/4;
                for(int i=0;i<4;i++)
                {
                    Label(table,labels[i],i*col,3,col,42,18,Sky,true,TextAnchor.MiddleCenter);
                    float y=45+step*i;
                    bool allowed=(enabled&(1<<i))!=0, active=allowed && (grades&(1<<i))!=0;
                    var tint=active?Theme.Ink:Theme.Muted;
                    Box(table,"Divider",14,y,width-28,1,Line,1);
                    Label(table,(i+1)+"★",0,y,col,step,21,active?Gold:Theme.Muted,true,TextAnchor.MiddleCenter);
                    Label(table,held[i]+"개",col,y,col,step,18,Theme.Ink,true,TextAnchor.MiddleCenter);
                    if(!allowed)
                    {
                        Label(table,automatic && i==3?"자동 조합 제외":Grades[i]+" 매니저 필요",2*col,y,col*2,step,18,tint,false,TextAnchor.MiddleCenter);
                        continue;
                    }
                    Label(table,active?plan.count[i]+"개":"—",2*col,y,col,step,20,active?Mint:tint,true,TextAnchor.MiddleCenter);
                    Label(table,i==3?"재추첨":MixChance(agency,i)+"%",3*col,y,col,step,18,tint,false,TextAnchor.MiddleCenter);
                }
            }

            void ShapeFilters(RectTransform parent,float x,float y,float w,float h,int grades,int excluded)
            {
                var pane=Box(parent,"Shape exclusions",x,y,w,h,Theme.Hex(0x102C3C),16);
                var held=new int[ShapesOf.Length];
                var candidates=new int[ShapesOf.Length];
                foreach(var b in State.blocks)
                {
                    if(b.owner>=0)continue;
                    held[b.shape]++;
                    if((grades&(1<<b.grade))!=0 && Allowed(b,excluded,automatic))candidates[b.shape]++;
                }
                int blocked=0;
                foreach(var group in ShapeGroups)
                    foreach(int id in group)if((excluded&(1<<id))!=0)blocked++;
                Label(pane,"제외할 모양",18,9,133,47,22,Theme.Ink,true);
                Label(pane,blocked+" / "+ShapesOf.Length,154,9,115,47,20,blocked>0?Theme.Coral:Sky,true);
                Btn(pane,"제외 해제",w-148,9,132,47,()=>{
                    if(automatic)autoExclusions=0;
                    else manualExclusions=0;
                    Message();
                },false,blocked>0);
                Label(pane,automatic?"잠긴 블록과 퍼즐판에서 회수한 블록은 자동 조합에서 보호돼요.":
                    "보유는 보관함 전체, 대상은 필터에 맞는 잠금 해제 블록이에요.",18,58,w-36,35,17,Theme.Muted);

                // Each size starts a new section, even if the previous row has free slots.
                const float tileH=134, step=142, header=46;
                float inner=w-42;
                int cols=Mathf.Clamp((int)(inner/106),4,6);
                float pitch=inner/cols;
                float SectionHeight(int count)=>header+step*((count+cols-1)/cols);
                float fullH=8;
                foreach(var group in ShapeGroups)fullH+=SectionHeight(group.Length);
                var list=ScrollList(pane,"Shape list",14,96,w-28,h-108,fullH,ref shapeScroll);
                float top=0;
                for(int i=0;i<ShapeGroups.Length;i++)
                {
                    int[] group=ShapeGroups[i];
                    Label(list,(i+2)+"칸",5,top,50,header,20,Mint,true);
                    Box(list,"Size divider",54,top+header/2,inner-118,2,Line,1);
                    Label(list,group.Length+"종",inner-60,top,55,header,17,Theme.Muted,false,TextAnchor.MiddleRight);
                    for(int j=0;j<group.Length;j++)
                    {
                        int id=group[j];
                        float u=(j%cols)*pitch+3;
                        float v=top+header+(j/cols)*step;
                        ShapeFilterTile(list,id,u,v,pitch-7,tileH,held[id],candidates[id],(excluded&(1<<id))!=0);
                    }
                    top+=SectionHeight(group.Length);
                }
            }

            void ShapeFilterTile(RectTransform list,int id,float x,float y,float w,float h,int held,int candidates,bool blocked)
            {
                var tile=Box(list,"Filter "+id,x,y,w,h,blocked?Theme.Hex(0x472D3C):Card,12);
                Edge(tile,blocked?Theme.Coral:Line,12,blocked?2:1);
                var hit=tile.GetComponent<Image>();hit.raycastTarget=true;
                var button=tile.gameObject.AddComponent<Button>();button.targetGraphic=hit;
                button.onClick.AddListener(()=>{
                    if(!tile || !tile.gameObject.activeInHierarchy)return;
                    if(automatic)autoExclusions^=1<<id;
                    else manualExclusions^=1<<id;
                    Message();
                });
                Mini(tile,new PuzzleBlock{shape=id},0,w/2,46,80,80,blocked?Theme.Coral:Sky);
                if(blocked)Ui.Icon(tile,"close",18,Theme.Coral,w-24,5);
                Label(tile,"보유 "+held+"개",3,h-50,w-6,24,17,held>0?Gold:Theme.Muted,true,TextAnchor.MiddleCenter);
                Label(tile,blocked?"제외":"대상 "+candidates+"개",3,h-27,w-6,23,16,
                    blocked?Theme.Coral:candidates>0?Mint:Theme.Muted,true,TextAnchor.MiddleCenter);
            }

            void MixFooter(RectTransform p,float w,float h,MixPlan plan)
            {
                if(automatic)
                {
                    string summary=autoLimit<0?"자동 조합 꺼짐":"다음 수급부터  "+(autoLimit+1)+"★까지 자동 조합";
                    Label(p,summary,22,h-150,w-4,35,21,Mint,true);
                    Label(p,"낮은 별부터 먼저 받은 순으로 3개씩 조합해요.",22,h-114,w-4,32,18,Theme.Muted);
                    Btn(p,"자동 조합 설정 저장",20,h-76,w,56,()=>{
                        State.autoExcluded=autoExclusions;
                        State.autoMix=autoLimit;
                        dialog=Dialog.Bag;
                        Message(autoLimit<0?"자동 조합을 껐어요":"다음 외주 수급부터 "+(autoLimit+1)+"성까지 자동 조합해요",true);
                    },false,autoLimit<=Manager(agency),true);
                }
                else
                {
                    string summary=manualGrades==0?"조합할 성급을 선택하세요":plan.Total>0?MixCounts(plan.count):"같은 별의 재료가 3개 이상 있어야 해요";
                    Label(p,hint??summary,22,h-150,w-4,35,20,hint==null?Gold:Theme.Coral,true);
                    Label(p,"잠금·장착 블록은 보호돼요. 다음 화면에서 수량을 조절하세요.",22,h-114,w-4,32,18,Theme.Muted);
                    Btn(p,"일괄 선택    "+plan.Total+"개",20,h-76,w,56,()=>{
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
                var results=new List<PuzzleBlock>();
                if(plan==null || !plan.Apply(agency,results))
                {
                    Message("보관함이 바뀌었어요. 재료를 다시 선택해 주세요.");
                    return;
                }
                ShowMixResult(plan.count,results);
            }
        }
    }
}
