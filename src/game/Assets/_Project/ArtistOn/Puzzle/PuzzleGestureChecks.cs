#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        // Synthetic artist only. Build a fully equipped 5×5 practice-room board with
        // seven manually specified pieces. This fixture never runs in a player build.
        public static void PreviewFull(Agency a,Artist artist)
        {
            if (artist==null || artist.id!=0) throw new ArgumentException("Use 윤하람 for the 5×5 board.");
            Init(a);
            artist.xp[artist.Main]=51562;
            var state=a.puzzle;
            state.blocks.RemoveAll(p=>p.owner==artist.id && p.board==0);
            void Piece(int col,int row,int shape,int turn,int type)
            {
                var block=Issue(state,3,artist.Main,shape,type);
                if (!Manual(state,artist,0,block,turn,Origin+row*Step+col))
                    throw new InvalidOperationException("Invalid completed board fixture.");
            }
            // AABBB / ACDDB / CCDDE / FFGGE / FFGGE
            Piece(0,0,1,0,1);
            Piece(2,0,20,0,0);
            Piece(1,1,1,2,1);
            Piece(2,1,4,0,2);
            Piece(4,2,2,1,1);
            Piece(0,3,4,0,2);
            Piece(2,3,4,0,3);
        }

        // Exercise the same drag events and controls as the player, in an isolated UI tree.
        // No device, real account, canvas camera or active input module is required.
        static void GestureChecks(int width,int height)
        {
            void Check(bool pass,string label)
            {
                if (!pass) throw new InvalidOperationException($"Puzzle {width}x{height}: {label}");
            }
            var a=new Agency();
            foreach (string sound in new[]{"gauge","unlock","button","coin_gain"})
                Check(Resources.Load<AudioClip>("Audio/sfx_"+sound)!=null,"missing sound "+sound);
            a.StartAgency(0);
            var x=a.artists[0];
            var state=a.puzzle;
            var block=state.blocks[2];
            int saves=0;
            var root=new GameObject("Puzzle gesture check",typeof(RectTransform));
            var frame=(RectTransform)root.transform;
            frame.sizeDelta=new Vector2(width,height);
            try
            {
                Show(frame,a,0,()=>saves++,null);

                T Find<T>(string key) where T:Component =>
                    root.GetComponentsInChildren<T>().First(t=>t.name==key);
                Rect BoardFrame()
                {
                    var corners=new Vector3[4];
                    Find<RectTransform>("Canvas").GetWorldCorners(corners);
                    Vector2 min=frame.InverseTransformPoint(corners[0]);
                    Vector2 max=frame.InverseTransformPoint(corners[2]);
                    return new Rect(min,max-min);
                }
                void StableBoard(Rect before,string action)
                {
                    var after=BoardFrame();
                    Check(Vector2.Distance(before.position,after.position)<.05f &&
                        Vector2.Distance(before.size,after.size)<.05f,"board position and scale stay fixed: "+action);
                }
                void Click(string key)
                {
                    var b=Find<Button>(key);
                    Check(b.interactable,"blocked "+key);
                    bool preserve=key is "회전" or "배치 확정" or "취소" or "회수 확정" ||
                        key.EndsWith("교체 확정",StringComparison.Ordinal);
                    Rect before=preserve?BoardFrame():default;
                    b.onClick.Invoke();
                    if(preserve)StableBoard(before,key);
                }
                Vector2 Center(RectTransform r) => r.TransformPoint(r.rect.center);
                PointerEventData Press(PuzzleGesture item)
                {
                    var point=Center((RectTransform)item.transform);
                    var pointer=new PointerEventData(null) {
                        position=point,pressPosition=point,eligibleForClick=true,
                        pointerCurrentRaycast=new RaycastResult{gameObject=item.gameObject}
                    };
                    item.OnPointerDown(pointer);
                    return pointer;
                }
                void TapBlock(string source)
                {
                    var before=BoardFrame();
                    var item=Find<PuzzleGesture>(source);
                    var pointer=Press(item);
                    item.OnPointerUp(pointer);
                    Check(pointer.eligibleForClick,"tap without movement remains a click");
                    item.OnPointerClick(pointer);
                    StableBoard(before,"block selection");
                }
                void Drag(string source,string destination,bool cancel=false,bool quick=false,int gripCell=0)
                {
                    var before=BoardFrame();
                    var item=root.GetComponentsInChildren<PuzzleGesture>().Where(t=>t.name==source).ElementAt(gripCell);
                    var pointer=Press(item);
                    if(!quick)
                    {
                        item.CheckHold(.25f);
                        Check(!pointer.eligibleForClick,"hold selects without waiting for movement");
                    }
                    item.OnBeginDrag(pointer);
                    pointer.dragging=true;
                    pointer.position=Center(Find<RectTransform>(destination));
                    item.OnDrag(pointer);
                    StableBoard(before,"drag movement");
                    var canvas=Find<RectTransform>("Canvas");
                    var floating=root.GetComponentsInChildren<RectTransform>().FirstOrDefault(t=>
                        t.name=="Placement preview" && !t.IsChildOf(canvas));
                    bool hadFloating=floating!=null;
                    Vector3 droppedPosition=hadFloating?floating.position:Vector3.zero;
                    if(destination=="Inventory")Check(Find<RectTransform>("Recall drop"),"visible recall target");
                    if(cancel)pointer.pointerCurrentRaycast=default;
                    item.OnPointerUp(pointer);
                    item.OnEndDrag(pointer);
                    StableBoard(before,"drag release");
                    var placed=root.GetComponentsInChildren<RectTransform>().FirstOrDefault(t=>t.name=="Placement preview");
                    if(!cancel && hadFloating && placed)
                        Check(Vector3.Distance(droppedPosition,placed.position)<.05f,"preview does not jump on release");
                }
                string OriginCell="Cell "+Origin;
                string inventoryBlock="Block "+block.uid;
                string Readout()=>string.Join("|",Find<RectTransform>("Stats").GetComponentsInChildren<Text>().Select(t=>t.text));
                string baseline=Readout();
                bool VisibleButton(string name)=>root.GetComponentsInChildren<Button>().Any(b=>b.name==name);
                Check(!VisibleButton("강화 선택") && VisibleButton("모두 해제"),"board recall is discoverable");
                Click("효과 보기  ›");
                Check(Find<RectTransform>("Payout") && !Find<RectTransform>("Dialog")
                    .GetComponentsInChildren<Text>().Any(t=>t.text=="+0%"),"details show only active effects");
                Click("닫기");
                Click("S 잠김");
                Check(Find<RectTransform>("Locked board") && root.GetComponentInChildren<PuzzleGesture>()==null,"locked board is read-only");
                Click("C 판");
                // A five-cell bar dropped at the corner needs space on both
                // sides of its pivot. Neither the grid nor the button can move.
                var bar=Issue(state,0,x.Main,9,0);
                // Overflow the viewport even without size headings in the board list.
                for(int i=0;i<26;i++)Issue(state,0,x.Main,0,0);
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                var swipe=Find<PuzzleGesture>(inventoryBlock);
                var list=Find<ScrollRect>("Inventory blocks");
                var startPoint=(Vector2)list.viewport.TransformPoint(list.viewport.rect.center);
                var pointer=Press(swipe);
                pointer.position=pointer.pressPosition=startPoint;
                swipe.OnBeginDrag(pointer);
                pointer.position+=Vector2.up*34;
                swipe.OnDrag(pointer);
                pointer.position+=Vector2.up*32;
                swipe.OnDrag(pointer);
                Check(list && list.content.anchoredPosition.y>0 && !root.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Block actions"),
                    "swiping the inventory must not start placement");
                swipe.CheckHold(.5f);
                pointer.position=Center(Find<RectTransform>(OriginCell));
                swipe.OnDrag(pointer);swipe.OnPointerUp(pointer);swipe.OnEndDrag(pointer);
                Check(!TryBack(frame),"swipe cannot turn into placement after entering the board");
                pointer=Press(swipe);
                swipe.CheckHold(.24f);
                Check(pointer.eligibleForClick,"short press is still a tap");
                swipe.CheckHold(.25f);
                Check(!pointer.eligibleForClick && Find<RectTransform>("Block attributes"),"stationary hold shows block attributes");
                swipe.OnPointerUp(pointer);
                Check(Find<Button>("회전"),"release without movement keeps selection");
                Drag(inventoryBlock,OriginCell,quick:true);
                Check(Find<Button>("배치 확정").interactable && saves==0,"selected list piece moves immediately");
                Drag("Ghost","Cell "+(Origin+Step),quick:true);
                Check(Find<RectTransform>("Placement preview").anchoredPosition.y<0 && saves==0,
                    "grab a provisional piece again without holding");
                Click("회전");
                Drag("Ghost",OriginCell,quick:true);
                Check(Find<RectTransform>("Placement preview").anchoredPosition==Vector2.zero &&
                    root.GetComponentsInChildren<Image>().Where(t=>t.name=="Ghost").Select(t=>t.rectTransform.anchoredPosition.x).Distinct().Count()==1 &&
                    saves==0 && TryBack(frame),"quick drag preserves the unconfirmed rotation");
                TapBlock(inventoryBlock);
                TapBlock(inventoryBlock);
                Check(!TryBack(frame),"stationary tap on selected list tile deselects");
                Drag("Block "+bar.uid,"Cell "+(Origin+4*Step));
                Rect Bounds(string key)
                {
                    var rect=Find<RectTransform>(key);
                    return new Rect(rect.anchoredPosition,rect.sizeDelta);
                }
                var initialBoard=Bounds("Canvas");
                var initialTray=Bounds("Block actions");
                var initialPiece=Bounds("Placement preview");
                for(int t=1;t<=4;t++)
                {
                    Click("회전");
                    Check(Bounds("Canvas")==initialBoard && Bounds("Block actions")==initialTray,"fixed rotation frame");
                    var ghosts=root.GetComponentsInChildren<Image>().Where(i=>i.name=="Ghost").ToArray();
                    Check(ghosts.Length==5 && ghosts.All(i=>i.rectTransform.rect.width==ghosts[0].rectTransform.rect.width),"five equal cells");
                }
                Check(Bounds("Placement preview")==initialPiece && bar.owner<0 && saves==0,"full turn restores position without saving");
                Check(TryBack(frame),"cancel matrix preview");
                state.blocks.RemoveAll(b=>b.uid>=bar.uid);
                state.revision++;
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                Drag(inventoryBlock,"Cell "+(Origin+4+4*Step));
                Click("회전");
                Check(!Find<Button>("배치 확정").interactable &&
                    root.GetComponentsInChildren<Image>().Count(t=>t.name=="Ghost")==2,"rotated outside cell remains visible");
                Drag("Block "+state.blocks[1].uid,OriginCell);
                Check(Find<Button>("배치 확정").interactable && block.owner<0 && saves==0,"switch from invalid drop");
                var resident=state.blocks[0];
                int occupied=resident.anchor;
                Drag(inventoryBlock,"Cell "+occupied);
                var overlap=Find<RectTransform>("Placement preview").GetComponentsInChildren<PuzzleGesture>();
                Check(Find<Button>("1개 회수 · 교체 확정").interactable && overlap.Length==2 &&
                    overlap.All(t=>t.dragImmediately && t.GetComponent<Image>().raycastTarget) && saves==0,
                    "full overlap keeps both cells draggable and requests replacement confirmation");
                Drag("Ghost","Cell "+occupied,quick:true,gripCell:1);
                Check(Find<Button>("1개 회수 · 교체 확정").interactable && block.owner<0 && resident.anchor==occupied && saves==0,
                    "partial overlap remains provisional");
                Drag("Ghost","Cell "+(Origin+1),quick:true,gripCell:1);
                Check(Find<Button>("배치 확정").interactable && Bounds("Placement preview").position==Vector2.zero &&
                    resident.anchor==occupied && block.owner<0 && Progress(a,x)==(2,25) && saves==0,
                    "re-grabbing covered second cell preserves grip and does not displace resident");
                Check(TryBack(frame),"cancel collision");
                Drag(inventoryBlock,OriginCell);
                Check(block.owner==-1 && Progress(a,x)==(2,25) && saves==0,"position is provisional");
                Click("회전");
                Check(Readout()==baseline && !root.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Confirmed changes"),"no early stat changes");
                string quote=root.GetComponentsInChildren<Text>().First(t=>t.text.StartsWith("배치 후 분당 보수")).text;
                long previousPay=a.Work(x);
                float started=Time.unscaledTime;
                Click("배치 확정");
                Check(quote.Contains("→ "+a.Work(x).ToString("N0")+"원"),"quoted and confirmed rates match");
                Check(block.owner==x.id && block.turn==1 && block.anchor==Origin && saves==1,"confirmed rotation");
                var feedback=Find<RectTransform>("Confirmed changes");
                var payTotal=Find<Text>("Confirmed total 0");
                Check(feedback!=null && payTotal.text==a.Work(x).ToString("N0")+"원" &&
                    feedback.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("▲")),
                    "confirmed total and positive delta");
                var panel=(Panel)Find<PuzzlePanel>("Outsourcing puzzle").refresh.Target;
                panel.AnimateStats(started);
                Check(payTotal.text==previousPay.ToString("N0")+"원","counter starts at previous confirmed pay");
                panel.AnimateStats(started+.14f);
                Check(payTotal.text!=previousPay.ToString("N0")+"원" && payTotal.text!=a.Work(x).ToString("N0")+"원",
                    "counter interpolates");
                panel.AnimateStats(started+.5f);
                Check(payTotal.text==a.Work(x).ToString("N0")+"원","counter settles at confirmed pay");
                panel.AnimateStats(started+4);
                Check(!feedback.gameObject.activeSelf && Find<RectTransform>("Board tools").gameObject.activeSelf,
                    "confirmation feedback expires and restores board tools");
                TapBlock(OriginCell);
                Click("회전");
                Drag("Ghost","Cell "+occupied,quick:true);
                Check(Find<Button>("1개 회수 · 교체 확정").interactable && saves==1,"rotated equipped piece can replace a resident");
                Drag("Ghost","Cell "+(Origin+2*Step+1),quick:true,gripCell:1);
                Check(Find<Button>("배치 확정").interactable &&
                    root.GetComponentsInChildren<Image>().Where(t=>t.name=="Ghost").Select(t=>t.rectTransform.anchoredPosition.y).Distinct().Count()==1,
                    "moving away preserves provisional rotation");
                Click("취소");
                Check(block.anchor==Origin && block.turn==1 && resident.anchor==occupied && saves==1,
                    "cancel after overlap restores both equipped blocks");
                Drag("Cell "+(Origin+Step),"Cell "+(Origin+3*Step));
                Click("회전");
                Click("취소");
                Check(block.anchor==Origin && block.turn==1 && saves==1,"cancel restores position and rotation");
                Drag("Cell "+Origin,"Cell "+(Origin+Step*2));
                Drag("Block "+state.blocks[1].uid,"Cell "+(Origin+Step*2));
                Check(Find<Button>("배치 확정").interactable && block.anchor==Origin && block.turn==1 && saves==1,"switch away from an equipped piece");
                Drag("Cell "+(Origin+Step),"Cell "+(Origin+3*Step));
                Check(block.anchor==Origin && saves==1,"moving block does not change saved slot");
                Click("배치 확정");
                Check(block.anchor==Origin+2*Step && saves==2,"grab offset preserved");
                var attached=Find<PuzzleGesture>("Cell "+block.anchor);
                var held=Press(attached);
                attached.CheckHold(.25f);
                attached.OnPointerUp(new PointerEventData(null){pointerId=1});
                Check(Find<RectTransform>("Recall drop") && saves==2,"second finger cannot release an active hold");
                attached.OnPointerUp(held);
                Check(block.owner==x.id && saves==2,"stationary hold selects without recall");
                Drag("Cell "+block.anchor,"Inventory",cancel:true,quick:true);
                Check(block.owner==x.id && saves==2 && !TryBack(frame),"interrupted drop does not recall");
                TapBlock("Cell "+block.anchor);
                Drag("Cell "+block.anchor,"Inventory",quick:true);
                Check(block.owner<0 && saves==3 && Progress(a,x)==(2,25),"drop recalls immediately and saves once");
                Check(Readout()==baseline && Find<RectTransform>("Confirmed changes").GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("▼")) &&
                    Find<Text>("Confirmed total 0").text==a.Work(x).ToString("N0")+"원","negative feedback after recall");
                Click("보관함 · 조합");
                Check(TryBack(frame) && !TryBack(frame),"modal back");

                // Cell-size groups have grade order within each section.
                state.blocks.Clear();
                x.xp[x.Main]=51562;
                var locked=Issue(state,0,x.Main,1,0);
                locked.locked=true;
                var untrained=Issue(state,3,(x.Main+1)%6,4,0);
                var other=Issue(state,0,x.Main,0,0);
                Check(Manual(state,x,1,other,0,Origin+Step),"separate board fixture");
                var lines=new[]{0,6,2,9}.Select((shape,g)=>Issue(state,g,x.Main,shape,0)).ToArray();
                string[] InventoryIds()=>Find<ScrollRect>("Inventory blocks").content
                    .GetComponentsInChildren<PuzzleGesture>().Select(item=>item.name).ToArray();
                var bySize=lines.OrderBy(Count).ThenByDescending(b=>b.grade).Select(b=>"Block "+b.uid).ToArray();
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                string[] StoredIds()=>state.blocks.Where(b=>b.owner<0).OrderBy(Count).ThenByDescending(b=>b.grade)
                    .ThenBy(b=>b.shape).ThenBy(b=>b.uid).Select(b=>"Block "+b.uid).ToArray();
                Check(InventoryIds().SequenceEqual(StoredIds()) && InventoryIds().Length==6,"all stored pieces grouped by size and grade");
                float Opacity(PuzzleBlock b)=>Find<PuzzleGesture>("Block "+b.uid).transform.Find("Square").GetComponent<Image>().color.a;
                Check(Opacity(locked)<Opacity(lines[0]) && Opacity(untrained)<Opacity(lines[3]),"only restricted shapes are dim");
                TapBlock("Block "+untrained.uid);
                Check(!VisibleButton("배치 확정") && VisibleButton("조합") && TryBack(frame),"untrained piece inspect only");
                TapBlock("Block "+locked.uid);
                Check(VisibleButton("잠금 해제") && !Find<Button>("조합").interactable && TryBack(frame),"locked piece visible");
                for(int g=0;g<4;g++)
                    Check(Manual(state,x,0,lines[g],0,Origin+g*Step),"equip line "+g);
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                Click("장착 4");
                Check(InventoryIds().SequenceEqual(bySize),"only this board, grouped by size");
                var equippedTile="Block "+lines[0].uid;
                TapBlock(equippedTile);
                Drag(equippedTile,"Cell "+(Origin+4*Step),quick:true);
                Check(Find<Button>("배치 확정").interactable && lines[0].anchor==Origin && saves==3,
                    "selected equipped list tile moves immediately without saving");
                Click("취소");
                Click("보관함 전체 2");
                var noSpace=Issue(state,2,x.Main,9,0);
                PreviewFull(a,x);
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                Check(InventoryIds().SequenceEqual(StoredIds()) && InventoryIds().Length==3,"full board keeps bag visible");
                Check(Opacity(noSpace)==1,"full-board block remains available");
                Drag("Block "+noSpace.uid,OriginCell);
                Check(Find<Button>("2개 회수 · 교체 확정").interactable &&
                    Find<RectTransform>("Displaced pieces").GetComponentsInChildren<Image>().Length>4 &&
                    root.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("겹치는 블록 2개를 보관함으로 회수하고 배치할까요?")) &&
                    BoardProgress(a,x,0)==(25,25) && saves==3,"full board permits multi-piece replacement");
                Click("취소");
                Check(BoardProgress(a,x,0)==(25,25) && noSpace.owner<0 && saves==3,"cancel all conflicts");
                Click("보관함 · 조합");
                var ingredients=Find<ScrollRect>("Bag blocks").content.GetComponentsInChildren<Button>()
                    .Select(b=>b.name).OrderBy(name=>name);
                Check(ingredients.SequenceEqual(state.blocks.Where(b=>b.owner<0).Select(b=>"Block "+b.uid).OrderBy(name=>name)) &&
                    Eligible(x,noSpace) && saves==3,"manual bag includes locked, unqualified and non-fitting pieces");
                Check(TryBack(frame),"close full-board bag");
                Check(Find<RectTransform>("Glow") && Stats(a,x).boards[0].minimum==3,"glowing four-star board");
                var board=Stats(a,x).boards[0];
                double raw=board.bonus[0]-board.completion;
                Check(Math.Abs(raw*1.45-Bonus(a,x,0))<1e-7,"only selected union stat gets a multiplier");
                Click("강화 선택");
                Check(TryBack(frame),"encore dialog");
                Click("효과 보기  ›");Click("완성 보너스  ›");
                string TierReadout()=>string.Join("|",Find<RectTransform>("Tier effect").GetComponentsInChildren<Text>().Select(t=>t.text));
                var applied=TierReadout();
                Check(Find<Button>("Tier 4").GetComponentsInChildren<Text>().Any(t=>t.text=="적용 중"),"lowest grade marked");
                Click("Tier 1");
                Check(TierReadout()!=applied && saves==3 && Math.Abs(raw*1.45-Bonus(a,x,0))<1e-7,"tier preview is read-only");
                Click("닫기");
                while(Stock(state)<Capacity(a))Issue(state,0,x.Main,0,1);
                var protectedPiece=state.blocks.First(b=>b.owner==x.id && b.board==0);
                protectedPiece.locked=true;
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                Click("장착 7");
                Click("모두 해제");Click("취소");
                Check(saves==3 && Stats(a,x).boards[0].Complete && Stock(state)==Capacity(a),"cancel recall at capacity");
                Click("모두 해제");Click("해제 확정");
                Check(saves==4 && Stock(state)==Capacity(a)+6 && state.blocks.Count(b=>b.heldForLayout)==6 &&
                    other.owner==x.id && other.board==1 && protectedPiece.owner==x.id &&
                    !VisibleButton("모두 해제") && Stats(a,x).boards[0].completion==0,
                    "recall above capacity preserves locked pieces and other boards in one save");
                Click("효과 보기  ›");Click("완성 보너스  ›");
                Check(!Find<RectTransform>("Board completion stats").GetComponentsInChildren<Text>().Any(t=>t.text=="적용 중"),
                    "unfinished board has no active tier");
                Check(TryBack(frame),"close completion stats");

                state.blocks.Clear();
                var lower=Issue(state,0,x.Main,0,2);
                Check(Manual(state,x,0,lower,1,Origin),"upgrade target");
                var higher=Issue(state,1,x.Main,0,0);
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                string replace="★1 → ★2   교체 확정";
                string source="Block "+higher.uid;
                var original=JsonUtility.ToJson(state);
                var item=Find<PuzzleGesture>(source);
                var down=Press(item);
                item.CheckHold(.25f);
                var marks=Find<RectTransform>("Upgrade targets");
                Check(marks.GetComponentsInChildren<Text>().Single().text=="★1" &&
                    !marks.GetComponentsInChildren<Graphic>().Any(c=>c.raycastTarget),"visible non-blocking star label");
                item.OnPointerUp(down);
                TapBlock("Cell "+(Origin+Step));
                Check(VisibleButton(replace) && JsonUtility.ToJson(state)==original,"tap any part of a lower grade piece");
                Drag("Ghost","Cell "+(Origin+Step*3+3),quick:true,gripCell:1);
                Check(VisibleButton("배치 확정") && !VisibleButton(replace) && TryBack(frame),"move away from pending exchange");
                Drag(source,"Cell "+(Origin+Step));
                Check(VisibleButton(replace),"drag snaps to rotated replacement");
                Click("취소");
                Check(JsonUtility.ToJson(state)==original && saves==4,"cancel preserves both blocks");
                Drag(source,OriginCell);
                var pay=root.GetComponentsInChildren<Text>().Single(t=>t.text.StartsWith("교체 후 분당 보수")).text;
                Click(replace);
                Check(higher.owner==x.id && higher.turn==1 && higher.anchor==Origin &&
                    lower.owner==-1 && lower.heldForLayout && saves==5 &&
                    pay.Contains("→ "+a.Work(x).ToString("N0")+"원"),"swap saves once at quoted pay");
                state.blocks.Clear();
                x.xp[1]=x.xp[2]=51562;
                var stock=Issue(state,0,x.Main,0,1);
                root.GetComponentInChildren<PuzzlePanel>().refresh();
                Click("S 판");
                float normal=Find<RectTransform>("Canvas").rect.width;
                Click("판 확대");
                var zoom=Find<ScrollRect>("Board viewport");
                Check((zoom.content.rect.height>zoom.viewport.rect.height || zoom.content.rect.width>zoom.viewport.rect.width) &&
                    Find<RectTransform>("Canvas").rect.width>normal,"S board zoom");
                int center=Origin+3*Step+5;
                Drag("Block "+stock.uid,"Cell "+center);
                Check(Find<Button>("배치 확정").interactable && stock.owner<0 && saves==5,"zoomed drag is provisional");
                Click("전체 보기");
                Click("배치 확정");
                Check(saves==6 && stock.anchor==center && BoardProgress(a,x,3)==(2,100),"same destination after zoom");
                if(width==1460 && height==720)
                {
                    // At the storage cap, expose every item even when the
                    // active board is full and some pieces are locked.
                    state.blocks.RemoveAll(b=>b.owner<0);
                    PreviewFull(a,x);
                    a.rank=3;
                    a.rooms[0]=3;
                    state.storageUpgrades=StorageSlots.Length;
                    for(int i=0;i<MaxStorageCapacity;i++)
                    {
                        var piece=Issue(state,i%4,i%6,i%ShapesOf.Length,(i/7)%4);
                        piece.locked=i%7==0;
                    }
                    Check(Stock(state)==Capacity(a) && Capacity(a)==1000,"full storage fixture");
                    Click("C 판");
                    Check(VisibleButton("보관함 전체 1000"),"entire stock count");
                    var allIds=new System.Collections.Generic.HashSet<string>();
                    var catalogue=Find<ScrollRect>("Inventory blocks");
                    float bottom=catalogue.content.rect.height-catalogue.viewport.rect.height;
                    float step=catalogue.viewport.rect.height*.68f;
                    void ScrollAt(float position)
                    {
                        catalogue.content.anchoredPosition=new Vector2(0,position);
                        catalogue.onValueChanged.Invoke(new Vector2(0,1-position/bottom));
                        Check(InventoryIds().Length<=120,"bounded visible cards");
                        allIds.UnionWith(InventoryIds());
                    }
                    for(float y=0;y<bottom;y+=step)ScrollAt(y);
                    ScrollAt(bottom);
                    Check(allIds.SetEquals(StoredIds()) && allIds.Count==1000 &&
                        saves==6,"all 1000 blocks reachable with no placement or lock filtering");
                    Click("성급 전체");Click("4★");
                    Click("크기 전체");Click("4칸");
                    Click("효과 전체");Click("경험치");
                    string[] filtered=state.blocks.Where(b=>b.owner<0 && b.grade==3 && Count(b)==4 && b.trait==1)
                        .OrderBy(b=>b.shape).ThenBy(b=>b.uid).Select(b=>"Block "+b.uid).ToArray();
                    Check(filtered.Length>0 && InventoryIds().SequenceEqual(filtered) &&
                        root.GetComponentsInChildren<Text>().Any(t=>t.text==$"검색 결과 {filtered.Length:N0} / 1,000개"),
                        "combined grade, size and effect filters");
                    Check(InventoryIds().All(id=>state.blocks.Any(b=>id=="Block "+b.uid && b.owner<0)) && saves==6,
                        "filters preserve stock and include locked results");
                    Click("초기화");
                    Click("S 판");
                    Check(InventoryIds().Length<120 && InventoryIds().SequenceEqual(StoredIds().Take(InventoryIds().Length)),
                        "board tabs open the top of the continuous list");
                }
                Debug.Log($"PUZZLE DRAG PASS size={width}x{height} overlap=full,partial rotation=ok swap=tap,drag,cancel,commit zoom=S");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
#endif
