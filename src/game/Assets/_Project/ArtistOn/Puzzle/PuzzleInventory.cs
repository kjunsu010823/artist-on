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
            enum Dialog { None, Bag, Mix, Sell, Effects, Encore, Manager, CompletionInfo, RecallAll }
            Dialog dialog;
            ScrollRect inventoryScroll, bagScroll;
            RectTransform modal, blockCard;
            int bagGrades=15;
            readonly List<PuzzleBlock> picked=new List<PuzzleBlock>(3);
            PuzzleBlock inspected;

            void Inventory(RectTransform p,float w,float h)
            {
                var on=new List<PuzzleBlock>();
                var bag=new List<PuzzleBlock>();
                var space=new bool?[ShapesOf.Length];
                foreach (var b in State.blocks) {
                    if (OnThisBoard(b)) on.Add(b);
                    else if (Eligible(artist,b) && (space[b.shape]??=grid.HasSpace(b))) bag.Add(b);
                }
                var visible=equipped?on:bag;
                float half=(w-26)*.5f;
                void Filter(bool onlyOn) { equipped=onlyOn; inventoryScroll=null; Select(null); }
                Btn(p,"사용 가능 "+bag.Count,10,10,half,46,()=>Filter(false),!equipped);
                Btn(p,"장착 "+on.Count,16+half,10,half,46,()=>Filter(true),equipped);
                float y=h-268;
                BlockGroups(p,visible,10,62,w-20,y-66,false,ref inventoryScroll);
                timer=Label(p,Timer(),10,y,w-20,34,17,Theme.Muted,false,TextAnchor.MiddleCenter);
                if (IsFull(agency))
                    Btn(p,"보관함 가득 참  ·  조합하기  ›",10,y+36,w-20,45,OpenMix,false,true,true);
                else Btn(p,"보관함 · 조합",10,y+36,w-20,45,()=>OpenBag(null));
                blockCard=null;
                UpdateBlockCard();
            }

            // Refresh only the footer while the captured pointer still belongs to the list.
            void UpdateBlockCard()
            {
                Dispose(blockCard);
                float w=inventory.rect.width,half=(w-26)*.5f;
                var p=blockCard=Ui.Place(Ui.Node(inventory,"Block details"),0,inventory.rect.height-179,w,179);
                if (selected==null) {
                    Completion(p,w,0);
                    Label(p,"블록을 누르면 능력치가 보여요",10,88,w-20,34,18,Theme.Ink,true,TextAnchor.MiddleCenter);
                    Label(p,"0.4초간 꾹 누른 뒤 끌어 보세요",10,122,w-20,34,17,Sky,false,TextAnchor.MiddleCenter);
                    return;
                }
                var b=selected;
                bool onBoard=b.owner>=0;
                Btn(p,b.locked?"잠금 해제":"잠금",10,0,half,45,()=>{
                    b.locked=!b.locked;State.revision++;
                    Pick(b.locked && !onBoard?null:b);
                    Message(null,true);
                });
                Btn(p,onBoard?"회수":"조합",16+half,0,half,45,()=>{
                    if (!onBoard) {OpenBag(b);return;}
                    removing=true;target=NoSlot;Message();
                },removing,Editable);

                var panel=Box(p,"Block attributes",10,53,w-20,116,Theme.Hex(0x112F40),12);
                Edge(panel,Line,12);
                Tile(panel,b,6,6,90,104,false);
                float inner=w-138;
                Label(panel,"퍼즐 능력치",106,5,inner*.60f,30,18,Theme.Ink,true);
                Label(panel,Sessions[b.session],106+inner*.60f,5,inner*.40f,30,16,Sky,true,TextAnchor.MiddleRight);
                Box(panel,"Rule",106,37,inner,1,Line,1);
                Label(panel,"분당 보수",106,40,inner*.47f,32,17,Theme.Ink);
                Label(panel,"+"+grid.BasePay(b).ToString("#,0.##")+"원",106+inner*.47f,40,inner*.53f,32,18,Mint,true,TextAnchor.MiddleRight);
                Box(panel,"Union marker",106,84,10,12,Ink[b.trait],3);
                Label(panel,b.trait==4?"운 · ×2 칸":Effects[b.trait]+" 구역",122,74,inner-67,32,17,Theme.Ink);
                Label(panel,b.trait==4?"+1%":"×2",106+inner-53,74,53,32,19,Ink[b.trait],true,TextAnchor.MiddleRight);
            }

            // Sort a view-local list. The shared inventory keeps its original acquisition order.
            void BlockGroups(RectTransform parent,List<PuzzleBlock> blocks,float x,float y,float w,float h,
                bool manual,ref ScrollRect scroll)
            {
                if(blocks.Count==0)
                {
                    string empty=manual?(bagGrades==0?"표시할 성급을 선택하세요":"조건에 맞는 블록이 없어요"):
                        equipped?"이 판에 장착한 블록이 없어요":"이 판에 놓을 수 있는 블록이 없어요";
                    Label(parent,empty,x+4,y,w-8,h,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                    scroll=null;
                    return;
                }
                // The board prioritizes stars. Only the mixing catalogue groups by size.
                int Group(PuzzleBlock b)=>manual?Count(b)-2:3-b.grade;
                blocks.Sort((a,b)=>{
                    int order=Group(a).CompareTo(Group(b));
                    if(order==0)order=b.grade.CompareTo(a.grade);
                    if(order==0)order=a.shape.CompareTo(b.shape);
                    return order==0?a.uid.CompareTo(b.uid):order;
                });
                int[] counts=new int[4];
                foreach(var block in blocks)counts[Group(block)]++;
                const float gap=8,header=36,tileH=112;
                float inner=w-14;
                int columns=Mathf.Max(3,Mathf.FloorToInt((inner+gap)/(manual?110:96)));
                float tileW=(inner+gap)/columns-gap;
                float height=0;
                foreach(int size in counts)
                    if(size>0)height+=header+((size+columns-1)/columns)*(tileH+gap);
                var list=ScrollList(parent,manual?"Bag blocks":"Inventory blocks",x,y,w,h,height,ref scroll);
                int index=0;
                float top=0;
                for(int group=0;group<counts.Length;group++)
                {
                    int count=counts[group];
                    if(count==0)continue;
                    Label(list,manual?(group+2)+"칸":(4-group)+"★",2,top,52,header,18,manual?Sky:Gold,true);
                    Box(list,"Group rule",49,top+header/2,inner-114,2,Line,1);
                    Label(list,count+"개",inner-61,top,59,header,16,Theme.Muted,true,TextAnchor.MiddleRight);
                    top+=header;
                    for(int i=0;i<count;i++)
                    {
                        var block=blocks[index++];
                        bool active=manual?picked.Contains(block):block==selected;
                        var tile=Tile(list,block,(i%columns)*(tileW+gap),top+(i/columns)*(tileH+gap),tileW,tileH,active);
                        if(!manual){Attach(tile,block,0);continue;}
                        if(inspected==block)Edge(tile,Gold,10,2,1);
                        if(active)Ui.Icon(tile,"check",18,Mint,5,5);
                        BagClick(tile,()=>ChooseIngredient(block));
                    }
                    top+=((count+columns-1)/columns)*(tileH+gap);
                }
            }

            string Details(PuzzleBlock b) => Sessions[b.session]+"  ·  "+Effects[b.trait]+"  ·  +"+
                grid.BasePay(b).ToString("0.##")+"원/분";
            RectTransform Tile(Transform p,PuzzleBlock b,float x,float y,float w,float h,bool active)
            {
                var tile=Box(p,"Block "+b.uid,x,y,w,h,active?Line:Card,10);
                if (active) Edge(tile,Mint,10);
                float side=Mathf.Min(80,w-2,h-30);
                Mini(tile,b,b==selected?turn:b.turn,w*.5f,(h-24)*.5f,side,side);
                Label(tile,Stars(b.grade),3,h-26,w-6,23,17,Gold,true,TextAnchor.MiddleCenter);
                if (b.locked) Ui.Place(Ui.Icon(tile,"lock",16,Theme.Ink).rectTransform,w-19,4,16,16);
                else if(b.heldForLayout) Label(tile,"회수",w-38,1,36,20,13,Sky,true,TextAnchor.MiddleCenter);
                return tile;
            }
            static void Mini(Transform p,PuzzleBlock b,int t,float cx,float cy,float w,float h,Color? tint=null)
            {
                float side=Mathf.Max(2,Mathf.Floor(Mathf.Min(w,h)/FrameSide));
                float left=cx-FrameSide*side*.5f,top=cy-FrameSide*side*.5f;
                foreach(int offset in Shape(b,t))
                {
                    int cell=FrameStart(b,t)+offset;
                    Box(p,"Square",left+(cell%Step)*side+.5f,top+(cell/Step)*side+.5f,
                        side-1,side-1,tint??Ink[b.trait],3);
                }
            }

            void OpenBag(PuzzleBlock first)
            {
                bagScroll=null; bagGrades=15;
                picked.Clear(); inspected=first;
                if(first!=null)picked.Add(first);
                Pick(null); dialog=Dialog.Bag; Draw();
            }

            void Overlay(float w,float h)
            {
                var shade=modal=Box(page,"Modal",0,0,w,h,Theme.Alpha(Theme.Track,.82f));
                shade.GetComponent<Image>().raycastTarget=true;
                if(dialog==Dialog.CompletionInfo){CompletionInfo(shade,w,h);return;}
                if(dialog==Dialog.RecallAll){RecallPrompt(shade,w,h);return;}
                if(dialog==Dialog.Manager){MixView(shade,w,h);return;}
                if(dialog is Dialog.Bag or Dialog.Mix or Dialog.Sell)
                {
                    // A supply tick can consume manual candidates during automatic mixing.
                    bool InBag(PuzzleBlock b) => b!=null && b.owner<0 && State.blocks.Contains(b);
                    if(!InBag(inspected))inspected=null;
                    if(picked.RemoveAll(b=>!InBag(b)||b.locked)>0 ||
                        (dialog==Dialog.Sell && (inspected==null || inspected.locked)) ||
                        (dialog==Dialog.Mix && picked.Count!=3))
                    {
                        dialog=Dialog.Bag; hint="보관함이 변경됐어요. 재료를 다시 확인해 주세요";
                    }
                    if(dialog==Dialog.Bag){Bag(shade,w,h);return;}
                }
                const float mw=648,mh=618;
                var p=Box(shade,"Dialog",(w-mw)/2,(h-mh)/2,mw,mh,Deep,20);
                Edge(p,Line,20);
                Btn(p,"닫기",mw-115,15,94,49,()=>{dialog=Dialog.None;Message();});
                string title=dialog switch {
                    Dialog.Mix=>"블록 조합",Dialog.Sell=>"블록 판매",
                    Dialog.Encore=>"완성 보상 선택",_=>"해금한 판 전체 효과"
                };
                Label(p,title,24,12,392,56,27,Theme.Ink,true);
                if(dialog==Dialog.Encore || dialog==Dialog.Effects)EffectsView(p);
                else Review(p);
            }

            static void BagClick(RectTransform tile,Action click)
            {
                var image=tile.GetComponent<Image>();
                image.raycastTarget=true;
                var button=tile.gameObject.AddComponent<Button>();
                button.targetGraphic=image;
                button.onClick.AddListener(()=>{if(tile && tile.gameObject.activeInHierarchy)click();});
            }

            void ChooseIngredient(PuzzleBlock block)
            {
                inspected=block;
                if(block.locked){Message("잠금을 해제하면 조합할 수 있어요");return;}
                if(!picked.Remove(block))
                {
                    if(picked.Count>0 && picked[0].grade!=block.grade)picked.Clear();
                    if(picked.Count==3){Message("선택한 재료를 눌러 빈자리를 만들어 주세요");return;}
                    picked.Add(block);
                }
                Message();
            }

            void Bag(RectTransform shade,float width,float height)
            {
                float w=Mathf.Min(width-36,1240);
                bool wide=w>=940;
                float h=Mathf.Min(height-32,wide?810:1100);
                var p=Box(shade,"Dialog",(width-w)/2,(height-h)/2,w,h,Deep,20);
                Edge(p,Line,20);
                Label(p,"공용 보관함  ·  직접 조합",24,12,w-346,52,26,Theme.Ink,true);
                Btn(p,"일괄 · 자동 조합",w-313,12,187,52,OpenMix,true);
                Btn(p,"닫기",w-116,12,96,52,()=>{dialog=Dialog.None;Message();});

                const float pad=20,top=80,gap=16;
                float workW=wide?Mathf.Clamp(w*.38f,386,448):w-2*pad;
                float workH=wide?h-top-pad:374;
                float listW=wide?w-workW-2*pad-gap:w-2*pad;
                float listH=wide?workH:h-top-pad-gap-workH;
                var deck=Box(p,"Bag list",wide?pad+workW+gap:pad,top,listW,listH,Theme.Hex(0x0B1729),16);
                var blocks=State.blocks.FindAll(b=>b.owner<0 && (bagGrades&(1<<b.grade))!=0);
                Label(deck,"블록  "+blocks.Count+"개",18,8,184,42,21,Theme.Ink,true);
                timer=Label(deck,Timer(),207,8,listW-226,42,18,IsFull(agency)?Gold:Theme.Muted,true,TextAnchor.MiddleRight);
                StarChecklist(deck,16,55,listW-32,53,bagGrades,15,mask=>{
                    bagGrades=mask; bagScroll=null;
                    picked.RemoveAll(b=>(mask&(1<<b.grade))==0);
                    if(inspected!=null && (mask&(1<<inspected.grade))==0)inspected=null;
                    Message();
                });
                BlockGroups(deck,blocks,16,119,listW-32,listH-135,true,ref bagScroll);
                var work=Box(p,"Manual selection",pad,wide?top:top+listH+gap,workW,workH,Theme.Hex(0x102C3C),16);
                IngredientsView(work,workW,workH,wide);
            }

            void IngredientsView(RectTransform p,float w,float h,bool wide)
            {
                Label(p,"조합 재료",19,10,120,48,23,Theme.Ink,true);
                Label(p,picked.Count+" / 3",134,10,87,48,21,Mint,true);
                Btn(p,"초기화",w-114,10,96,48,()=>{picked.Clear();inspected=null;Message();},false,inspected!=null || picked.Count>0);

                float slotW=wide?Mathf.Min(116,(w-60)/3):100;
                float first=wide?(w-3*slotW-24)/2:18;
                float y=wide?82+(h-588)*.2f:70;
                for(int i=0;i<3;i++)
                {
                    float x=first+i*(slotW+12);
                    if(i>=picked.Count)
                    {
                        var slot=Box(p,"Empty slot "+i,x,y,slotW,112,Deep,12);
                        Edge(slot,Line,12);
                        Label(slot,"+",0,0,slotW,112,32,Sky,false,TextAnchor.MiddleCenter);
                        continue;
                    }
                    var block=picked[i];
                    var tile=Tile(p,block,x,y,slotW,112,true);
                    tile.name="Ingredient "+i;
                    Ui.Icon(tile,"close",17,Mint,slotW-21,5);
                    BagClick(tile,()=>ChooseIngredient(block));
                }
                int grade=picked.Count>0?picked[0].grade:-1;
                bool can=grade>=0 && Manager(agency)>=grade;
                float left=wide?18:first+3*slotW+42;
                float textY=wide?y+128:78;
                var align=wide?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
                string odds=grade<0?"같은 성급의 블록 3개":can?OddsText(grade):Grades[grade]+" 이상 매니저 필요";
                Label(p,odds,left,textY,w-left-18,39,21,Gold,true,align);
                Label(p,hint??(picked.Count==3?"조합을 눌러 결과 확률을 확인하세요":"목록에서 재료를 선택하세요"),
                    left,textY+40,w-left-18,60,18,hint==null?Sky:Theme.Ink,false,align);

                float cardY=h-(wide?260:174);
                var info=Box(p,"Selected details",18,cardY,w-36,92,Theme.Alpha(Deep,.68f),12);
                if(inspected==null)
                    Label(info,"블록을 누르면 능력치와 판매가가 표시돼요",14,0,w-64,92,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                else
                {
                    Label(info,Stars(inspected.grade)+"    "+Skills[inspected.grade]+" 이상",14,5,w-206,40,18,Gold,true);
                    Label(info,"판매가 "+Price(inspected).ToString("N0")+"원",w-192,5,142,40,17,Theme.Muted,true,TextAnchor.MiddleRight);
                    Label(info,Details(inspected),14,44,w-64,39,20,Theme.Ink,true);
                }
                float buttonY=h-(wide?148:68);
                float half=(w-46)/(wide?2:3);
                Btn(p,inspected!=null && inspected.locked?"잠금 해제":"잠금",18,buttonY,half,52,()=>{
                    inspected.locked=!inspected.locked;
                    picked.Remove(inspected); State.revision++; Message(null,true);
                },false,inspected!=null);
                Btn(p,"판매",28+half,buttonY,half,52,()=>{dialog=Dialog.Sell;Draw();},false,inspected!=null && !inspected.locked);
                float mixX=wide?18:38+2*half;
                Btn(p,"조합",mixX,wide?h-80:buttonY,w-18-mixX,wide?62:52,()=>{dialog=Dialog.Mix;Draw();},false,can && picked.Count==3,true);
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
                        picked.Clear(); inspected=b; bagScroll=null; bagGrades=15;
                        Sfx.Play("unlock");Message(Stars(b.grade)+"  "+Sessions[b.session]+" 블록을 얻었어요",true);
                    }
                },false,true,true);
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
