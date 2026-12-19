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
            enum Dialog { None, Bag, Mix, Sell, Effects, Encore, Manager }
            Dialog dialog;
            int offset;
            readonly List<PuzzleBlock> picked=new List<PuzzleBlock>(3);
            PuzzleBlock inspected;

            void Inventory(RectTransform p,float w,float h)
            {
                var on=new List<PuzzleBlock>();
                var bag=new List<PuzzleBlock>();
                var space=new bool?[ShapesOf.Length];
                foreach (var b in State.blocks) {
                    if (b.owner==artist.id && b.board==rank) on.Add(b);
                    else if (Eligible(artist,b) && (space[b.shape]??=grid.HasSpace(b))) bag.Add(b);
                }
                var visible=equipped?on:bag;
                float half=(w-26)*.5f;
                void Filter(bool onlyOn) { equipped=onlyOn; start=0; Select(null); }
                Btn(p,"사용 가능 "+bag.Count,10,10,half,46,()=>Filter(false),!equipped);
                Btn(p,"장착 "+on.Count,16+half,10,half,46,()=>Filter(true),equipped);
                int columns=Mathf.Clamp((int)((w-16)/83),3,5);
                float deck=h-376;
                int rows=Mathf.Clamp((int)(deck/72),2,5);
                int per=columns*rows;
                start=Mathf.Clamp(start/per,0,Math.Max(0,(visible.Count-1)/per))*per;
                float cw=(w-14)/columns,ch=deck/rows;
                for (int i=start;i<Math.Min(start+per,visible.Count);i++) {
                    var block=visible[i];
                    int k=i-start;
                    var tile=Tile(p,block,10+k%columns*cw,63+k/columns*ch,cw-6,ch-6,block==selected);
                    Attach(tile,block,0);
                }
                if (visible.Count==0)
                    Label(p,equipped?"이 판에 장착한 블록이 없어요":"이 판에 놓을 수 있는 블록이 없어요",
                        13,64,w-26,deck,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                float y=64+deck;
                Btn(p,"‹",10,y,54,42,()=>{start-=per;Draw();},false,start>0);
                Btn(p,"›",w-64,y,54,42,()=>{start+=per;Draw();},false,start+per<visible.Count);
                Label(p,(start/per+1)+"  /  "+Math.Max(1,(visible.Count+per-1)/per),66,y,w-132,42,18,Theme.Muted,
                    true,TextAnchor.MiddleCenter);
                timer=Label(p,Timer(),10,y+43,w-20,34,17,Theme.Muted,false,TextAnchor.MiddleCenter);
                Btn(p,"보관함 · 조합",10,y+79,w-20,45,()=>OpenBag(null));
                Completion(p,w,y+132);
                y+=217;
                if (selected==null) {
                    Label(p,"블록을 눌러 능력치 확인",10,y,w-20,82,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                } else {
                    Label(p,Details(selected),11,y,w-22,36,18,Color.white,true,TextAnchor.MiddleCenter);
                    bool onBoard=selected.owner>=0;
                    Btn(p,selected.locked?"잠금 해제":"잠금",10,y+38,half,45,()=>{
                        selected.locked=!selected.locked;State.revision++;
                        Pick(selected.locked && !onBoard?null:selected);
                        Message(null,true);
                    });
                    Btn(p,onBoard?"회수":"조합",16+half,y+38,half,45,()=>{
                        if (!onBoard) {OpenBag(selected);return;}
                        removing=true;target=0;Message();
                    },removing,Editable);
                }
            }

            string Details(PuzzleBlock b) => Sessions[b.session]+"  ·  "+Effects[b.trait]+"  ·  +"+
                grid.BasePay(b).ToString("0.##")+"원/분";
            RectTransform Tile(Transform p,PuzzleBlock b,float x,float y,float w,float h,bool active)
            {
                var tile=Box(p,"Block "+b.uid,x,y,w,h,active?Line:Card,10);
                if (active) Edge(tile,Mint,10);
                Mini(tile,b,b==selected?turn:b.turn,w*.5f,h*.38f,w-18,h-33);
                Label(tile,Stars(b.grade),3,h-26,w-6,23,17,Gold,true,TextAnchor.MiddleCenter);
                if (b.locked) Ui.Place(Ui.Icon(tile,"lock",16,Theme.Ink).rectTransform,w-19,4,16,16);
                return tile;
            }
            static void Mini(Transform p,PuzzleBlock b,int t,float cx,float cy,float w,float h)
            {
                int lo=0,hi=0,bottom=0;
                var shape=Shape(b,t);
                foreach(int d in shape) {
                    lo=Math.Min(lo,Col(d));hi=Math.Max(hi,Col(d));bottom=Math.Max(bottom,Row(d));
                }
                float side=Mathf.Min(25,Mathf.Min(w/(hi-lo+1),h/(bottom+1)));
                foreach (int d in shape)
                    Box(p,"Square",cx+(Col(d)-(hi+lo+1)*.5f)*side,cy+(Row(d)-(bottom+1)*.5f)*side,
                        side-1,side-1,Ink[b.trait],3);
            }

            void OpenBag(PuzzleBlock first)
            {
                picked.Clear(); inspected=first; offset=0;
                if (first!=null) picked.Add(first);
                Pick(null);dialog=Dialog.Bag;Draw();
            }
            void Overlay(float w,float h)
            {
                var shade=Box(page,"Modal",0,0,w,h,Theme.Alpha(Theme.Track,.82f));
                shade.GetComponent<Image>().raycastTarget=true;
                const float mw=648,mh=618;
                var p=Box(shade,"Dialog",(w-mw)/2,(h-mh)/2,mw,mh,Deep,20);
                Edge(p,Line,20);
                Btn(p,"닫기",mw-115,15,94,49,()=>{dialog=Dialog.None;Message();});
                string title=dialog switch {
                    Dialog.Bag=>"공용 보관함 · 조합",Dialog.Mix=>"블록 조합",Dialog.Sell=>"블록 판매",
                    Dialog.Manager=>"매니저 설정",Dialog.Encore=>"완성 보상 선택",_=>"해금한 판 전체 효과"
                };
                Label(p,title,24,12,392,56,27,Theme.Ink,true);
                if (dialog==Dialog.Encore || dialog==Dialog.Effects) { EffectsView(p);return; }
                if (dialog==Dialog.Manager) { ManagerView(p);return; }
                bool InBag(PuzzleBlock b) => b!=null && b.owner<0 && State.blocks.Contains(b);
                if (!InBag(inspected)) inspected=null;
                if (picked.RemoveAll(b=>!InBag(b)||b.locked)>0 || (dialog==Dialog.Sell && inspected==null)) {
                    dialog=Dialog.Bag; hint="보관함이 변경됐어요. 재료를 다시 확인해 주세요";
                }
                if (dialog==Dialog.Bag) Bag(p);
                else Review(p);
            }

            void Bag(RectTransform p)
            {
                var blocks=State.blocks.FindAll(b=>b.owner<0);
                blocks.Reverse();
                const int per=12;
                offset=Mathf.Clamp(offset,0,Math.Max(0,(blocks.Count-1)/per)*per);
                Label(p,Timer(),24,71,352,40,19,Theme.Muted);
                Btn(p,"매니저",380,68,103,46,()=>{dialog=Dialog.Manager;Message();});
                Btn(p,"‹",493,68,61,46,()=>{offset-=per;Draw();},false,offset>0);
                Btn(p,"›",563,68,61,46,()=>{offset+=per;Draw();},false,offset+per<blocks.Count);
                for (int i=offset;i<Math.Min(blocks.Count,offset+per);i++) {
                    var b=blocks[i];
                    int k=i-offset;
                    var tile=Tile(p,b,24+k%6*101,126+k/6*104,94,97,picked.Contains(b));
                    if (inspected==b) Edge(tile,Gold,10,2,-2);
                    var image=tile.GetComponent<Image>(); image.raycastTarget=true;
                    var button=tile.gameObject.AddComponent<Button>();button.targetGraphic=image;
                    button.onClick.AddListener(()=>{
                        inspected=b;
                        if (b.locked) {Message("잠금 해제 후 조합할 수 있어요");return;}
                        if (!picked.Remove(b)) {
                            if (picked.Count>0 && picked[0].grade!=b.grade) picked.Clear();
                            if (picked.Count==3) { Message("재료 3개를 골랐어요. 다시 누르면 선택을 취소해요");return; }
                            picked.Add(b);
                        }
                        Message();
                    });
                }
                if (blocks.Count==0) Label(p,"보관 중인 블록이 없어요",24,153,600,134,21,Theme.Muted,false,TextAnchor.MiddleCenter);
                Label(p,inspected==null?"같은 별 개수의 블록 세 개를 선택하세요":
                    Stars(inspected.grade)+"   "+Details(inspected)+"   ·   "+Skills[inspected.grade]+" 이상",24,342,600,42,20,Theme.Ink,true);
                int g=picked.Count>0?picked[0].grade:-1;
                bool can=g>=0 && Manager(agency)>=g;
                Label(p,"조합 재료   "+picked.Count+" / 3     "+(g<0?"":can?OddsText(g):Grades[g]+" 이상 매니저 필요"),
                    24,392,598,49,21,Gold,true);
                Label(p,hint??"잠금 및 장착 중인 블록은 조합할 수 없어요",24,442,600,66,18,Sky);
                Btn(p,inspected!=null && inspected.locked?"잠금 해제":"잠금",24,530,138,62,()=>{
                    inspected.locked=!inspected.locked;picked.Remove(inspected);State.revision++;Message(null,true);
                },false,inspected!=null);
                Btn(p,"판매",172,530,126,62,()=>{dialog=Dialog.Sell;Draw();},false,inspected!=null && !inspected.locked);
                Btn(p,"초기화",308,530,126,62,()=>{picked.Clear();inspected=null;Message();});
                Btn(p,"조합",444,530,180,62,()=>{dialog=Dialog.Mix;Draw();},false,can && picked.Count==3,true);
            }
            static string OddsText(int grade) => grade==3?"4성 재추첨":(grade+2)+"성 "+Odds[grade]+"%   ·   "+
                (grade+1)+"성 "+(100-Odds[grade])+"%";
            void Review(RectTransform p)
            {
                bool sell=dialog==Dialog.Sell;
                if (sell) Tile(p,inspected,249,146,150,150,false);
                else for(int j=0;j<3;j++) Tile(p,picked[j],79+170*j,146,150,150,false);
                Label(p,sell?"판매 금액  "+Price(inspected).ToString("N0")+"원":OddsText(picked[0].grade),
                    24,330,600,56,24,Gold,true,TextAnchor.MiddleCenter);
                Label(p,"확정하면 표시된 블록을 되돌릴 수 없어요",24,393,600,48,19,Theme.Ink,false,TextAnchor.MiddleCenter);
                Btn(p,"취소",24,520,295,64,()=>{dialog=Dialog.Bag;Message();});
                Btn(p,sell?"판매 확정":"조합 확정",329,520,295,64,()=>{
                    dialog=Dialog.Bag;
                    if (sell) {
                        if (!Sell(agency,inspected)) {Message("판매 조건을 확인해 주세요");return;}
                        picked.Remove(inspected);
                        string s=Price(inspected).ToString("N0")+"원을 받았어요";inspected=null;
                        Sfx.Play("coin_gain");Message(s,true);
                    } else {
                        var b=Combine(agency,picked[0].grade,picked[0],picked.ToArray());
                        if (b==null) {Message("조합 재료를 다시 확인해 주세요");return;}
                        picked.Clear(); inspected=b;offset=0;
                        Sfx.Play("unlock");Message(Stars(b.grade)+"  "+Sessions[b.session]+" 블록을 얻었어요",true);
                    }
                },false,true,true);
            }

            void ManagerView(RectTransform p)
            {
                int m=Manager(agency);
                Label(p,m<0?"매니저를 먼저 영입해 주세요":Grades[m]+" 매니저    ·    "+Interval(agency)+"초마다 외주 1개",
                    24,96,600,50,24,Mint,true);
                Label(p,"블록 자동 조합",24,184,600,49,23,Theme.Ink,true);
                for (int i=-1;i<=2;i++) {
                    int g=i;
                    Btn(p,i<0?"끔":i==0?"1성":"1~"+(1+i)+"성",24+(i+1)*152,248,144,60,()=>{
                        State.autoMix=g; Message(null,true);
                    },State.autoMix==i,m>=i);
                }
                Label(p,"외주가 도착하면 설정한 범위에서 같은 별 개수의 미장착 블록 3개를 조합해요.\n\n승급 확률    1성 75%   ·   2성 50%   ·   3성 20%\n잠긴 블록과 4성 블록은 자동 조합에서 제외돼요.",
                    24,322,600,166,20,Sky);
                Btn(p,"보관함으로",24,524,600,62,()=>{dialog=Dialog.Bag;Draw();});
            }

            void EffectsView(RectTransform p)
            {
                if (dialog==Dialog.Encore) {
                    Label(p,Stars(grid.minimum)+"   최저 등급으로 한 구역의 효과를 "+(100*grid.multiplier).ToString("0")+"% 강화해요",
                        24,87,600,52,20,Gold,true);
                    for (int i=0;i<4;i++) {
                        int k=i;
                        double raw=Union(grid,i);
                        Btn(p,Effects[i]+"   "+raw.ToString("0.##")+"%   →   "+
                            (raw*(1+grid.multiplier)).ToString("0.##")+"%",
                            24,157+i*82,600,68,()=>{
                                State.encore[Encore]=k;State.revision++;dialog=Dialog.None;Message("완성 효과를 적용했어요",true);
                            },Reward==i,grid.Complete);
                    }
                } else {
                    var totals=Stats(agency,artist);
                    Label(p,artist.name+"    ·    분당 기본 보수  "+totals.pay.ToString("N0")+"원",24,80,600,63,24,Color.white,true);
                    for(int i=0;i<5;i++) {
                        Box(p,"Color key",24,166+i*45,18,18,Ink[i],5);
                        Label(p,i==2?"훈련비 절감":Effects[i],57,151+i*45,334,46,21,Sky,true);
                        Label(p,"+"+(totals.bonus[i]*100).ToString("0.##")+"%",413,151+i*45,210,46,22,Sky,true,TextAnchor.MiddleRight);
                    }
                    Label(p,"판에 놓인 블록에서 기본 보수를 얻어요. 색이 맞으면 유니온 점수가 두 배가 돼요. 운은 ×2 칸마다 1% 상승해요.\n\n모두 채우면 가장 낮은 별 개수에 따라 한 구역이 강화돼요.\n1성 15%   ·   2성 25%   ·   3성 35%   ·   4성 45%",
                        24,399,600,190,19,Gold);
                }
            }
        }
    }
}
