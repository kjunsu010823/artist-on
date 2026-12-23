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
            enum Dialog { None, Bag, Mix, MixResult, Sell, Effects, Encore, Manager, CompletionInfo, RecallAll, Expand }
            Dialog dialog;
            ScrollRect inventoryScroll, bagScroll;
            RectTransform modal, blockCard;
            readonly BlockFilter inventoryFilter=new(),bagFilter=new();
            readonly List<PuzzleBlock> picked=new List<PuzzleBlock>(3);
            PuzzleBlock inspected;

            // 장착 자격만 제한한다. 빈 공간이 없더라도 기존 블록을 회수하며 배치할 수 있다.
            string Restriction(PuzzleBlock b)
            {
                if(b.locked)return "잠금";
                if(b.owner>=0)return null;
                if(!Eligible(artist,b))return EquipRequirement(b);
                return null;
            }

            void Inventory(RectTransform p,float w,float h)
            {
                var on=new List<PuzzleBlock>();
                var bag=new List<PuzzleBlock>();
                foreach (var b in State.blocks) {
                    if (OnThisBoard(b)) on.Add(b);
                    else if (b.owner<0) bag.Add(b);
                }
                var all=equipped?on:bag;
                var visible=all.FindAll(inventoryFilter.Matches);
                float half=(w-26)*.5f;
                void Filter(bool onlyOn) { equipped=onlyOn; inventoryScroll=null; inventoryFilter.open=-1; Select(null); }
                Btn(p,"보관함 전체 "+bag.Count,10,10,half,46,()=>Filter(false),!equipped);
                if(equipped && bag.Exists(CanReplace))UpgradeBadge(p,half-10,5,24);
                Btn(p,"장착 "+on.Count,16+half,10,half,46,()=>Filter(true),equipped);
                float footer=selected!=null?142:78;
                float listTop=BlockFilters(p,10,66,w-20,inventoryFilter,visible.Count,all.Count,false);
                BlockGroups(p,visible,10,listTop,w-20,h-listTop-footer,false,ref inventoryScroll);
                blockCard=null;
                UpdateBlockCard();
            }

            // Refresh only the footer while the captured pointer still belongs to the list.
            void UpdateBlockCard()
            {
                Dispose(blockCard);
                float w=inventory.rect.width, height=selected==null?78:142;
                var p=blockCard=Box(inventory,"Block details",0,inventory.rect.height-height,w,height,Deep);
                p.GetComponent<Image>().raycastTarget=true;
                if (selected==null) {
                    bool full=IsFull(agency);
                    float action=full?186:154;
                    float available=w-action-44;
                    timer=Label(p,Timer(),16,8,available,62,18,full?Gold:Theme.Muted);
                    if(founding)Label(p,"블록을 판으로 끌기",w-action-12,12,action,54,18,Mint,true);
                    else if(full)Btn(p,"가득 참 · 조합하기",w-action-12,12,action,54,OpenMix,false,true,true);
                    else Btn(p,"보관함 · 조합",w-action-12,12,action,54,()=>OpenBag(null));
                    return;
                }
                var b=selected;
                bool onBoard=b.owner>=0;
                if(!founding)Btn(p,b.locked?"잠금 해제":"잠금",w-128,10,116,56,()=>{
                    b.locked=!b.locked;State.revision++;
                    Pick(b.locked && !onBoard?null:b);
                    Message(null,true);
                });
                Btn(p,onBoard?"회수":"조합",w-128,74,116,56,()=>{
                    if (!onBoard) {OpenBag(b);return;}
                    removing=true;target=NoSlot;Message();
                },removing,!b.locked && (!founding || onBoard));

                var panel=Box(p,"Block attributes",10,10,w-148,120,Theme.Hex(0x112F40),12);
                Edge(panel,Line,12);
                Tile(panel,b,6,6,90,104,false);
                float inner=w-266;
                Label(panel,"블록 효과",106,2,inner*.60f,26,18,Theme.Ink,true);
                Label(panel,Sessions[b.session],106+inner*.60f,2,inner*.40f,26,16,Sky,true,TextAnchor.MiddleRight);
                Box(panel,"Rule",106,29,inner,1,Line,1);
                Label(panel,"분당 보수",106,31,inner*.47f,27,17,Theme.Ink);
                Label(panel,"+"+grid.BasePay(b).ToString("#,0.##")+"원",106+inner*.47f,31,inner*.53f,27,18,Mint,true,TextAnchor.MiddleRight);
                Box(panel,"Effect marker",106,65,10,12,Ink[b.trait],3);
                Label(panel,Effects[b.trait]+" 색상 일치",122,57,inner-67,27,17,Theme.Ink);
                Label(panel,"×2",106+inner-53,57,53,27,18,Ink[b.trait],true,TextAnchor.MiddleRight);
                Label(panel,EquipRequirement(b),106,86,inner,30,15,CanEquip(artist,b)?Mint:Theme.Muted,true);
            }

            sealed class BlockFilter
            {
                internal readonly int[] values={-1,-1,-1};
                internal int open=-1;
                internal bool Active=>values[0]>=0 || values[1]>=0 || values[2]>=0;
                internal bool Matches(PuzzleBlock b)=>(values[0]<0 || b.grade==values[0]) &&
                    (values[1]<0 || Count(b)==values[1]+2) && (values[2]<0 || b.trait==values[2]);
                internal void Reset()
                {
                    for(int i=0;i<values.Length;i++)values[i]=-1;
                    open=-1;
                }
            }

            float BlockFilters(RectTransform p,float x,float y,float w,BlockFilter filter,int matches,int total,bool manual)
            {
                string[] titles={"성급","크기","효과"};
                string Option(int axis,int value)=>value<0?"전체":axis==0?(value+1)+"★":axis==1?(value+2)+"칸":Effects[value];
                void Apply()
                {
                    filter.open=-1;
                    if(manual)bagScroll=null;
                    else{inventoryScroll=null;Pick(null);}
                    Message();
                }
                const float gap=6,resetWidth=64,buttonHeight=40;
                float cell=(w-resetWidth-3*gap)/3;
                for(int i=0;i<3;i++)
                {
                    int axis=i,value=filter.values[i];
                    string label=titles[i]+" "+Option(i,value);
                    Color? accent=value>=0?(i==0?Gold:i==2?Ink[value]:Sky):null;
                    Btn(p,label,x+i*(cell+gap),y,cell,buttonHeight,()=>{
                        filter.open=filter.open==axis?-1:axis;
                        Message();
                    },filter.open==i || value>=0,accent:accent);
                }
                Btn(p,"초기화",x+w-resetWidth,y,resetWidth,buttonHeight,()=>{filter.Reset();Apply();},false,filter.Active);
                y+=buttonHeight+6;
                if(filter.open>=0)
                {
                    int axis=filter.open;
                    float optionWidth=(w-4*gap)/5;
                    for(int value=-1;value<4;value++)
                    {
                        int chosen=value;
                        Color? accent=value<0?null:axis==0?Gold:axis==2?Ink[value]:Sky;
                        Btn(p,Option(axis,value),x+(value+1)*(optionWidth+gap),y,optionWidth,40,()=>{
                            filter.values[axis]=chosen;
                            Apply();
                        },filter.values[axis]==value,accent:accent);
                    }
                    y+=46;
                }
                if(filter.Active)
                {
                    Label(p,$"검색 결과 {matches:N0} / {total:N0}개",x,y,w,28,17,Mint,true,TextAnchor.MiddleRight);
                    y+=32;
                }
                return y;
            }

            // Group by cell count and sort each section by stars. Catalogues
            // beyond the usual view window only instantiate nearby rows.
            void BlockGroups(RectTransform parent,List<PuzzleBlock> blocks,float x,float y,float w,float h,
                bool manual,ref ScrollRect scroll)
            {
                if(blocks.Count==0)
                {
                    string empty=(manual?bagFilter:inventoryFilter).Active?"필터에 맞는 블록이 없어요":
                        !manual && equipped?"이 판에 장착한 블록이 없어요":"보관함이 비어 있어요";
                    Label(parent,empty,x+4,y,w-8,h,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                    scroll=null;
                    return;
                }
                int Group(PuzzleBlock b)=>Count(b)-2;
                blocks.Sort((a,b)=>{
                    int order=Group(a).CompareTo(Group(b));
                    if(order==0)order=b.grade.CompareTo(a.grade);
                    if(order==0)order=a.shape.CompareTo(b.shape);
                    return order==0?a.uid.CompareTo(b.uid):order;
                });
                int[] counts=new int[4];
                foreach(var block in blocks)counts[Group(block)]++;
                const float gap=8,header=36;
                float inner=w-14;
                // Preserve tile positions when the selected-block footer appears.
                float stride=manual?110:inventory.rect.height<480?108:136;
                float tileH=manual?112:Mathf.Clamp((inventory.rect.height-180)/3-gap,96,142);
                int columns=Mathf.Max(3,Mathf.FloorToInt((inner+gap)/stride));
                float tileW=(inner+gap)/columns-gap;
                float height=0;
                foreach(int size in counts)
                    if(size>0)height+=header+((size+columns-1)/columns)*(tileH+gap);
                h=Mathf.Max(40,h);
                var list=ScrollList(parent,manual?"Bag blocks":"Inventory blocks",x,y,w,h,height,ref scroll);
                var scroller=scroll;
                var entries=new List<(PuzzleBlock block,int group,float x,float y,float h)>(blocks.Count+4);
                int index=0;
                float top=0;
                for(int group=0;group<counts.Length;group++)
                {
                    int count=counts[group];
                    if(count==0)continue;
                    entries.Add((null,group,0,top,header));
                    top+=header;
                    for(int i=0;i<count;i++)
                        entries.Add((blocks[index++],group,(i%columns)*(tileW+gap),top+(i/columns)*(tileH+gap),tileH));
                    top+=((count+columns-1)/columns)*(tileH+gap);
                }

                RectTransform Render(int i)
                {
                    var entry=entries[i];
                    var block=entry.block;
                    if(block==null)
                    {
                        var section=Ui.Place(Ui.Node(list,"Size section "+(entry.group+2)),0,entry.y,inner,header);
                        Label(section,(entry.group+2)+"칸",2,0,52,header,18,Sky,true);
                        Box(section,"Group rule",49,header/2,inner-115,2,Line,1);
                        Label(section,counts[entry.group]+"개",inner-60,0,58,header,16,Theme.Muted,true,TextAnchor.MiddleRight);
                        return section;
                    }
                    bool active=manual?picked.Contains(block):block==selected;
                    string reason=manual || equipped?null:Restriction(block);
                    var tile=Tile(list,block,entry.x,entry.y,tileW,tileH,active,reason);
                    if(!manual)
                    {
                        if(!equipped && CanReplace(block))UpgradeBadge(tile,tileW-29,2,27);
                        Attach(tile,block,0);
                    }
                    else
                    {
                        if(inspected==block)Edge(tile,Gold,10,2,1);
                        if(active)Ui.Icon(tile,"check",18,Mint,5,5);
                        BagClick(tile,()=>ChooseIngredient(block));
                    }
                    return tile;
                }
                if(blocks.Count<=120)
                {
                    for(int i=0;i<entries.Count;i++)Render(i);
                    return;
                }
                var rendered=new Dictionary<int,RectTransform>();
                var recycle=new List<int>();
                void BindVisible(Vector2 _)
                {
                    if(!list || !list.gameObject.activeInHierarchy)return;
                    float start=Mathf.Max(0,list.anchoredPosition.y-tileH*2);
                    float end=list.anchoredPosition.y+h+tileH*2;
                    recycle.Clear();
                    foreach(var pair in rendered)
                    {
                        var entry=entries[pair.Key];
                        if(entry.y+entry.h>=start && entry.y<=end)continue;
                        var gesture=pair.Value.GetComponent<PuzzleGesture>();
                        if(gesture!=null && gesture.HasPointer)continue;
                        Dispose(pair.Value);
                        recycle.Add(pair.Key);
                    }
                    foreach(int i in recycle)rendered.Remove(i);
                    for(int i=0;i<entries.Count;i++)
                    {
                        var entry=entries[i];
                        if(entry.y+entry.h>=start && entry.y<=end && !rendered.ContainsKey(i))
                            rendered.Add(i,Render(i));
                    }
                }
                scroller.onValueChanged.AddListener(BindVisible);
                BindVisible(Vector2.zero);
            }

            string Details(PuzzleBlock b) => Sessions[b.session]+"  ·  "+Effects[b.trait]+"  ·  +"+
                grid.BasePay(b).ToString("0.##")+"원/분";
            RectTransform Tile(Transform p,PuzzleBlock b,float x,float y,float w,float h,bool active,string reason=null)
            {
                bool dim=reason!=null;
                var face=dim?Color.Lerp(Card,Deep,.65f):Card;
                var tile=Box(p,"Block "+b.uid,x,y,w,h,active?Line:face,10);
                if (active) Edge(tile,Mint,10);
                float foot=reason==null?24:56;
                float side=Mathf.Min(108,w-4,h-foot-6);
                // 퍼즐 조각만 흐리게 표시한다. 성급, 비활성화 이유, 클릭 영역은 유지한다.
                var tint=Ink[b.trait];
                if(dim)tint=Theme.Alpha(Color.Lerp(tint,Theme.Muted,.28f),.62f);
                Mini(tile,b,b==selected?turn:b.turn,w*.5f,(h-foot)*.5f,side,side,tint);
                Label(tile,Stars(b.grade),3,h-foot-2,w-6,23,17,Gold,true,TextAnchor.MiddleCenter);
                if(reason!=null)
                    Label(tile,reason,3,h-33,w-6,30,15,Theme.Muted,true,TextAnchor.MiddleCenter);
                if (b.locked) Ui.Place(Ui.Icon(tile,"lock",16,Theme.Ink).rectTransform,w-19,4,16,16);
                else if(b.heldForLayout) Label(tile,"회수",2,1,36,20,13,Sky,true,TextAnchor.MiddleCenter);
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
                bagScroll=null; bagFilter.Reset();
                picked.Clear(); inspected=first;
                if(first!=null)picked.Add(first);
                Pick(null); dialog=Dialog.Bag; Draw();
            }

            Dialog returnDialog;
            long quotedBalance;
            public void OpenExpansion()
            {
                returnDialog=dialog;
                dialog=Dialog.Expand;
                Message();
            }

            void ExpansionView(RectTransform shade,float w,float h)
            {
                float width=Mathf.Min(600,w-36);
                const float height=424;
                var p=Box(shade,"Expand storage",(w-width)/2,(h-height)/2,width,height,Deep,20);
                Edge(p,Line,20);
                quotedBalance=agency.money;
                int step=State.storageUpgrades, price=StorageCost(agency), cap=Capacity(agency);
                int next=StorageCapacityAt(agency,Office(agency),step+1);
                int required=RequiredStorageRank(agency);
                bool max=price==0, unlocked=required<=agency.rank;
                Label(p,"공용 창고 확장",24,16,width-48,50,27,Theme.Ink,true);
                Label(p,max?$"최대 {cap:N0}칸":$"{cap:N0}칸  →  {next:N0}칸   ·   +{next-cap:N0}칸",24,70,width-48,48,25,Mint,true);
                Ui.Place(Ui.Bar(p,cap/(float)MaxStorageCapacity,Mint),24,124,width-48,10);
                Label(p,$"최대 {MaxStorageCapacity:N0}칸  ·  {step} / {StorageCosts.Length}단계",24,142,width-48,36,18,Theme.Muted);
                Label(p,max?"모든 확장을 구매했어요.":$"확장 비용   {price:N0}원",24,184,width-48,39,22,Theme.Ink,true);
                Label(p,$"보유 재화   {agency.money:N0}원",24,224,width-48,38,20,Theme.Ink);
                string status=max?"최대 단계":!unlocked?$"기획사 {Grades[required]} 등급부터 구매 가능":
                    agency.money<price?$"잔액이 {price-agency.money:N0}원 부족해요.":$"구매 후 잔액   {agency.money-price:N0}원";
                Label(p,status,24,272,width-48,42,21,Gold,true);
                float half=(width-60)/2;
                Btn(p,"취소",24,338,half,62,()=>{dialog=returnDialog;Message();});
                Btn(p,"확장하기",36+half,338,half,62,()=>{
                    if(dialog!=Dialog.Expand)return;
                    bool bought=ExpandStorage(agency,step);
                    dialog=returnDialog;
                    Message(bought?$"창고를 {Capacity(agency)}칸으로 확장했어요.":"잔액과 구매 조건을 확인해 주세요.",bought);
                },false,!max && unlocked && agency.money>=price,true);
            }

            void Overlay(float w,float h)
            {
                var shade=modal=Box(page,"Modal",0,0,w,h,Theme.Alpha(Theme.Track,.82f));
                shade.GetComponent<Image>().raycastTarget=true;
                if(dialog==Dialog.Expand){ExpansionView(shade,w,h);return;}
                if(dialog==Dialog.MixResult){MixResultView(shade,w,h);return;}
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
                    Dialog.Encore=>"능력치 강화 선택",_=>"해금한 판 전체 효과"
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
                Label(p,"공용 보관함",24,12,w-484,52,24,Theme.Ink,true);
                Btn(p,"창고 확장",w-453,12,130,52,OpenExpansion,true);
                Btn(p,"일괄 · 자동 조합",w-313,12,187,52,OpenMix,true);
                Btn(p,"닫기",w-116,12,96,52,CloseInventory);

                const float pad=20,top=80,gap=16;
                float workW=wide?Mathf.Clamp(w*.38f,386,448):w-2*pad;
                float workH=wide?h-top-pad:374;
                float listW=wide?w-workW-2*pad-gap:w-2*pad;
                float listH=wide?workH:h-top-pad-gap-workH;
                var deck=Box(p,"Bag list",wide?pad+workW+gap:pad,top,listW,listH,Theme.Hex(0x0B1729),16);
                var all=State.blocks.FindAll(b=>b.owner<0);
                var blocks=all.FindAll(bagFilter.Matches);
                Label(deck,"블록  "+all.Count+"개",18,8,184,42,21,Theme.Ink,true);
                timer=Label(deck,Timer(),207,8,listW-226,42,18,IsFull(agency)?Gold:Theme.Muted,true,TextAnchor.MiddleRight);
                float listTop=BlockFilters(deck,16,55,listW-32,bagFilter,blocks.Count,all.Count,true);
                BlockGroups(deck,blocks,16,listTop,listW-32,listH-listTop-16,true,ref bagScroll);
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
                    Label(info,Stars(inspected.grade)+"    "+EquipRequirement(inspected),14,5,w-206,40,18,Gold,true);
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
            string OddsText(int grade)
            {
                if(grade==3)return "4성 재추첨";
                int chance=MixChance(agency,grade);
                if(grade==2 && Manager(agency)==3)
                    return chance==100?"다음 4성 확정":$"4성 50% · 연속 실패 {State.sMixFailures}/3";
                return $"{grade+2}성 {chance}%   ·   {grade+1}성 {100-chance}%";
            }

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
                        var inputs=new int[4];
                        inputs[picked[0].grade]=3;
                        ShowMixResult(inputs,new List<PuzzleBlock>{b});
                    }
                },false,true,true);
            }

            void EffectsView(RectTransform p)
            {
                if (dialog==Dialog.Encore) {
                    var tint=Radiance[grid.minimum];
                    var banner=Box(p,"Union reward",24,78,600,84,Card,12);
                    Edge(banner,tint,12,2);
                    Label(banner,Stars(grid.minimum)+"  완성",16,5,300,40,24,tint,true);
                    Label(banner,"+"+grid.multiplier.ToString("0%"),418,5,166,40,29,tint,true,TextAnchor.MiddleRight);
                    Label(banner,"강화할 능력치 하나를 선택하세요.",16,47,560,31,18,Theme.Ink);
                    Label(p,"능력치",36,170,160,35,17,Theme.Muted,true);
                    Label(p,"기본 효과",228,170,104,35,17,Theme.Muted,true,TextAnchor.MiddleRight);
                    Label(p,"강화 후",370,170,126,35,17,Theme.Muted,true,TextAnchor.MiddleRight);
                    for (int i=0;i<4;i++) {
                        int k=i;
                        double raw=Union(grid,i);
                        bool active=Reward==i;
                        var row=Box(p,"Union choice "+i,24,210+i*81,600,70,active?Theme.Hex(0x24434A):Card,12);
                        if(active)Edge(row,Mint,12,2);
                        Box(row,"Key",12,16,6,38,Ink[i],3);
                        Label(row,i==2?"훈련비 절감":Effects[i],28,0,161,70,21,Ink[i],true);
                        Label(row,raw.ToString("0.##")+"%",196,0,112,70,21,Theme.Ink,true,TextAnchor.MiddleRight);
                        Label(row,"→",315,0,38,70,22,Theme.Muted,true,TextAnchor.MiddleCenter);
                        Label(row,(raw*(1+grid.multiplier)).ToString("0.##")+"%",356,0,122,70,23,Ink[i],true,TextAnchor.MiddleRight);
                        Label(row,active?"적용 중":"선택",490,0,96,70,18,active?Mint:Theme.Ink,true,TextAnchor.MiddleCenter);
                        if(grid.Complete)BagClick(row,()=>{
                            State.encore[Encore]=k;State.revision++;dialog=Dialog.None;Message("완성 효과를 적용했어요",true);
                        });
                    }
                    Label(p,rank==3?"S판 완성 시 최저 성급만큼 운 +"+Grid.CompletionLuck(rank,grid.minimum)+"도 자동 적용돼요.":
                        "완성 등급은 장착한 블록의 최저 성급을 기준으로 정해져요.",24,543,600,52,18,Theme.Muted,false,TextAnchor.MiddleCenter);
                } else {
                    var totals=Stats(agency,artist);
                    var pay=Box(p,"Payout",24,80,600,68,Theme.Hex(0x193D42));
                    Label(pay,artist.name+"  ·  근무 시 예상 보수",16,4,300,60,21,Theme.Ink,true);
                    Label(pay,agency.Work(artist).ToString("N0")+"원 / 분",326,4,256,60,25,Mint,true,TextAnchor.MiddleRight);
                    void Row(string label,string local,string all,float y,Color color)
                    {
                        Label(p,label,28,y,212,40,20,color,true);
                        Label(p,local,246,y,164,40,20,Theme.Ink,true,TextAnchor.MiddleRight);
                        Label(p,all,422,y,194,40,20,Mint,true,TextAnchor.MiddleRight);
                    }
                    Row("적용 항목",grid.map.name,"전체 합계",158,Theme.Muted);
                    Box(p,"Rule",26,201,596,1,Line);
                    Row("블록 기본액",grid.pay.ToString("#,0.##")+"원",totals.pay.ToString("#,0.##")+"원",206,Theme.Ink);
                    float y=246;
                    string Amount(double n,int stat)=>n>0?"+"+(n*100).ToString("0.##")+(stat==4?"":"%"):"–";
                    for(int i=0;i<5;i++)
                    {
                        if (totals.bonus[i]<=0)continue;
                        Row(i==2?"훈련비 절감":Effects[i],Amount(grid.bonus[i],i),Amount(totals.bonus[i],i),y,StatInk(i));
                        y+=40;
                    }
                    Label(p,"장착 시 전체 기본액 +500원. 색상 일치 ×2 · 특수 칸 ×2 · 중첩 ×4\nS판 완성 시 최저 성급에 따라 운 +1~4.",26,y+2,596,62,18,Theme.Muted);
                    Label(p,grid.Complete?Stars(grid.minimum)+"  "+Effects[Reward]+" ×"+(1+grid.multiplier).ToString("0.00"):
                        "완성까지 "+(grid.map.cells.Length-grid.occupied)+"칸",26,531,350,60,21,Gold,true);
                    Btn(p,"완성 보너스  ›",422,531,198,60,()=>{
                        previewGrade=grid.occupied==0?0:grid.minimum;
                        dialog=Dialog.CompletionInfo;
                        Draw();
                    });
                }
            }
        }
    }
}
