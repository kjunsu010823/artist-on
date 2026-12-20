#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal const int SageTopRight=Origin+4;
        internal static (PuzzleBlock vertical,PuzzleBlock horizontal,PuzzleBlock upper) SeedExchange(Agency a)
        {
            var sage=a.Find(1);
            var state=a.puzzle;
            a.Find(0).xp[1]=sage.xp[1]=180;
            var one=Issue(state,0,1,0,2);
            var two=Issue(state,0,1,0,1);
            if(!Manual(state,sage,0,one,1,Origin+Step+5) || !Manual(state,sage,0,two,0,Origin+4*Step+1))
                throw new InvalidOperationException("Sage puzzle fixture");
            return (one,two,Issue(state,1,1,0,0));
        }
    }

    public sealed partial class ArtistOnApp
    {
        static readonly string[] PuzzleShots={"PuzzleMembers","PuzzleEligible","PuzzleHold","PuzzleExchange","PuzzleDone",
            "PuzzleOverlap","PuzzleMoved","PuzzleFull","PuzzleChoice","PuzzleMix","PuzzleFit","PuzzleAlert"};

        void PuzzleReview(string label)
        {
            void Check(bool ok)
            {
                if(!ok)throw new InvalidOperationException($"Puzzle view {label} {w}x{h}");
            }
            int Count(string name)=>view.GetComponentsInChildren<RectTransform>().Count(t=>t.name==name);
            if(label is "PuzzleFull" or "PuzzleChoice" or "PuzzleMix" or "PuzzleFit" or "PuzzleAlert")
            {
                a.puzzle.autoMix=-1;
                Puzzles.Advance(a,36000);
                RefreshHud();
                Check(Puzzles.IsFull(a) && Count("Full puzzle storage")==1);
                var stock=JsonUtility.ToJson(a.puzzle);
                if(label!="PuzzleFull")
                {
                    TapSeat("Next action");
                    Check(Count("Storage choice")==1);
                    TapSeat("닫기");
                    Check(!review && page==Page.Home && Count("Storage choice")==0);
                    if(label=="PuzzleAlert")
                    {
                        Go(Page.Alerts);
                        TapSeat("Storage alert");
                        Check(Count("Storage choice")==1);
                    }
                    else
                    {
                        TapSeat("Next action");
                        if(label=="PuzzleFit"){TapSeat("퍼즐 맞추기");Check(page==Page.PuzzleRoster);}
                        if(label=="PuzzleMix"){TapSeat("조합하기");Check(page==Page.Puzzle && Count("Mix sheet")==1);}
                    }
                }
                Check(JsonUtility.ToJson(a.puzzle)==stock);
                Debug.Log("PUZZLE STORAGE PASS "+label+" width="+w);
                return;
            }
            var (old,other,next)=Puzzles.SeedExchange(a);
            var stockBefore=JsonUtility.ToJson(a.puzzle);
            HomeMenu(false);
            TapSeat("외주 퍼즐");
            Check(page==Page.PuzzleRoster && Count("Upgrade available")==2);
            if(label=="PuzzleMembers")return;
            TapSeat("Puzzle 세이지");
            Canvas.ForceUpdateCanvases();
            Check(artist==1 && Count("Upgrade available")==2);
            if(label=="PuzzleEligible")return;
            if(label is "PuzzleOverlap" or "PuzzleMoved")
            {
                void Drag(PuzzleGesture source,int destination,bool hold)
                {
                    var target=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Cell "+destination);
                    Vector2 Point(RectTransform r)=>RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,r.TransformPoint(r.rect.center));
                    var ray=new RaycastResult{gameObject=source.gameObject,module=GetComponent<GraphicRaycaster>()};
                    var point=Point((RectTransform)source.transform);
                    var pointer=new PointerEventData(null){position=point,pressPosition=point,eligibleForClick=true,
                        pointerPressRaycast=ray,pointerCurrentRaycast=ray};
                    source.OnPointerDown(pointer);
                    if(hold)source.CheckHold(PuzzleGesture.HoldSeconds);
                    source.OnBeginDrag(pointer);
                    pointer.position=Point(target);
                    source.OnDrag(pointer);
                    source.OnPointerUp(pointer);
                    source.OnEndDrag(pointer);
                    Canvas.ForceUpdateCanvases();
                }
                var same=a.puzzle.blocks.First(b=>b.owner<0 && !b.locked && b.grade==other.grade && b.shape==other.shape);
                Drag(view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Block "+same.uid),other.anchor,true);
                Button Confirm()=>view.GetComponentsInChildren<Button>().Single(b=>b.name=="배치 확정");
                var overlap=view.GetComponentsInChildren<PuzzleGesture>().Where(t=>t.name=="Ghost").ToArray();
                Check(!Confirm().interactable && overlap.Length==2 && overlap.All(t=>t.dragImmediately));
                if(label=="PuzzleMoved")
                {
                    Drag(overlap[1],Puzzles.SageTopRight,false);
                    Check(Confirm().interactable);
                }
                Check(JsonUtility.ToJson(a.puzzle)==stockBefore);
                Debug.Log("PUZZLE OVERLAP PASS "+label+" width="+w);
                return;
            }
            var tile=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Block "+next.uid);
            var e=new PointerEventData(null){eligibleForClick=true,pointerCurrentRaycast=new RaycastResult{gameObject=tile.gameObject}};
            tile.OnPointerDown(e);
            tile.CheckHold(PuzzleGesture.HoldSeconds);
            Check(!e.eligibleForClick && Count("Equipped stars")==2 && JsonUtility.ToJson(a.puzzle)==stockBefore);
            if(label=="PuzzleHold")return;
            tile.OnPointerUp(e);
            Check(Count("Equipped stars")==2);
            var cell=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Cell "+old.anchor);
            var tap=new PointerEventData(null){eligibleForClick=true};
            cell.OnPointerDown(tap);cell.OnPointerUp(tap);cell.OnPointerClick(tap);
            Check(Count("★1 → ★2   교체 확정")==1 && JsonUtility.ToJson(a.puzzle)==stockBefore);
            if(label=="PuzzleExchange")return;
            TapSeat("★1 → ★2   교체 확정");
            Check(old.owner==-1 && old.heldForLayout && next.owner==1 && next.anchor==old.anchor &&
                next.turn==old.turn && other.owner==1 && Count("Upgrade available")==0);
            Debug.Log("PUZZLE EXCHANGE PASS width="+w);
        }
    }
}
#endif
