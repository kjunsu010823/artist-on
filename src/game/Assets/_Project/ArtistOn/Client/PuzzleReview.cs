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
        internal static void SeedMix(Agency a,string label)
        {
            a.staff[0]=3;
            a.puzzle.autoMix=-1;
            a.puzzle.blocks.RemoveAll(b=>b.owner<0);
            int[] quantities=label switch {
                "MixMany" or "MixTail"=>new[]{30,30,33,36},
                "MixFour"=>new[]{0,0,0,3},
                "MixPair"=>new[]{9},
                _=>new[]{3}
            };
            for(int g=0;g<quantities.Length;g++)
                for(int i=0;i<quantities[g];i++)Issue(a.puzzle,g,i%6,i%20,i%5);
        }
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
            "PuzzleOverlap","PuzzleMoved","PuzzleFull","PuzzleChoice","PuzzleMix","PuzzleFit","PuzzleAlert",
            "MixSingle","MixPair","MixMany","MixFour","MixTail"};

        void PuzzleReview(string label)
        {
            void Check(bool ok)
            {
                if(!ok)throw new InvalidOperationException($"Puzzle view {label} {w}x{h}");
            }
            int Count(string name)=>view.GetComponentsInChildren<RectTransform>().Count(t=>t.name==name);
            if(label.StartsWith("Mix",StringComparison.Ordinal))
            {
                Puzzles.SeedMix(a,label);
                int n=a.puzzle.blocks.Count(b=>b.owner<0);
                int first=a.puzzle.nextId;
                OpenMix();
                if(label=="MixSingle")
                {
                    TapSeat("보관함 · 직접 선택");
                    foreach(int id in a.puzzle.blocks.Where(b=>b.owner<0).Select(b=>b.uid).ToArray())TapSeat("Block "+id);
                    TapSeat("조합");
                }
                else
                {
                    if(label is "MixMany" or "MixFour" or "MixTail")TapSeat("4★");
                    TapSeat("일괄 선택    "+n+"개");
                }
                a.seed=10047;
                TapSeat(label=="MixSingle"?"조합 확정":"조합하기   "+n/3+"회");
                Check(a.puzzle.blocks.Count(b=>b.uid>=first)==n/3);
                Check(Count("Mix result")==1);
                Canvas.ForceUpdateCanvases();
                var result=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Mix result");
                var accept=result.GetComponentsInChildren<Button>().Single(b=>b.name=="확인");
                var awarded=a.puzzle.blocks.Where(b=>b.uid>=first).OrderByDescending(b=>b.grade).ThenBy(b=>b.uid).ToArray();
                var cards=result.GetComponentsInChildren<RectTransform>().Where(t=>t.name.StartsWith("Award ") &&
                    int.TryParse(t.name.Substring(6),out _)).ToArray();
                Check(cards.Select(t=>t.name).SequenceEqual(awarded.Select(b=>"Award "+b.uid)));
                foreach(var group in awarded.GroupBy(b=>b.grade))
                {
                    var header=result.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Award grade "+group.Key);
                    string status=header.GetComponentInChildren<Text>().text;
                    Check(status.StartsWith(new string('★',group.Key+1)+" ",StringComparison.Ordinal));
                    Check(status.Contains(label=="MixSingle"?"승급":label=="MixFour"?"재추첨":group.Count()+"개"));
                }
                Check(accept.GetComponent<RectTransform>().rect.height>=60 && !accept.GetComponentInParent<ScrollRect>());
                if(label is "MixMany" or "MixTail")
                {
                    var list=result.GetComponentInChildren<ScrollRect>();
                    var position=accept.transform.position;
                    Check(list.content.rect.height>list.viewport.rect.height);
                    if(label=="MixTail")
                    {
                        list.verticalNormalizedPosition=0;
                        // 离线截图没有 LateUpdate，手动同步滚动条的位置。
                        list.onValueChanged.Invoke(list.normalizedPosition);
                    }
                    Canvas.ForceUpdateCanvases();
                    var edge=label=="MixTail"?cards.Last():cards.First();
                    var local=RectTransformUtility.CalculateRelativeRectTransformBounds(list.viewport,edge);
                    Check(position==accept.transform.position && local.min.y>=list.viewport.rect.yMin-1 && local.max.y<=list.viewport.rect.yMax+1);
                }
                Debug.Log($"PUZZLE RESULT PASS {label} size={w}x{h} inputs={n} awards={cards.Length}");
                return;
            }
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
