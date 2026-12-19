using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed class PuzzleGesture : MonoBehaviour, IPointerClickHandler, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Action tap;
        internal Action<PointerEventData> begin,move,end;
        internal ScrollRect list;
        internal RectTransform board;
        bool scrolling;
        float pressed;
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) tap(); }
        public void OnInitializePotentialDrag(PointerEventData e)
        {
            pressed=Time.unscaledTime;
            if(list)list.OnInitializePotentialDrag(e);
        }
        public void OnBeginDrag(PointerEventData e)
        {
            e.eligibleForClick=false;
            // A quick vertical swipe inside the inventory scrolls it. Holding
            // briefly or dragging toward the board directly moves the piece.
            var delta=e.position-e.pressPosition;
            scrolling=list && list.content.rect.height>list.viewport.rect.height &&
                Time.unscaledTime-pressed<.2f && Mathf.Abs(delta.y)>Mathf.Abs(delta.x) &&
                RectTransformUtility.RectangleContainsScreenPoint(list.viewport,e.position,e.pressEventCamera);
            if(scrolling)list.OnBeginDrag(e);
            else begin(e);
        }
        public void OnDrag(PointerEventData e)
        {
            if(scrolling)
            {
                if(!RectTransformUtility.RectangleContainsScreenPoint(board,e.position,e.pressEventCamera))
                {
                    list.OnDrag(e);
                    return;
                }
                // Portrait: the board is directly above the list. A swipe can
                // continue onto it without lifting and grabbing the tile again.
                list.OnEndDrag(e);list.StopMovement();scrolling=false;
                begin(e);
            }
            move(e);
        }
        public void OnEndDrag(PointerEventData e)
        {
            if(scrolling){list.OnEndDrag(e);scrolling=false;}
            else end(e);
        }
    }

    public static partial class Puzzles
    {
        sealed partial class Panel
        {
            bool dragging;
            int finger,grip;
            RectTransform ghost,placedGhost;

            static void Local(RectTransform rt,PointerEventData e,out Vector2 result)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(rt,e.position,e.pressEventCamera,out result);
                result.y=-result.y;
            }

            Grid vacant;
            void Attach(RectTransform tile,PuzzleBlock block,int index,bool projected=false)
            {
                tile.GetComponent<Image>().raycastTarget=true;
                var touch=tile.gameObject.AddComponent<PuzzleGesture>();
                if(!projected && index==0){touch.list=inventoryScroll;touch.board=playfield;}
                touch.tap=()=>{
                    if(dragging || projected)return;
                    if(index!=0)Tap(index);
                    else Select(block==selected?null:block);
                };
                touch.begin=e=>{
                    if(dragging || block==null || rank>artist.Rank || !State.blocks.Contains(block))return;
                    if(PlacementLimit(block)!=Restriction.None)
                    {
                        if(statusLabel)statusLabel.text=PlacementHelp(block);
                        return;
                    }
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
                    ClearChanges();
                    if(statusLabel)statusLabel.text="놓을 자리를 선택하세요";
                    dragging=true;finger=e.pointerId;
                    grip=projected?index-target:index!=0?index-block.anchor:0;
                    HideOrigin();
                    vacant=new Grid(State,artist,rank,selected);
                    target=NoSlot;removing=false;
                    ghost=Ghost(page,NoSlot,true);
                    Drag(e);
                };
                touch.move=Drag;
                touch.end=e=>{
                    // An unavailable piece can still be inspected. Switch only
                    // on release so the scroll view keeps its pointer owner.
                    if(!dragging && block!=null && State.blocks.Contains(block) &&
                        PlacementLimit(block)!=Restriction.None){Select(block);return;}
                    if(!dragging || finger!=e.pointerId)return;
                    Drag(e);
                    dragging=false;vacant=null;
                    if(target==NoSlot && !removing)Pick(null);
                    else hint=null;
                    Draw();
                };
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
                    if(!placed)continue;
                    int slot=anchor+offset;
                    bool outside=(uint)slot>=Size || grid.map.weight[slot]==0;
                    bool occupied=!outside && grid.filled[slot]!=null && grid.filled[slot]!=selected;
                    if(outside || occupied)
                        Ui.Icon(cell,"close",unit*.47f,Color.white,unit*.25f,unit*.25f);
                    // A blocked cell must still allow the resident block to be grabbed.
                    if(!occupied)Attach(cell,selected,slot,true);
                }
                return group;
            }

            void Drag(PointerEventData e)
            {
                if(!dragging || finger!=e.pointerId)return;
                Local(playfield,e,out var point);
                Local(page,e,out var cursor);
                int x=Mathf.FloorToInt(point.x/unit),y=Mathf.FloorToInt(point.y/unit);
                bool inside=x>=0 && y>=0 && x<grid.map.w && y<grid.map.h;
                bool bag=!inside && RectTransformUtility.RectangleContainsScreenPoint(inventory,e.position,e.pressEventCamera);
                bool release=bag && selected.owner>=0;
                // Keep dropped off-board previews within one cell of the edge.
                int destination=bag?NoSlot:Origin+Mathf.Clamp(y,-1,grid.map.h)*Step+Mathf.Clamp(x,-1,grid.map.w)-grip;
                float px=inside?cursor.x-point.x+x*unit:cursor.x-unit*.5f;
                float py=inside?cursor.y-point.y+y*unit:cursor.y-unit*.5f;
                ghost.anchoredPosition=new Vector2(px-Col(grip)*unit,-py+Row(grip)*unit);
                if(target==destination && removing==release && !bag)return;
                target=destination;removing=release;
                bool ok=inside && vacant.Fits(selected,turn,target);
                Color c=ok?Ink[selected.trait]:release?Gold:Theme.Hex(0xED6972);
                foreach(Transform t in ghost)t.GetComponent<Image>().color=c;
                if(statusLabel)
                {
                    statusLabel.color=ok?Mint:release?Gold:Theme.Coral;
                    statusLabel.text=release?"보관함으로 회수":ok?"손을 떼고 위치를 확정하세요":bag?"배치 취소":"놓을 수 없는 위치예요";
                }
            }
        }
    }
}
