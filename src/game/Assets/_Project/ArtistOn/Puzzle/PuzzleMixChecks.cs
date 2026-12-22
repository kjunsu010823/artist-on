#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public static partial class Puzzles
    {
        public static void MixChecks()
        {
            void Check(bool passed,string test)
            {
                if(!passed)throw new InvalidOperationException("Puzzle mix: "+test);
            }

            var economy=new Agency{guided=false,money=9999};
            Init(economy);
            Check(!ExpandStorage(economy,0) && economy.money==9999,"insufficient funds");
            economy.money=300000000;
            int[] limits={150,370,690,1000}; // office Lv.1 at each agency rank
            for(int step=0;step<11;step++)
            {
                economy.rank=step<2?0:step<5?1:step<8?2:3;
                Check(ExpandStorage(economy,step) && !ExpandStorage(economy,step),"single purchase");
                if(step==1 || step==4 || step==7)
                {
                    Check(Capacity(economy)==limits[economy.rank],"rank storage capacity");
                    Check(!ExpandStorage(economy,step+1),"agency gate");
                }
            }
            economy.rooms[0]=3;
            Check(economy.spent==277310000 && Capacity(economy)==1000 &&
                StorageCapacity(economy,1)==1000 && !ExpandStorage(economy,11),"storage ceiling");
            var legacy=new Agency{rank=3,guided=false,money=119999999};
            legacy.puzzle.storageUpgrades=10;
            Check(Capacity(legacy)==910 && !ExpandStorage(legacy,10) && legacy.puzzle.storageUpgrades==10,
                "legacy purchased steps are credited and final cost is enforced");
            legacy.money=120000000;
            Check(ExpandStorage(legacy,10) && Capacity(legacy)==1000 && legacy.money==0,"legacy final expansion");
            var maximum=new Agency{rank=3,guided=false};
            maximum.rooms[0]=maximum.rooms[1]=3;
            maximum.staff[0]=3;
            maximum.puzzle.storageUpgrades=11;
            Advance(maximum,86400);
            Check(IsFull(maximum) && Stock(maximum.puzzle)==1000,"maximum storage receives up to 1000");
            int nextId=maximum.puzzle.nextId;
            Advance(maximum,86400);
            Check(maximum.puzzle.nextId==nextId && maximum.PendingPuzzleMail==0,"full storage generates no additional draws");
            Check(Sell(maximum,maximum.puzzle.blocks[0]),"maximum storage frees a slot");
            Advance(maximum,24);
            Check(Stock(maximum.puzzle)==999,"maximum storage resumes on regular production interval");
            Advance(maximum,1);
            Check(Stock(maximum.puzzle)==1000 && maximum.puzzle.nextId==nextId+1,"maximum storage refills one slot");
            for(int grade=0;grade<4;grade++)
            for(int level=1;level<=3;level++)
            {
                economy.staff[0]=grade;
                economy.rooms[1]=level;
                economy.puzzle.blocks.Clear();
                Advance(economy,3600);
                Check(Stock(economy.puzzle)==(60+15*grade)*(4+level)/5 &&
                    economy.puzzle.blocks.All(block=>block.grade<=Math.Min(grade,1)),"supply tiers");
            }
            economy.puzzle.blocks.Clear();
            for(int attempt=1;attempt<=3;attempt++)
            {
                economy.seed=15000;
                while(Stock(economy.puzzle)<3)Issue(economy.puzzle,2,0,0,0);
                var output=Combine(economy,2,null);
                Check(output.grade==2 && economy.puzzle.sMixFailures==attempt,"shared failure counter");
            }
            economy.puzzle.blocks.Clear();
            economy=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(economy));
            Init(economy);
            Check(Capacity(economy)==1000 && MixChance(economy,2)==100,"persist upgrades and pity");
            for(int n=0;n<3;n++)Issue(economy.puzzle,2,0,0,0);
            economy.puzzle.autoMix=2;
            AutoCombine(economy);
            Check(economy.puzzle.blocks.Single().grade==3 && economy.puzzle.sMixFailures==0 &&
                MixChance(economy,2)==50,"guaranteed upgrade resets");
            economy.staff[0]=2;
            Check(MixChance(economy,2)==20 && DrawGrade(2,79)==0 && DrawGrade(2,80)==1,"A manager odds");

            // A 21/3/3 selection uses 27 inputs, never 27 rolls.
            var a=new Agency();
            a.staff[0]=3;
            Init(a);
            var s=a.puzzle;
            var excluded=Issue(s,0,0,20,0);
            var locked=Issue(s,0,0,3,0);locked.locked=true;
            var equipped=Issue(s,0,0,3,0);equipped.owner=0;
            var first=Issue(s,0,0,3,0);
            for(int i=0;i<21;i++)Issue(s,0,0,3,0);
            var newest=s.blocks.Last();
            for(int g=1;g<=3;g++)for(int i=0;i<3;i++)Issue(s,g,0,1,0);
            s.blocks.Reverse();
            int before=s.blocks.Count;
            var plan=new MixPlan(a,7,1<<20);
            Check(plan.count.SequenceEqual(new[]{21,3,3,0}),"input counts by grade");
            var results=new System.Collections.Generic.List<PuzzleBlock>();
            Check(plan.Apply(a,results) && results.Count==9 && s.blocks.Count==before-18 &&
                results.SequenceEqual(s.blocks.Skip(before-27)),"snapshot output");
            Check(s.blocks.Contains(newest) && !s.blocks.Contains(first),"FIFO regardless of UI order");
            Check(s.blocks.Contains(excluded) && s.blocks.Contains(locked) && s.blocks.Contains(equipped),"safety filters");
            Check(!plan.Apply(a),"no replay");

            // Confirming a stale or partial plan must not remove its other ingredients.
            s.blocks.Clear();
            for(int i=0;i<6;i++)Issue(s,0,0,1,0);
            var stale=new MixPlan(a,1,0);
            s.blocks[5].locked=true;
            int seed=a.seed;
            Check(!stale.Apply(a) && s.blocks.Count==6 && seed==a.seed,"stale all-or-nothing");
            stale.count[0]=2;
            Check(!stale.Apply(a),"triple quantity");
            stale.count[0]=3;
            Check(stale.Apply(a) && s.blocks.Count==4 && s.blocks[2].locked,"reduced quantity");

            // Two low-star triples and two preexisting higher pieces never cascade.
            s.blocks.Clear();
            s.autoMix=2;s.autoExcluded=1<<27;
            for(int i=0;i<6;i++)Issue(s,0,0,0,1);
            for(int i=0;i<2;i++)Issue(s,1,0,0,1);
            for(int i=0;i<3;i++)Issue(s,2,0,27,1);
            for(int i=0;i<3;i++)Issue(s,3,0,3,1);
            int boundary=s.nextId;
            AutoCombine(a);
            Check(s.blocks.Count==10 && s.blocks.Count(b=>b.uid>=boundary)==2,"no cascade");
            Check(s.blocks.Count(b=>b.grade==3)==3 && s.blocks.Count(b=>b.shape==27)>=3,"manual four-star, protected shape");
            Check(JsonUtility.FromJson<PuzzleState>(JsonUtility.ToJson(s)).autoExcluded==1<<27,"exclusion persistence");
            s.blocks.Clear();
            // Insert a higher grade first. Its result must be issued second,
            // independently of whether either roll happened to upgrade.
            for(int i=0;i<3;i++)Issue(s,2,0,0,1);
            for(int i=0;i<4;i++)Issue(s,0,0,0,1);
            newest=s.blocks.Last();
            s.blocks.Reverse();
            AutoCombine(a);
            Check(s.blocks.Count==3 && s.blocks[0]==newest && s.blocks[1].grade<=1 && s.blocks[2].grade>=2,
                "automatic lowest star first, oldest first");
            var continuous=new Agency();
            continuous.staff[0]=1;
            Init(continuous);
            continuous.puzzle.autoMix=1;
            var offline=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(continuous));
            for(int i=0;i<1001;i++)Advance(continuous,30);
            Advance(offline,30030);
            Check(continuous.seed==offline.seed && JsonUtility.ToJson(continuous.puzzle)==JsonUtility.ToJson(offline.puzzle),
                "supply clock and combinations match offline");
            s.blocks.Clear();
            a.staff[0]=0;
            s.autoMix=-1;
            Check(Capacity(a)==50 && StorageCapacity(a,2)==60,"starting capacity and office upgrade");
            a.rank=3;
            Check(Capacity(a)==110 && StorageCapacity(a,3)==130,"agency upgrades and capacity ceiling");
            a.rank=0;
            Advance(a,(Capacity(a)-1)*60);
            Check(!IsFull(a),"below cap");
            Advance(a,60);
            Check(IsFull(a) && Stock(s)==Capacity(a),"full threshold");
            seed=a.seed;
            Advance(a,3617);
            Check(Stock(s)==Capacity(a) && s.supplyProgress==0 && a.seed==seed,"no pending offer or catch-up while full");
            Check(Sell(a,s.blocks[0]),"free one slot");
            Advance(a,59);
            Check(Stock(s)==49,"resume without backlog");
            Advance(a,1);
            Check(Stock(s)==50,"refill exactly one free slot");
            s.autoMix=0; s.autoExcluded=0;
            Advance(a,60);
            Check(!IsFull(a) && Stock(s)==18,"mix sixteen triples at capacity without drawing");

            // Recall the oldest pieces into a full bag, then reload and run an
            // automatic pass. Only the original 50 loose blocks may be consumed.
            var layout=new Agency();
            layout.staff[0]=0;
            var artist=new Artist{id=0};
            layout.artists.Add(artist);
            Init(layout);
            var bag=layout.puzzle;
            var pieces=Enumerable.Range(0,3).Select(_=>Issue(bag,0,0,9,0)).ToArray();
            for(int row=0;row<pieces.Length;row++)
                Check(Manual(bag,artist,0,pieces[row],0,Origin+row*Step),"prepare rearrangement");
            Advance(layout,50*60);
            foreach(var piece in pieces)Check(Recall(layout,piece),"over-capacity recall");
            Advance(layout,3600);
            var saved=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(layout));
            Init(saved);
            Check(Stock(saved.puzzle)==53 && saved.puzzle.blocks.Take(3).All(b=>b.heldForLayout),
                "preserve overflow and automatic protection on load");
            Check(new MixPlan(saved,1,0).Available(0)==53 && new MixPlan(saved,1,0,true).Available(0)==50,
                "manual and automatic candidate counts");
            saved.puzzle.autoMix=0;
            Advance(saved,60);
            Check(Stock(saved.puzzle)==21 && saved.puzzle.blocks.Take(3).Select(b=>b.uid).SequenceEqual(pieces.Select(p=>p.uid)),
                "auto mix skips recalled pieces");
            Check(Manual(bag,artist,0,pieces[0],0,Origin) && !pieces[0].heldForLayout,
                "placing while over capacity clears layout hold");
            Check(Sell(layout,pieces[1]) && Combine(layout,0,pieces[2])!=null,"explicit sale and mix still allowed");

            foreach(var size in new[]{new Vector2(1460,720),new Vector2(720,1460)})
            {
                var game=new Agency();
                game.StartAgency(0);game.AdvanceTour(1000,true);
                int saves=0;
                var host=new GameObject("Mix UI test",typeof(RectTransform));
                var frame=(RectTransform)host.transform;
                frame.sizeDelta=size;
                try
                {
                    RectTransform Modal()=>host.GetComponentsInChildren<RectTransform>().First(t=>t.name=="Modal");
                    Button Find(string name)=>Modal().GetComponentsInChildren<Button>().First(b=>b.name==name);
                    void Click(string name)
                    {
                        var button=Find(name);
                        Check(button.interactable,"button disabled "+name);
                        button.onClick.Invoke();
                    }
                    Show(frame,game,0,()=>saves++,null,true);
                    var shapes=Modal().GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Filter ")).ToArray();
                    Check(shapes.Select(t=>t.name).SequenceEqual(ShapeGroups.SelectMany(ids=>ids).Select(id=>"Filter "+id)),"groups in size order");
                    var cells=shapes.SelectMany(t=>t.GetComponentsInChildren<Image>()).Where(t=>t.name=="Square");
                    Check(cells.Select(t=>t.rectTransform.sizeDelta).Distinct().Count()==1,"fixed shape scale");
                    var scroll=Modal().GetComponentInChildren<ScrollRect>();
                    Check(scroll && scroll.vertical && scroll.content.rect.height>((RectTransform)scroll.transform).rect.height,"shape list scrolls");
                    var two=(RectTransform)shapes[0].transform;
                    var three=(RectTransform)shapes[ShapeGroups[0].Length].transform;
                    Check(Mathf.Approximately(two.anchoredPosition.x,three.anchoredPosition.x) &&
                        three.anchoredPosition.y<=two.anchoredPosition.y-two.rect.height,"separate left-aligned 2/3-cell rows");
                    var tail=(RectTransform)shapes.Last().transform;
                    Check(tail.rect.height-tail.anchoredPosition.y<=scroll.content.rect.height,"last shape fully reachable");
                    scroll.content.anchoredPosition=new Vector2(0,85);
                    Click("Filter 3");
                    Check(Mathf.Abs(Modal().GetComponentInChildren<ScrollRect>().content.anchoredPosition.y-85)<.01f,
                        "toggling a shape preserves scroll position");
                    Click("제외 해제");
                    Check(!Find("2★").interactable && !Find("4★").interactable,"manager cap");
                    Click("전체");
                    Check(!Find("일괄 선택    0개").interactable,"clear all grades");
                    Click("전체");
                    Click("일괄 선택    3개");
                    Check(TryBack(frame) && saves==0 && Stock(game.puzzle)==3,"back cancels selection");
                    Click("일괄 선택    3개");
                    var submit=Find("조합하기   1회").onClick;
                    submit.Invoke();
                    submit.Invoke();
                    Check(saves==1 && Stock(game.puzzle)==1 && Modal().Find("Mix result")!=null,"batch confirm once");
                    int awarded=game.puzzle.blocks.Single(b=>b.owner<0).uid;
                    var panel=frame.GetComponentInChildren<PuzzlePanel>();
                    frame.sizeDelta=new Vector2(size.y,size.x);
                    panel.refresh();
                    Check(Modal().GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Award "+awarded),
                        "rotation preserves actual award");
                    frame.sizeDelta=size;
                    panel.refresh();
                    var accept=Find("확인");
                    var member=game.Find(0);
                    member.rest=5;
                    panel.refresh();panel.refresh();
                    Check(accept && accept==Find("확인"),"preserve the gesture target while player rests");
                    Click("확인");
                    Check(saves==1 && Stock(game.puzzle)==1,"receipt returns to bag without saving again");
                    var open=Find("일괄 · 자동 조합");
                    panel.refresh();
                    Check(open && open==Find("일괄 · 자동 조합"),"bag resumes without repeated refresh");
                    member.rest=0;
                    game.staff[0]=3;
                    for(int g=0;g<4;g++)
                        for(int j=0;j<3;j++)Issue(game.puzzle,g,0,1,0);
                    Click("일괄 · 자동 조합");
                    Check(Find("일괄 선택    9개").interactable,"protect four stars by default");
                    Click("2★");
                    Check(Find("일괄 선택    6개").interactable,"independent checklist");
                    Click("전체");
                    Check(Find("일괄 선택    12개").interactable,"select all allowed grades");
                    Click("자동 조합");
                    Check(!Find("4★").interactable,"automatic four-star protection");
                    Click("2★");Click("Filter 27");
                    Check(game.puzzle.autoMix==-1,"automatic draft only");
                    Click("자동 조합 설정 저장");
                    Check(saves==2 && game.puzzle.autoMix==1 && game.puzzle.autoExcluded==(1<<27),"save settings");
                    Click("전체");
                    Check(!Modal().GetComponentsInChildren<Button>().Any(b=>b.name.StartsWith("Block ")),"clear manual filter");
                    Click("1★");
                    var singles=Modal().GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Block ")).ToArray();
                    Check(singles.Length>=3 && singles.All(b=>game.puzzle.blocks.Any(t=>t.grade==0 && b.name=="Block "+t.uid)),"manual star match");
                    var names=singles.Select(b=>b.name).Take(3).ToArray();
                    foreach(var id in names)Click(id);
                    int beforeManual=Stock(game.puzzle);
                    Click("조합");
                    var confirm=Find("조합 확정").onClick;
                    confirm.Invoke();
                    confirm.Invoke();
                    Check(saves==3 && Stock(game.puzzle)==beforeManual-2,"three manual inputs return one block");
                    int last=game.puzzle.blocks.Last().uid;
                    game.puzzle.blocks.RemoveAt(game.puzzle.blocks.Count-1);
                    game.puzzle.revision++;
                    panel.refresh();
                    Check(Modal().GetComponentsInChildren<RectTransform>().Any(t=>t.name=="Award "+last),
                        "supply change cannot replace the displayed result");
                    Check(TryBack(frame) && saves==3 && Stock(game.puzzle)==beforeManual-3,"back dismisses receipt without replay");
                    Click("일괄 · 자동 조합");
                    Click("일괄 선택    6개");
                    game.puzzle.blocks.First(b=>b.grade==2 && b.owner<0).locked=true;
                    int stock=Stock(game.puzzle);
                    Click("조합하기   2회");
                    Check(Modal().Find("Mix sheet")!=null && Modal().Find("Mix result")==null &&
                        stock==Stock(game.puzzle) && saves==3,"stale batch has no receipt or charge");
                    Check(TryBack(frame),"back from invalid batch");
                    game.puzzle.blocks.RemoveAll(b=>b.owner<0);
                    for(int j=0;j<3;j++)Issue(game.puzzle,0,0,1,0);
                    game.puzzle.revision++;
                    panel.refresh();
                    Click("일괄 · 자동 조합");Click("일괄 선택    3개");
                    game.seed=15000;
                    Click("조합하기   1회");
                    Check(Modal().GetComponentsInChildren<Text>().Any(t=>t.text.Contains("성급 유지")),
                        "same-grade award has distinct copy");
                    Click("Dismiss result");
                    Check(saves==4 && Stock(game.puzzle)==1 && Modal().Find("Mix result")==null,"outside tap to bag");
                    Debug.Log($"PUZZLE RECEIPT PASS size={size} doubleSubmit=manual,batch rotation=ok stale=ok saves={saves}");

                    // The equipped starter also has shape 0. Only the three held
                    // copies count, even when none can enter the current batch.
                    game.staff[0]=0;
                    game.puzzle.blocks.RemoveAll(b=>b.owner<0);
                    Issue(game.puzzle,0,0,0,0);
                    Issue(game.puzzle,0,0,0,0).locked=true;
                    Issue(game.puzzle,3,0,0,0);
                    Click("일괄 · 자동 조합");
                    void CheckStock(string target)
                    {
                        var tile=Find("Filter 0").GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                        Check(tile.Contains("보유 3개") && tile.Contains(target),"shape stock and "+target);
                        var totals=Modal().GetComponentsInChildren<RectTransform>()
                            .First(t=>t.name=="Grade stock" || t.name=="Mix estimates")
                            .GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                        Check(totals.Contains("보유") && totals.Contains("2개") && totals.Contains("1개"),
                            "grade stock includes locked and above-cap pieces");
                    }
                    CheckStock("대상 1개");
                    Check(!Find("일괄 선택    0개").interactable,"protected pieces cannot complete a triple");
                    Click("전체");CheckStock("대상 0개");
                    Click("전체");Click("Filter 0");CheckStock("제외");
                    Click("자동 조합");CheckStock("대상 1개");
                    game.money=50000;
                    Click("창고 확장");
                    Check(TryBack(frame) && game.money==50000,"cancel purchase");
                    Click("창고 확장");
                    var purchase=Find("확장하기").onClick;
                    purchase.Invoke();
                    purchase.Invoke();
                    Check(game.money==40000 && game.puzzle.storageUpgrades==1,"purchase exactly once");
                }
                finally {UnityEngine.Object.DestroyImmediate(host);}
            }
        }
    }
}
#endif
