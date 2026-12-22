#if UNITY_EDITOR || (ARTIST_ON_STAGE && UNITY_ANDROID)
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        internal static void SeedBoardGrades(Agency a,bool full=false)
        {
            var s=a.puzzle;
            s.blocks.Clear();
            s.revision++;
            foreach(var x in a.artists)
            {
                Array.Clear(x.xp,0,x.xp.Length);
                x.xp[x.Main]=new[]{0,790,17200,51562}[x.id];
                if(x.id==3){x.xp[0]=51562;x.xp[1]=51562;}
                x.job=x.rest=0;
                for(int r=0;r<=x.Rank;r++)
                {
                    var board=new Grid(s,x,r);
                    int count=0;
                    foreach(int anchor in board.map.cells)
                    {
                        if(count>=4+r*3)break;
                        var piece=new PuzzleBlock{shape=count%3==0?2:0};
                        if(!board.Fits(piece,0,anchor))continue;
                        var block=Issue(s,Math.Min(x.Skill(x.Main),count%4),x.Main,piece.shape,count%4);
                        board.Add(block,0,anchor);
                        Put(s,x,r,block,0,anchor);
                        count++;
                    }
                }
            }
            if(full){a.rank=2;a.rooms[0]=2;}
            int stock=full?Capacity(a):10;
            for(int i=0;i<stock;i++)Issue(s,i%4,i<4?a.Find(2).Main:2,i%8,i%4);
        }

        internal static PuzzleBlock SeedSynergy(Agency a,int grade,bool complete)
        {
            var member=a.Find(0);
            member.potential=0; // Exercise the relaxed 4-star route at session Lv.61.
            Array.Clear(member.xp,0,member.xp.Length);
            member.xp[member.Main]=1040;
            var state=a.puzzle;
            state.blocks.Clear();
            state.revision++;
            state.encore[0]=1;
            state.autoMix=-1;
            // Five horizontal pieces tile the practice room. The second row
            // contains a turquoise ×2 zone, which becomes ×4 when matched.
            PuzzleBlock waiting=null;
            for(int row=0;row<5;row++)
            {
                int trait=new[]{1,1,0,2,3}[row];
                var block=Issue(state,grade,member.Main,9,trait);
                if(row==1 && !complete){waiting=block;continue;}
                if(!Manual(state,member,0,block,0,Origin+row*Step))
                    throw new InvalidOperationException("Synergy fixture placement failed");
            }
            for(int i=0;i<9;i++)Issue(state,i%4,member.Main,i%4,i%4);
            return waiting;
        }
    }
