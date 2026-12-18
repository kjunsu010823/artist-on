using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            int lastTimer = -1;
            void Inspector(RectTransform parent,float width,float height)
            {
                float scale=Mathf.Min(1,Mathf.Min(width/482f,height/506f));
                float w=width/scale-28, h=height/scale;
                var p=Ui.Place(Ui.Node(parent,"Controls"),14*scale,0,w,h);
                p.localScale=Vector3.one*scale;
                float third=(w-12)/3;
                for(int i=0;i<3;i++){
                    int t=i;
                    Btn(p,i==0?"보관함":i==1?"매니저":"효과",i*(third+6),10,third,49,
                            ()=>{tab=t;hint=null;confirm=0;Draw();},tab==t);
                }
                if(tab==1) ManagerView(p,w,h);
                else if(tab==2) EffectsView(p,w,h);
                else Inventory(p,w,h);
            }

            void Inventory(RectTransform p,float w,float h)
            {
                var bag=State.blocks.FindAll(b=>b.owner<0);
                bag.Reverse();
                start=Mathf.Clamp(start,0,Math.Max(0,(bag.Count-1)/PerPage*PerPage));
                timer=TextAt(p,Timer(),0,67,w-127,45,19,Theme.Muted);
                Btn(p,"‹",w-119,65,56,46,()=>{start-=PerPage;Draw();},false,start>0);
                Btn(p,"›",w-56,65,56,46,()=>{start+=PerPage;Draw();},false,start+PerPage<bag.Count);
                float q=(w-18)/PerPage;
                float card=Mathf.Clamp(h-385,119,170);
                if(bag.Count==0)
                    TextAt(p,"보관 중인 계약이 없어요",0,118,w,card,22,Theme.Muted,false,TextAnchor.MiddleCenter);
                for(int i=start;i<Math.Min(start+PerPage,bag.Count);i++)
                {
                    var block=bag[i];
                    bool active=selected==block;
                    var tile=Box(p,"Contract "+block.uid,(i-start)*(q+6),119,q,card,
                        active?Color.Lerp(Theme.Track,Ink[block.trait],.24f):Theme.Raised,10);
                    if(active)Ui.Fill(Ui.Shape(tile,"Outline",Shapes.Ring(10,2),Ink[block.trait]).rectTransform);
                    bool pending=i==0 && bag.Count>Capacity(agency);
                    bool eligible=artist.Skill(block.session)>=block.grade;
                    TextAt(tile,Grades[block.grade]+" "+Sessions[block.session],2,5,q-4,25,18,
                        eligible?Theme.Ink:Theme.Muted,true,TextAnchor.MiddleCenter);
                    Mini(tile,block,active?turn:block.turn,q*.5f,card*.51f,q-18,card-63);
                    string tag=block.locked?"잠금":pending?"새 제안":eligible?Effects[block.trait]:Skills[block.grade]+" 필요";
                    TextAt(tile,tag,2,card-30,q-4,26,17,Ink[block.trait],true,TextAnchor.MiddleCenter);
                    Hit(tile,()=>Select(active?null:block));
                }

                float y=121+card;
                string line=selected==null?"블록을 선택하면 가능한 위치가 +로 표시돼요" :
                    "#"+selected.uid+"    "+Grades[selected.grade]+" "+Sessions[selected.session]+"   ·   "+
                    Count(selected)+"칸   ·   "+Effects[selected.trait]+(selected.locked?"   ·   잠금":"");
                if(selected!=null && selected.owner>=0) {
                    Mini(p,selected,turn,41,y+30,76,54);
                    TextAt(p,line,94,y,w-96,57,20,Theme.Ink,true);
                } else TextAt(p,line,0,y,w,57,20,Theme.Ink,true,TextAnchor.MiddleCenter);
                float third=(w-12)/3;
                bool editable=selected!=null && !selected.locked;
                if(confirm>0 && selected!=null) {
                    string copy;
                    if(confirm==1) copy="계약 #"+selected.uid+" 판매  +"+Price(selected).ToString("N0")+"원";
                    else {
                        var parts=Ingredients(State,selected.grade,selected);
                        if(parts==null) { confirm=0;Message("같은 등급의 잠금 해제 계약 3개가 필요해요");return; }
                        copy="#"+parts[0].uid+"  #"+parts[1].uid+"  #"+parts[2].uid+" 소모    "+
                            (selected.grade==3?"S 재추첨":"승급 "+Odds[selected.grade]+"%  ·  동급 "+(100-Odds[selected.grade])+"%");
                    }
                    TextAt(p,copy,0,h-188,w,60,21,Theme.Amber,true,TextAnchor.MiddleCenter);
                    TextAt(p,"확정하면 소모한 계약을 되돌릴 수 없어요",0,h-134,w,43,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                    Btn(p,"취소",0,h-77,(w-8)/2,59,()=>Message(null));
                    Btn(p,confirm==1?"판매 확정":"합성 확정",(w+8)/2,h-77,(w-8)/2,59,FinalizeAction,false,true,true);
                    return;
                }
                Btn(p,"회전",0,h-204,third,52,()=>{turn=Rotate(turn);Draw();},false,editable);
                Btn(p,"반전",third+6,h-204,third,52,()=>{turn=Mirror(turn);Draw();},false,editable);
                Btn(p,"배치 확정",2*(third+6),h-204,third,52,Commit,false,editable&&target>0,true);
                if(selected!=null) {
                    bool on=selected.owner>=0;
                    Btn(p,selected.locked?"잠금 해제":"잠금",0,h-143,third,52,()=>{
                        selected.locked=!selected.locked;
                        State.revision++; Message(selected.locked?"자동 배치와 합성에서 제외돼요":"잠금을 해제했어요",true);
                    },selected.locked);
                    Btn(p,on?"회수":"판매",third+6,h-143,third,52,()=>{
                        if(!on){Confirm(1);return;}
                        if(!Recall(agency,selected)){Message("보관함에 빈자리가 필요해요");return;}
                        selected=null;target=0;Message("보관함으로 회수했어요",true);
                    },false,editable);
                    Btn(p,on?"선택 해제":"합성",2*(third+6),h-143,third,52,()=>{
                        if(on){Select(null);return;}
                        if(Manager(agency)<selected.grade){Message(Grades[selected.grade]+" 이상 매니저가 필요해요");return;}
                        if(Ingredients(State,selected.grade,selected)==null){Message("잠그지 않은 동급 계약 3개가 필요해요");return;}
                        Confirm(2);
                    },false,on||editable);
                } else {
                    Btn(p,"이 판 자동 배치",0,h-143,third*2+6,52,AutoNow,false,Manager(agency)>=0,true);
                    Btn(p,"효과 보기",2*(third+6),h-143,third,52,()=>{tab=2;Draw();});
                }
                TextAt(p,hint??(grid.Complete?"판 아래의 구역을 눌러 앙코르를 바꿔 보세요":"판의 블록을 누르면 옮기거나 회수할 수 있어요"),
                       0,h-78,w,58,19,Theme.Teal,false,TextAnchor.MiddleCenter);
            }

            void Confirm(int mode) {confirm=mode;checkVersion=State.revision;Draw();}
            void FinalizeAction() {
                if (checkVersion!=State.revision) {Message("보관함이 변경됐어요. 다시 선택해 주세요");return;}
                if(confirm==1){
                    if(!Sell(agency,selected)){Message("판매할 수 없어요");return;}
                    string text=Price(selected).ToString("N0")+"원을 받았어요";
                    selected=null;target=0;Message(text,true);
                } else if(confirm==2) {
                    var outcome=Combine(agency,selected.grade,selected);
                    if(outcome==null){Message("합성 조건을 확인해 주세요");return;}
                    selected=outcome;target=turn=start=0;
                    Message(Grades[outcome.grade]+" "+Sessions[outcome.session]+" 계약을 받았어요",true);
                }
            }
            static void Mini(Transform p,PuzzleBlock block,int t,float cx,float cy,float w,float h)
            {
                int lo=0,hi=0,height=0;
                var points=Shape(block,t);
                foreach(int d in points){
                    int y=(d+Step/2)/Step, x=d-y*Step;
                    lo=Math.Min(lo,x);hi=Math.Max(hi,x);height=Math.Max(height,y);
                }
                float side=Mathf.Min(23,Mathf.Min(w/(hi-lo+1),h/(height+1)));
                foreach(int d in points) {
                    int y=(d+Step/2)/Step, x=d-y*Step;
                    Box(p,"Square",cx+(x-(hi+lo+1)*.5f)*side,cy+(y-(height+1)*.5f)*side,
                        side-2,side-2,Ink[block.trait],3);
                }
            }

            void AutoNow(){
                if(Manager(agency)<0) return;
                int n=AutoBoard(State,artist,rank);
                selected=null;target=tab=0;
                Message(n>0?n+"개를 배치했어요":"자격과 빈칸에 맞는 보류 계약이 없어요",n>0);
            }
            void ManagerView(RectTransform p,float w,float h)
            {
                int m=Manager(agency);
                bool has=m>=0, assigned=State.autoArtist==artist.id;
                string title=has?Grades[m]+" 매니저    "+(Interval(agency)/60f).ToString("0.#")+"분마다 수주":"매니저 영입 후 자동화가 열려요";
                TextAt(p,title,0,68,w,44,24,Theme.Ink,true);
                TextAt(p,Senior(agency)?"S급 4건 중 3건을 전문 세션에 맞춰요":"자격에 맞는 새 계약을 낮은 판부터 채워요",0,116,w,39,18,Theme.Muted);
                Btn(p,assigned?"자동 배치 끄기":artist.name+" 우선 배치",0,163,w,54,()=>{
                    State.autoArtist=assigned?-1:artist.id;
                    Message(assigned?"자동 배치를 껐어요":"배치할 수 없으면 다른 멤버에게 넘겨요",true);
                },assigned,has);
                var x=Member(agency,State.autoArtist);
                TextAt(p,x!=null?"현재 우선 배치  ·  "+x.name+" → 다른 멤버":"현재 자동 배치 꺼짐",0,223,w,38,19,Theme.Teal);
                TextAt(p,"자동 합성할 재료 등급",0,270,w,35,22,Theme.Ink,true);
                for(int i=-1;i<=2;i++){
                    int g=i;
                    Btn(p,i<0?"끔":i==0?"C":"C~"+Grades[i],(i+1)*(w+6)/4,312,(w-18)/4,52,()=>{
                        State.autoMix=g;
                        Message(g<0?"자동 합성을 껐어요":"수주마다 동급 3개를 자동 합성해요",true);
                    },State.autoMix==g,has&&g<=m);
                }
                TextAt(p,"동급 3개당 승급 확률   C 75%  ·  B 50%  ·  A 20%\n잠금과 배치 중인 블록은 제외해요. S는 수동 재추첨만 가능해요.",
                    0,373,w,72,18,Theme.Muted);
                TextAt(p,hint??Timer(),0,h-55,w,46,19,Theme.Teal);
            }

            void EffectsView(RectTransform p,float w,float h)
            {
                var totals=Stats(agency,artist);
                TextAt(p,artist.name+"   ·   열린 판 합계",0,72,w,45,23,Theme.Ink,true);
                TextAt(p,"외주 기초액    "+totals.pay.ToString("N0")+"원 / 분",0,119,w,38,21,Theme.Muted);
                for(int i=0;i<5;i++){
                    TextAt(p,Effects[i],0,163+i*41,w*.4f,38,21,Ink[i],true);
                    TextAt(p,(i==2?"−":"+")+(totals.bonus[i]*100).ToString("0.##")+"%",w*.4f,163+i*41,w*.6f,38,22,
                        Theme.Ink,true,TextAnchor.MiddleRight);
                }
                TextAt(p,"구역과 특성이 맞으면 2점, 다르면 1점이에요. ★ 칸은 2배로 계산하고 운 블록은 ★마다 운이 1% 늘어요.\n\n완성하면 한 구역을 강화해요. 최저 등급 C · B · A · S에 따라 15 · 25 · 35 · 45%를 더해요.",
                    0,378,w,h-385,18,Theme.Muted);
            }
        }
    }
}
