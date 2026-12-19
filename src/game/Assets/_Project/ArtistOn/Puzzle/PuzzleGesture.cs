using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed class PuzzleGesture : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        internal Action tap;
        internal Action<PointerEventData> begin,move,end;
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) tap(); }
        public void OnBeginDrag(PointerEventData e) { e.eligibleForClick=false; begin(e); }
        public void OnDrag(PointerEventData e) => move(e);
        public void OnEndDrag(PointerEventData e) => end(e);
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

            void Attach(RectTransform tile,PuzzleBlock block,int index)
            {
                tile.GetComponent<Image>().raycastTarget=true;
                var touch=tile.gameObject.AddComponent<PuzzleGesture>();
                touch.tap=()=>{ if (dragging) return; if (index!=0) Tap(index); else Select(block==selected?null:block); };
                touch.begin=e=>{
                    if (dragging || (block==null && !Editable) || (block!=null && block.locked)) return;
                    int oldTarget=target;
                    if (block!=null && block!=selected) { Pick(block); oldTarget=0; }
                    dragging=true; finger=e.pointerId;
                    grip=index!=0 && block!=null?index-block.anchor:0;
                    if (oldTarget!=0 && Array.IndexOf(Shape(selected,turn),index-oldTarget)>=0)
                        grip=index-oldTarget;
                    target=-1; removing=false;
                    if (placedGhost) placedGhost.gameObject.SetActive(false);
                    ghost=Ghost(page,0,true);
                };
                touch.move=Drag;
                touch.end=e=>{
                    if (!dragging || finger!=e.pointerId) return;
                    Drag(e);
                    dragging=false;
                    if (target==0 && !removing) {
                        Pick(selected);
                        hint="퍼즐판에 끌어 놓아 주세요";
                    } else hint=null;
                    Draw();
                };
            }

            public void CancelDrag()
            {
                if (!dragging) return;
                dragging=false;Pick(null);Draw();
            }
            static int Row(int d) => (d+Step/2)/Step;
            static int Col(int d) => d-Row(d)*Step;
            RectTransform Ghost(RectTransform p,int anchor,bool valid)
            {
                var group=Ui.Node(p,"Placement preview");
                int d=anchor==0?0:anchor-Origin;
                Ui.Place(group,Col(d)*unit,Row(d)*unit,unit,unit);
                foreach (int point in Shape(selected,turn)) {
                    int slot=anchor+point;
                    if (anchor!=0 && ((uint)slot>=Size || grid.map.weight[slot]==0)) continue;
                    var cell=Box(group,"Ghost",Col(point)*unit+1,Row(point)*unit+1,unit-2,unit-2,
                        valid?Ink[selected.trait]:Theme.Coral,6);
                    Edge(cell,Color.white,6,2);
                }
                return group;
            }

            void Drag(PointerEventData e)
            {
                if (!dragging || finger!=e.pointerId) return;
                Local(playfield,e,out var point);
                int x=Mathf.FloorToInt(point.x/unit),y=Mathf.FloorToInt(point.y/unit);
                bool inside=x>=0 && y>=0 && x<grid.map.w && y<grid.map.h;
                bool release=!inside && selected.owner>=0 &&
                    RectTransformUtility.RectangleContainsScreenPoint(inventory,e.position,e.pressEventCamera);
                int destination=inside?Origin+y*Step+x-grip:0;
                if (!inside) {
                    Local(page,e,out var cursor);
                    ghost.anchoredPosition=new Vector2(cursor.x-unit*.5f,-cursor.y+unit*.5f);
                } else {
                    Local(page,e,out var cursor);
                    ghost.anchoredPosition=new Vector2(cursor.x-point.x+(x-Col(grip))*unit,
                        -cursor.y+point.y-(y-Row(grip))*unit);
                }
                ghost.gameObject.SetActive(!release);
                if (target==destination && removing==release) return;
                target=destination; removing=release;
                preview=Modified?Preview(State,artist,rank,selected,turn,target,removing):null;
                foreach (Transform t in ghost)
                    t.GetComponent<Image>().color=inside && preview==null && !SameSlot?
                        Theme.Coral:Ink[selected.trait];
                UpdateValues();
            }
        }
    }
}