#if UNITY_EDITOR
    public static partial class Puzzles
    {
        internal const int SageTopRight=Origin+4;
        internal static PuzzleBlock SeedMultiOverlap(Agency a)
        {
            var x=a.Find(0);
            a.puzzle.blocks.Clear();
            PreviewFull(a,x);
            return Issue(a.puzzle,0,x.Main,9,1);
        }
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
                for(int i=0;i<quantities[g];i++)Issue(a.puzzle,g,i%6,i%20,i%4);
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
        public static int CapturePuzzleGrades(string path,int width,int height)
        {
            if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException("Use a dedicated review editor");
            System.IO.Directory.CreateDirectory(path);
            int count=0;
            foreach(string suffix in new[]{"Members","Promotion","Full","Locked","A","S","Zoom"})
            {
                string label="BoardGrade"+suffix;
                var root=new GameObject("Review "+label,typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var app=root.AddComponent<ArtistOnApp>();
                app.enabled=false;
                try
                {
                    string file=System.IO.Path.Combine(path,$"{label}-{width}x{height}.png");
                    app.ReviewPage(width,height,label,file);
                    count++;
                }
                finally
                {
                    root.SetActive(false);
                    var stage=GameObject.Find("ARTIST ON • Diorama");
                    if(stage)stage.SetActive(false);
                }
            }
            return count;
        }

        void ReviewBoardGrade(string label)
        {
            void Check(bool ok,string reason)
            {
                if(!ok)throw new InvalidOperationException($"{label} {w}×{h} {reason}");
            }
            bool full=label=="BoardGradeFull";
            var test=Agency.TestBand(0);
            test.rank=1;
            test.money=20000000;
            test.Find(0).xp[0]=1200;
            test.Find(1).potential=3;
            var before=test.artists.Select(member=>Puzzles.BoardProgress(test,member,2)).ToArray();
            Check(test.Promote()=="" && test.rank==2 && before.Count(pair=>pair.cells>0)==1 &&
                before.SequenceEqual(test.artists.Select(member=>Puzzles.BoardProgress(test,member,2))),"agency promotion");
            Puzzles.SeedBoardGrades(a,full);
            foreach(var member in a.artists)member.potential=member.id;
            a.Find(3).pendingPotential=3;
            string original=JsonUtility.ToJson(a.puzzle);
            Go(Page.PuzzleRoster);
            foreach(var x in a.artists)
            {
                var tile=view.Find("Puzzle "+x.name);
                Check(x.pendingPotential==0 && tile.Find("Portrait/Potential rim") &&
                    (tile.Find("Portrait/S filigree")!=null)==(x.id==3),"potential");
                int used=0,area=0;
                for(int i=0;i<4;i++)
                {
                    var row=tile.Find("Puzzle grade "+Agency.Grades[i]);
                    var (filled,cells)=Puzzles.BoardProgress(a,x,i);
                    string expected=i>x.id?"잠김":$"{filled} / {cells}";
                    Check((i>x.id?cells==0:cells==new[]{25,40,64,100}[i] && filled>0) &&
                        row.GetComponentsInChildren<Text>().Any(t=>t.text==expected),"rank progress "+expected);
                    used+=filled;area+=cells;
                }
                Check((used,area)==Puzzles.Progress(a,x),"total");
            }
            if(label=="BoardGradePromotion")
            {
                Check(view.GetComponentsInChildren<Text>().Count(t=>t.text=="잠재 S 승급")==1,"first reveal");
                return;
            }
            if(full || label=="BoardGradeMembers")
            {
                var (stock,capacity)=Puzzles.Storage(a);
                Check(stock==(full?100:10) && view.Find("Puzzle stock").GetComponentsInChildren<Text>()
                    .Any(t=>t.text==$"{stock} / {capacity}"),"shared inventory count");
                TapSeat("조합하기");
                Check(page==Page.Puzzle && view.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Mix sheet"),"direct mix");
                if(full)TapSeat("닫기");
                else Check(Puzzles.TryBack(view),"mix back");
                Check(page==Page.PuzzleRoster && original==JsonUtility.ToJson(a.puzzle),"roster return");
                Check(!view.GetComponentsInChildren<Text>().Any(t=>t.text=="잠재 S 승급"),"promotion replay");
                return;
            }
            bool locked=label=="BoardGradeLocked";
            int id=locked?0:label=="BoardGradeA"?2:3;
            TapSeat("Puzzle "+Agency.Names[id]);
            TapSeat(locked?"S 잠김":Agency.Grades[id]+" 판");
            Canvas.ForceUpdateCanvases();
            var all=view.GetComponentsInChildren<RectTransform>();
            if(locked)Check(all.Any(t=>t.name=="Locked board") && !view.GetComponentInChildren<PuzzleGesture>(),"read only");
            else
            {
                var rail=all.Single(t=>t.name=="Board effects");
                Check(rail.position.x<all.Single(t=>t.name=="Board").position.x &&
                    rail.GetComponentsInChildren<Text>().Any(t=>t.text=="훈련비 절감"),"left panel");
                if(label=="BoardGradeZoom")
                {
                    float initial=all.Single(t=>t.name=="Canvas").rect.width;
                    TapSeat("판 확대");
                    Canvas.ForceUpdateCanvases();
                    var pan=view.GetComponentsInChildren<ScrollRect>().Single(t=>t.name=="Board viewport");
                    Check(pan.content.Find("Canvas").GetComponent<RectTransform>().rect.width>initial*1.5f &&
                        (pan.content.rect.width>pan.viewport.rect.width || pan.content.rect.height>pan.viewport.rect.height),"zoom");
                    pan.normalizedPosition=new Vector2(.3f,.9f);
                }
                if(label=="BoardGradeZones")
                {
                    TapSeat("구역 보기");
                    Check(view.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Piece outline") &&
                        !view.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Piece face"),"zone mode");
                }
            }
            Check(original==JsonUtility.ToJson(a.puzzle),"read-only preview");
        }

        static readonly string[] PuzzleShots={"PuzzleMembers","PuzzleEligible","PuzzleHold","PuzzleExchange","PuzzleDone",
            "PuzzleOverlap","PuzzleMoved","PuzzleMultiOverlap","PuzzleFilterStock","PuzzleFilterResult","PuzzleFilterBag","PuzzleFull","PuzzleChoice","PuzzleMix","PuzzleFit","PuzzleAlert",
            "MixSingle","MixPair","MixMany","MixFour","MixTail",
            "SynergySelect","SynergyPreview","SynergyC","SynergyB","SynergyA","SynergyS","SynergyUnion","SynergyReward",
            "SynergyZones","SynergyInspect","BoardGradeS","BoardGradeZoom","BoardGradeZones","LuckS1","LuckS4","LuckSInfo"};

        void PuzzleReview(string label)
        {
            if(label.StartsWith("BoardGrade",StringComparison.Ordinal)){ReviewBoardGrade(label);return;}
            void Check(bool ok)
            {
                if(!ok)throw new InvalidOperationException($"Puzzle view {label} {w}x{h}");
            }
            int Count(string name)=>view.GetComponentsInChildren<RectTransform>().Count(t=>t.name==name);
            if(label.StartsWith("PuzzleFilter",StringComparison.Ordinal))
            {
                a.rank=3;
                a.rooms[0]=3;
                a.staff[0]=3;
                Puzzles.SeedLuckTrial(a,a.Find(0),500);
                string original=JsonUtility.ToJson(a.puzzle);
                artist=0;
                Go(Page.Puzzle);
                TapSeat("S 판");
                if(label=="PuzzleFilterStock")
                {
                    TapSeat("크기 전체");
                    Check(Count("Size section 2")==1 && view.GetComponentsInChildren<Button>().Any(b=>b.name=="5칸"));
                }
                else if(label=="PuzzleFilterResult")
                {
                    TapSeat("성급 전체");TapSeat("4★");
                    TapSeat("크기 전체");TapSeat("4칸");
                    TapSeat("효과 전체");TapSeat("경험치");
                    Check(Count("Size section 4")==1 && Count("Size section 2")==0 &&
                        view.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("검색 결과 ")));
                }
                else
                {
                    TapSeat("보관함 · 조합");
                    void BagTap(string name)
                    {
                        view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Bag list")
                            .GetComponentsInChildren<Button>().Single(b=>b.name==name && b.interactable).onClick.Invoke();
                    }
                    BagTap("성급 전체");BagTap("3★");
                    BagTap("크기 전체");BagTap("3칸");
                    BagTap("효과 전체");
                    Check(view.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Bag list") &&
                        view.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("검색 결과 ")));
                }
                Check(JsonUtility.ToJson(a.puzzle)==original);
                return;
            }
            if(label=="PuzzleMultiOverlap")
            {
                var incoming=Puzzles.SeedMultiOverlap(a);
                artist=0;
                Go(Page.Puzzle);
                Canvas.ForceUpdateCanvases();
                var source=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Block "+incoming.uid);
                var target=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Cell "+Puzzles.OriginForReview);
                Vector2 Point(RectTransform r)=>RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,r.TransformPoint(r.rect.center));
                var ray=new RaycastResult{gameObject=source.gameObject,module=GetComponent<GraphicRaycaster>()};
                var point=Point((RectTransform)source.transform);
                var pointer=new PointerEventData(null){position=point,pressPosition=point,eligibleForClick=true,
                    pointerPressRaycast=ray,pointerCurrentRaycast=ray};
                string original=JsonUtility.ToJson(a.puzzle);
                source.OnPointerDown(pointer);
                source.CheckHold(PuzzleGesture.HoldSeconds);
                source.OnBeginDrag(pointer);
                pointer.position=Point(target);
                source.OnDrag(pointer);
                source.OnPointerUp(pointer);
                source.OnEndDrag(pointer);
                Check(view.GetComponentsInChildren<Button>().Single(b=>b.name=="2개 회수 · 교체 확정").interactable &&
                    view.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("겹치는 블록 2개를 보관함으로 회수하고 배치할까요?")) &&
                    JsonUtility.ToJson(a.puzzle)==original);
                return;
            }
            if(label.StartsWith("LuckS",StringComparison.Ordinal))
            {
                int grade=label=="LuckS1"?0:3;
                Puzzles.SeedLuckBoard(a,a.Find(0),grade);
                artist=0;
                Go(Page.Puzzle);
                TapSeat("S 판");
                Check(Puzzles.BoardProgress(a,a.Find(0),3)==(100,100) && a.Luck==grade+1);
                Check(view.GetComponentsInChildren<Text>().Any(t=>t.text.Contains("운 +"+(grade+1))));
                if(label=="LuckSInfo")
                {
                    TapSeat("효과 보기  ›");
                    TapSeat("완성 보너스  ›");
                    for(int i=1;i<=4;i++)
                        Check(view.GetComponentsInChildren<Text>().Any(t=>t.text=="운 +"+i));
                }
                return;
            }
            if(label.StartsWith("Synergy",StringComparison.Ordinal))
            {
                int grade=label switch {"SynergyC"=>0,"SynergyB"=>1,"SynergyA"=>2,_=>3};
                bool completed=label is not ("SynergySelect" or "SynergyPreview");
                var candidate=Puzzles.SeedSynergy(a,grade,completed);
                artist=0;
                Go(Page.Puzzle);
                Canvas.ForceUpdateCanvases();
                if(!completed)
                {
                    void Tap(string key)
                    {
                        var item=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name==key);
                        var e=new PointerEventData(null){eligibleForClick=true,pointerCurrentRaycast=new RaycastResult{gameObject=item.gameObject}};
                        item.OnPointerDown(e);item.OnPointerUp(e);item.OnPointerClick(e);
                    }
                    string original=JsonUtility.ToJson(a.puzzle);
                    Tap("Block "+candidate.uid);
                    Check(Count("Synergy target "+(Puzzles.OriginForReview+25))==1);
                    Check(view.GetComponentsInChildren<Text>().Any(t=>t.text=="×4"));
                    if(label=="SynergyPreview")
                    {
                        var item=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Block "+candidate.uid);
                        var dropCell=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Cell "+(Puzzles.OriginForReview+24));
                        Vector2 Point(RectTransform rect)=>RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center));
                        var ray=new RaycastResult{gameObject=item.gameObject,module=GetComponent<GraphicRaycaster>()};
                        var point=Point((RectTransform)item.transform);
                        var pointer=new PointerEventData(null){eligibleForClick=true,position=point,pressPosition=point,
                            pointerPressRaycast=ray,pointerCurrentRaycast=ray};
                        item.OnPointerDown(pointer);
                        item.CheckHold(PuzzleGesture.HoldSeconds);
                        item.OnBeginDrag(pointer);
                        pointer.position=Point(dropCell);
                        item.OnDrag(pointer);
                        var floating=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Placement preview");
                        Check(floating.GetComponentsInChildren<Text>().Count(t=>t.text=="×4")==1);
                        item.OnPointerUp(pointer);
                        item.OnEndDrag(pointer);
                        var ghost=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Placement preview");
                        Check(ghost.GetComponentsInChildren<Text>().Count(t=>t.text=="×4")==1);
                        Check(view.GetComponentsInChildren<Button>().Single(b=>b.name=="배치 확정").interactable);
                    }
                    Check(JsonUtility.ToJson(a.puzzle)==original);
                }
                else
                {
                    Check(Count("Glow")==1 && Count("Completion glint")==new[]{0,4,8,12}[grade]);
                    Check(Puzzles.BoardProgress(a,a.Find(0),0)==(25,25));
                    var playfield=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Canvas");
                    Check(!playfield.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("★") || t.text=="×4"));
                    // Every occupied cell has the block's solid color in the
                    // ordinary view, including cells crossing a different zone.
                    Color32[] rowColors={new Color32(117,229,198,255),new Color32(117,229,198,255),
                        new Color32(255,212,111,255),new Color32(157,176,255,255),new Color32(232,160,180,255)};
                    for(int row=0;row<5;row++)
                    for(int col=0;col<5;col++)
                    {
                        var filledTile=playfield.Find("Cell "+(Puzzles.OriginForReview+row*24+col)).GetComponent<Image>();
                        Check(((Color32)filledTile.color).Equals(rowColors[row]));
                    }
                    var source=JsonUtility.ToJson(a.puzzle);
                    if(label=="SynergyZones")
                    {
                        Vector2 position=playfield.anchoredPosition,size=playfield.sizeDelta;
                        TapSeat("구역 보기");
                        var zones=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Canvas");
                        Check(zones.anchoredPosition==position && zones.sizeDelta==size && Count("Piece outline")>0 &&
                            Count("Piece face")==0 && zones.GetComponentsInChildren<Text>().Count(t=>t.text=="×2")==4);
                        var zoneTile=zones.Find("Cell "+(Puzzles.OriginForReview+27)).GetComponent<Image>();
                        Check(!((Color32)zoneTile.color).Equals(rowColors[1]));
                        Check(JsonUtility.ToJson(a.puzzle)==source);
                    }
                    if(label=="SynergyInspect")
                    {
                        var piece=view.GetComponentsInChildren<PuzzleGesture>().Single(t=>t.name=="Cell "+(Puzzles.OriginForReview+24));
                        var pointer=new PointerEventData(null){eligibleForClick=true,pointerCurrentRaycast=new RaycastResult{gameObject=piece.gameObject}};
                        piece.OnPointerDown(pointer);piece.OnPointerUp(pointer);piece.OnPointerClick(pointer);
                        Check(view.GetComponentsInChildren<Text>().Any(t=>t.text.StartsWith("적용 중") && t.text.Contains("×4")) &&
                            view.GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Selected origin") &&
                            JsonUtility.ToJson(a.puzzle)==source);
                    }
                    if(label=="SynergyUnion"){TapSeat("효과 보기  ›");TapSeat("완성 보너스  ›");}
                    if(label=="SynergyReward")TapSeat("강화 선택");
                }
                return;
            }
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
                        // 오프라인 캡처에서는 LateUpdate가 실행되지 않으므로 스크롤바 위치를 직접 동기화한다.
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
            view.Find("Shortcuts/외주 퍼즐").GetComponent<Button>().onClick.Invoke();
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
                Check(view.GetComponentsInChildren<Button>().Single(b=>b.name=="1개 회수 · 교체 확정").interactable &&
                    overlap.Length==2 && overlap.All(t=>t.dragImmediately));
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
#endif
}
#endif
