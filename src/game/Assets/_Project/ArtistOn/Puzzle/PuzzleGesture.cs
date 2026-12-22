using System;
using System.Collections;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed class PuzzleGesture : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
        IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal const float HoldSeconds=.25f;
        internal bool dragImmediately;
        internal Action tap,cancel;
        internal Func<PointerEventData,bool> begin;
        internal Action<PointerEventData> move;
        internal Action<PointerEventData,bool> end;
        internal ScrollRect list;
        PointerEventData press;
        internal bool HasPointer=>press!=null;
        bool scrolling,held,moved;
        float pressedAt,slop;

        public void OnPointerDown(PointerEventData e)
        {
            if(press!=null || e.button!=PointerEventData.InputButton.Left){e.eligibleForClick=false;return;}
            press=e;
            pressedAt=Time.unscaledTime;
            slop=Mathf.Clamp(Screen.dpi*.04f,8,24); // Ignore about 1 mm of finger jitter.
            held=moved=scrolling=false;
            if(list)list.OnInitializePotentialDrag(e);
            if(Application.isPlaying && begin!=null)StartCoroutine(WaitForHold());
        }

        // Only the pressed tile needs a timer. The finger can stay completely
        // still and receive a selection before Unity sends any drag events.
        IEnumerator WaitForHold()
        {
            yield return new WaitForSecondsRealtime(HoldSeconds);
            CheckHold(HoldSeconds);
        }

        internal void CheckHold(float elapsed)
        {
            if(press==null || held || scrolling)return;
            // Re-grab the selection as soon as the finger moves past the tap
            // tolerance. A stationary touch still follows the normal tap path.
            if(elapsed<HoldSeconds && !(dragImmediately && moved))return;
            held=begin?.Invoke(press)==true;
            if(held)press.eligibleForClick=false;
        }
        public void OnPointerClick(PointerEventData e) { if(e.eligibleForClick && !moved && !held)tap(); }
        public void OnBeginDrag(PointerEventData e)
        {
            if(press==e)CheckHold(Time.unscaledTime-pressedAt);
        }
        public void OnDrag(PointerEventData e)
        {
            if(press!=e)return;
            if(!moved)
            {
                if((e.position-e.pressPosition).sqrMagnitude<slop*slop)return;
                moved=true;
                CheckHold(Time.unscaledTime-pressedAt);
                e.eligibleForClick=false;
                // A swipe stays a swipe, even when it reaches the board.
                scrolling=!held;
                if(scrolling && list)list.OnBeginDrag(e);
            }
            if(held)move(e);
            else if(list)list.OnDrag(e);
        }
        public void OnEndDrag(PointerEventData e) => OnPointerUp(e);
        public void OnPointerUp(PointerEventData e)
        {
            if(press!=e)return;
            press=null; // PointerUp and EndDrag may both fire for one release.
            StopAllCoroutines();
            if(scrolling && list)list.OnEndDrag(e);
            if(!held)return;
            // uGUI clears the current hit for TouchPhase.Canceled.
            if(!e.pointerCurrentRaycast.gameObject)cancel();
            else end(e,moved);
        }
        void OnApplicationPause(bool paused)
        {
            if(!paused || press==null)return;
            press.eligibleForClick=false;
            if(scrolling && list)list.OnEndDrag(press);
            press=null;StopAllCoroutines();
            if(held)cancel();
        }
    }

    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            bool dragging;
            int finger,grip;
            RectTransform ghost,placedGhost;
            Text recallPrompt;

            static void Local(RectTransform rt,PointerEventData e,out Vector2 result)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,e.position,e.pressEventCamera,out result);
                result.y=-result.y;
            }

            Vector2 BoardAnchorOnPage(int anchor)
            {
                int offset=anchor-Origin;
                return (Vector2)page.InverseTransformPoint(playfield.TransformPoint(
                    new Vector3(Col(offset)*unit,-Row(offset)*unit)));
            }

            Grid vacant;
            void Attach(RectTransform tile,PuzzleBlock block,int index,bool projected=false)
            {
                tile.GetComponent<Image>().raycastTarget=true;
                var touch=tile.gameObject.AddComponent<PuzzleGesture>();
                touch.list=!projected && index==0?inventoryScroll:boardPan;
                touch.tap=()=>{
                    if(dragging || projected)return;
                    if(index!=0)Tap(index);
                    else Select(block==selected?null:block);
                };
                if(block==null || Restriction(block)!=null)return;
                touch.dragImmediately=block==selected;
                touch.cancel=CancelDrag;
                touch.begin=e=>{
                    if(dragging || block.locked || rank>artist.Rank || !State.blocks.Contains(block))return false;
                    // The pointer owner must stay enabled until EndDrag. Only hide
                    // its graphics while replacing the previous, uncommitted move.
                    if(placedGhost)
                    {
                        var group=placedGhost.gameObject.AddComponent<CanvasGroup>();
                        group.alpha=0;group.blocksRaycasts=false;
                    }
                    if(tray)tray.gameObject.SetActive(false);
                    if(originMask)originMask.gameObject.SetActive(false);
                    if(block!=selected || (!projected && index!=0))Pick(block);
                    UpdateBlockCard();
                    ClearChanges();
                    snap=null;
                    dragOverlaps.Clear();
                    MarkDisplaced(dragOverlaps);
                    ShowTargets();
                    if(statusLabel!=null)
                    {
                        statusLabel.color=guide!=null?Gold:Mint;
                        statusLabel.text=guide!=null?GuideHint:"선택했어요. 손을 떼지 않고 끌어 주세요";
                    }
                    dragging=true;finger=e.pointerId;
                    grip=projected?index-target:index!=0?index-block.anchor:0;
                    vacant=new Grid(State,artist,rank,selected);
                    ghost=null;recallPrompt=null;
                    if(index==0)Edge(tile,Mint,10,3);
                    else
                    {
                        HideOrigin();
                        if(block.owner>=0)ShowRecallTarget();
                        ghost=Ghost(page,NoSlot,true);
                        ghost.anchoredPosition=BoardAnchorOnPage(projected?target:block.anchor);
                    }
                    return true;
                };
                touch.move=Drag;
                touch.end=(e,moved)=>{
                    if(!dragging || finger!=e.pointerId)return;
                    if(moved)Drag(e);
                    dragging=false;vacant=null;
                    if(!moved){Draw();return;}
                    if(removing)
                    {
                        preview=Preview(State,artist,rank,selected,turn,NoSlot,true);
                        if(preview!=null){Commit();return;}
                    }
                    if(snap!=null){turn=snap.turn;target=snap.anchor;snap=null;}
                    if(target==NoSlot)Pick(null);
                    else hint=null;
                    Draw();
                };
            }

            void ShowRecallTarget()
            {
                // Only cover the list. Keep the selected block's stats legible.
                float w=inventory.rect.width;
                Edge(inventory,Gold,14,3);
                var zone=Box(inventory,"Recall drop",12,66,w-24,106,Theme.Hex(0x101D31,.95f),12);
                Edge(zone,Gold,12,2);
                Label(zone,"장착 해제",8,10,w-40,40,21,Gold,true,TextAnchor.MiddleCenter);
                recallPrompt=Label(zone,"여기로 끌어 놓으면 보관함으로 돌아가요",8,51,w-40,40,17,Theme.Ink,true,TextAnchor.MiddleCenter);
            }

            public void CancelDrag()
            {
                if(!dragging)return;
                dragging=false;vacant=null;Pick(null);Draw();
            }

            RectTransform Ghost(RectTransform parent,int anchor,bool valid)
            {
                bool placed=anchor!=NoSlot;
                var group=Ui.Node(parent,"Placement preview");
                int d=placed?anchor-Origin:0;
                Ui.Place(group,Col(d)*unit,Row(d)*unit,unit,unit);
                foreach(int offset in Shape(selected,turn))
                {
                    var cell=Box(group,"Ghost",Col(offset)*unit+1,Row(offset)*unit+1,unit-2,unit-2,
                        valid?Ink[selected.trait]:Theme.Hex(0xED6972),6);
                    Edge(cell,valid?Color.white:Theme.Hex(0xFFC7BF),6,2);
                    MakeEffectBadge(cell);
                    if(placed)SetGhostEffect(cell,anchor+offset,valid);
                    if(!placed)continue;
                    int slot=anchor+offset;
                    bool outside=(uint)slot>=Size || grid.map.weight[slot]==0;
                    bool occupied=!outside && grid.filled[slot]!=null && grid.filled[slot]!=selected;
                    if(!valid && (outside || occupied))
                        Ui.Icon(cell,"close",unit*.47f,Color.white,unit*.25f,unit*.25f);
                    // 겹친 상태에서도 선택한 블록이 드래그를 받으며 손가락이 누른 칸을 유지한다. 확정 가능 여부는 미리보기에서 따로 판단한다.
                    Attach(cell,selected,slot,true);
                }
                return group;
            }

            void Drag(PointerEventData e)
            {
                if(!dragging || finger!=e.pointerId)return;
                Local(playfield,e,out var point);
                Local(page,e,out var cursor);
                int x=Mathf.FloorToInt(point.x/unit),y=Mathf.FloorToInt(point.y/unit);
                bool inView=boardViewport && RectTransformUtility.RectangleContainsScreenPoint(boardViewport,e.position,e.pressEventCamera);
                bool inside=inView && x>=0 && y>=0 && x<grid.map.w && y<grid.map.h;
                bool bag=!inside && RectTransformUtility.RectangleContainsScreenPoint(inventory,e.position,e.pressEventCamera);
                // An equipped list tile must first leave the inventory. A tiny
                // movement on the tile itself should never recall a block.
                if(!ghost)
                {
                    HideOrigin();
                    ghost=Ghost(page,NoSlot,true);
                }
                if(!bag && selected.owner>=0 && !recallPrompt)ShowRecallTarget();
                bool release=bag && recallPrompt;
                // Use the same anchor while dragging and after release. Outside
                // the board's one-cell margin, the block follows the pointer freely.
                bool near=inView && !bag && x>=-1 && x<=grid.map.w && y>=-1 && y<=grid.map.h;
                int destination=near?Origin+y*Step+x-grip:NoSlot;
                ghost.anchoredPosition=destination!=NoSlot?BoardAnchorOnPage(destination):
                    new Vector2(cursor.x-unit*.5f-Col(grip)*unit,-cursor.y+unit*.5f+Row(grip)*unit);
                if(recallPrompt && removing!=release)
                    recallPrompt.text=release?"손을 떼면 장착이 해제돼요":"여기로 끌어 놓으면 보관함으로 돌아가요";
                // 손가락이 가리킨 기존 블록을 기준으로 회전 미리보기를 보여 준다. 벗어나면 방향과 잡은 위치를 복원한다. 확정할 때만 재고를 바꾼다.
                var under=inside?grid.filled[Origin+y*Step+x]:null;
                var replacement=UpgradeFits(grid,artist,selected,under,out _)?under:null;
                if(replacement!=snap)
                {
                    snap=replacement;
                    int child=0;
                    foreach(int offset in Shape(selected,snap?.turn??turn))
                    {
                        var rt=(RectTransform)ghost.GetChild(child++);
                        rt.anchoredPosition=new Vector2(Col(offset)*unit+1,-Row(offset)*unit-1);
                        rt.GetComponent<Image>().color=snap==null?Ink[selected.trait]:Theme.Alpha(Ink[selected.trait],.5f);
                    }
                }
                if(snap!=null)
                {
                    vacant.CollectOverlaps(selected,snap.turn,snap.anchor,dragOverlaps);
                    MarkDisplaced(dragOverlaps);
                    ghost.anchoredPosition=BoardAnchorOnPage(snap.anchor);
                    GhostEffects(snap.anchor,snap.turn,true);
                    string replacementSynergy=PlacementSynergy(snap.anchor,snap.turn);
                    synergyLegend.text=replacementSynergy.Length>0?"교체 후   "+replacementSynergy:"블록 교체";
                    if(statusLabel!=null)
                    {
                        statusLabel.color=Gold;
                        statusLabel.text=$"★{snap.grade+1} → ★{selected.grade+1}   ·   손을 떼고 교체를 확인하세요";
                    }
                    return;
                }
                target=destination;removing=release;
                dragOverlaps.Clear();
                bool ok=inside && vacant.CollectOverlaps(selected,turn,target,dragOverlaps);
                MarkDisplaced(dragOverlaps);
                Color c=ok?Ink[selected.trait]:release?Gold:Theme.Hex(0xED6972);
                foreach(Transform t in ghost)t.GetComponent<Image>().color=c;
                GhostEffects(destination,turn,ok);
                string synergy=ok?PlacementSynergy(destination,turn):"";
                synergyLegend.text=synergy.Length>0?"배치 시   "+synergy:"색상 일치 ×2  ·  특수 칸 ×2";
                if(statusLabel)
                {
                    statusLabel.color=dragOverlaps.Count>0?Gold:ok?Mint:release?Gold:Theme.Coral;
                    statusLabel.text=release?"보관함으로 회수":ok?(dragOverlaps.Count>0?
                        "겹치는 블록 "+dragOverlaps.Count+"개를 회수합니다. 손을 떼고 확인하세요.":"손을 떼고 위치를 확정하세요"):
                        bag?"배치 취소":"잠긴 블록이나 판 밖에는 놓을 수 없어요";
                }
            }
        }
    }
}
