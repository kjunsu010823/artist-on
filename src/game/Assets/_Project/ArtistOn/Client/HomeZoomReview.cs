#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // 실제 투영 위치를 클릭해 검증하며 상세 화면에서 확대 상태를 인위적으로 만들지 않는다.
        public static int CaptureHomeZoom(string path,int width,int height,string pages)
        {
            if(!Application.isBatchMode || Application.isPlaying)throw new InvalidOperationException("Use a dedicated review editor");
            Directory.CreateDirectory(path);
            int count=0;
            foreach(string label in pages.Split(','))
            {
                if(!label.StartsWith("HQ",StringComparison.Ordinal))throw new ArgumentException(label);
                var root=new GameObject("Review "+label,typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
                var app=root.AddComponent<ArtistOnApp>();
                app.enabled=false;
                try
                {
                    string file=Path.Combine(path,$"{label}-{width}x{height}.png");
                    app.ReviewPage(width,height,label,file);
                    app.CheckHomeLayout(file);
                    app.CheckHomeControls(label);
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

        void SeedHomeReview(string label)
        {
            a.staff=new[]{0,0,0,0};
            for(int r=0;r<5;r++)a.rooms[r]=label=="HQFirst"?1:2;
            if(label.StartsWith("HQStaff",StringComparison.Ordinal) || label.StartsWith("HQManage",StringComparison.Ordinal) ||
                label is "HQCards" or "HQInfo" or "HQOffice")
            {
                a.rank=3;
                a.staff=new[]{0,1,2,3};
            }
            if(label.StartsWith("HQManage",StringComparison.Ordinal))a.money=5000000000L;
            if(label=="HQFirst")a.staff=new[]{0,-1,-1,-1};
            if(label=="HQLevel1")for(int r=0;r<5;r++)a.rooms[r]=1;
            if(label=="HQHigh" || label.StartsWith("HQFloorHigh",StringComparison.Ordinal))a.rank=3;
            if(label.StartsWith("HQStaffMax",StringComparison.Ordinal))
            {
                a.staff=new[]{3,3,3,3};
                for(int r=0;r<5;r++)a.rooms[r]=3;
            }
            if(label=="HQEmpty")a.staff=new[]{0,-1,0,0};
            if(label=="HQOffice")foreach(var x in a.artists){x.job=0;x.rest=0;}
            if(label.StartsWith("HQGrowth",StringComparison.Ordinal))SeedGrowth(label);
            if(label.StartsWith("HQRecordingMeter",StringComparison.Ordinal))SeedRecordingMeter(label);
            if(label.StartsWith("HQRegularRecording",StringComparison.Ordinal))SeedRegularRecordingReview(label);
            if(label.StartsWith("HQLounge",StringComparison.Ordinal))
            {
                a.studioTicks=0;
                var energy=new[]{103,72,23,46};
                foreach(var x in a.artists)
                {
                    x.rest=0;
                    x.job=3-x.id;
                    x.energy=energy[x.id];
                    if(label=="HQLoungeMax" && x.id==3)x.energy=120;
                    if(label=="HQLoungeBusy" && x.id==3)x.job=3;
                    if(label=="HQLoungeFull" || x.id==0)a.Assign(x,4);
                }
            }
            if(label.StartsWith("HQDrag",StringComparison.Ordinal))
            {
                foreach(var x in a.artists)
                {
                    x.rest=0;
                    x.job=2;
                    x.energy=72;
                    x.session=x.Main;
                }
                a.studioTicks=0;
                if(label=="HQDragHigh")a.rank=3;
                if(label=="HQDragBlocked")a.Find(2).energy=120;
                if(label is "HQDragWarning" or "HQDragWarningFresh" or "HQDragBooked")
                {
                    a.Find(1).job=3;
                    a.studioTicks=label=="HQDragWarningFresh"?0:6;
                    if(label=="HQDragBooked")a.Find(2).joinNextRecording=true;
                }
            }
        }

        void CheckHomeFrame(string label)
        {
            void Require(bool ok,string reason)
            {
                if(!ok)throw new InvalidOperationException($"{label} {w}x{h}: {reason}");
            }
            Require(page==Page.Home && world.Interactive && Mathf.Approximately(scene.rect.height,h),"home extent");
            Require(!view.Find("Shortcuts/관리") && view.Find("Shortcuts/외주 퍼즐") && view.Find("Shortcuts/앨범") &&
                !view.Find("Shortcuts").GetComponent<Image>(),"floating shortcuts");
            if(label.StartsWith("HQDrag",StringComparison.Ordinal))
            {
                CheckDrag(label);
                return;
            }
            if(label.StartsWith("HQGrowth",StringComparison.Ordinal)){ReviewGrowth(label);return;}
            if(label.StartsWith("HQRecordingMeter",StringComparison.Ordinal)){ReviewRecordingMeter(label);return;}
            if(label.StartsWith("HQRegularRecording",StringComparison.Ordinal)){ReviewRegularRecording(label);return;}
            if(label=="HQManager")
            {
                Ai.ArtistOnAiPanel.Preview(view);
                return;
            }
            if(label.StartsWith("HQRecord",StringComparison.Ordinal))
            {
                a.music=new MusicState();
                player.Init(a,null);
                a.money=5000000;
                a.studioTicks=0;
                foreach(var member in a.artists)
                {
                    member.rest=member.job=0;
                    member.energy=90;
                    member.xp[member.Main]=120;
                }
                Go(Page.Studio);
                TapSeat("멤버 자동 배정");
                TapSeat("발매 진행");
                TapSeat("제작 및 발매");
                Require(a.Producing && a.artists.All(a.Held),"production");
                VerifyVisibleAmount(view.GetComponentsInChildren<Text>().Single(t=>t.name=="Release expected net"),"예상 순수익");
                if(label=="HQRecordRoom" || label=="HQRecordReassign")
                {
                    Go(Page.Home);
                    OpenRoom(3);
                    Canvas.ForceUpdateCanvases();
                    world.RenderFrame(13);
                    for(int i=0;i<4;i++)Require(roomSeats[3,i].id==a.fixedParts[i] &&
                        RecordingPart(i)==Agency.Parts[a.music.genre][i],"fixed room part "+i);
                    TapSeat("Room slot 0");
                    Require(review && a.Producing,"fixed room confirmation");
                    TapSeat(label=="HQRecordRoom"?"취소":"확인");
                    Require(label=="HQRecordRoom"?a.Producing:page==Page.Studio && !a.Producing,"room edit");
                }
                if(label=="HQRecordDrop")
                {
                    Go(Page.Home);
                    DropArtist(0,2);
                    Require(review!=null && a.Producing,"change guard");
                    TapSeat("확인");
                    Require(page==Page.Studio && !a.Producing,"reopen slots");
                }
                if(label=="HQRecordCancel" || label=="HQRecordEdit")
                {
                    TapSeat("발매 진행");
                    if(label=="HQRecordEdit")
                    {
                        TapSeat("제작 취소 확인");
                        Require(!a.Producing && a.artists.All(x=>x.job==0),"edit");
                    }
                }
                if(label=="HQRecordDone")
                {
                    a.clock=a.recoveryClock=a.productionStart;
                    a.Advance(a.clock+30*a.Cycle);
                    Go(Page.Music);
                    Require(a.music.Count==1 && !a.Producing && a.receiptTrack==0,"receipt");
                }
                return;
            }
            if(label.Length==8 && label.StartsWith("HQFocus",StringComparison.Ordinal))
            {
                Go(Page.Idle);
                SetFocusRoom(label[label.Length-1]-'0',true);
                QuietFocus(true);
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(14);
                Require(world.RainVisible,"Focus background missing "+label);
                return;
            }
            if(label.StartsWith("HQFloor",StringComparison.Ordinal))
            {
                int room=label[^1]-'0';
                Require(world.TryRoomRect(room,out var start),"first floor");
                var pivot=Rect.NormalizedToPoint(start,new Vector2(room==2?.18f:.50f,.5f));
                world.Move(pivot,pivot,50);
                SyncHomeZoom();
                world.RenderFrame(12);
                Require(world.TryRoomRect(room,out var pinched) && pinched.yMin*h>=98 &&
                    (1-pinched.yMax)*h>=(SideShortcuts?93:166),"pinch before pan");
                world.Move(Vector2.zero,new Vector2(room==2?-10:10,4),1);
                world.RenderFrame(14);
                Require(world.TryRoomRect(room,out var edge),"pan to street");
                float lower=edge.yMin*h,upper=(1-edge.yMax)*h;
                Debug.Log($"FIRST FLOOR {label} {w}x{h} bottom={lower:F1} top={upper:F1}");
                Require(lower>=98 && upper>=(SideShortcuts?93:166),$"floor clipped bottom={lower:F1} top={upper:F1}");
                float side=(room==2?1-edge.xMax:edge.xMin)*w;
                Require(side>=HomeRailSide,$"side clipped {side:F1}");
                world.Move(new Vector2(edge.center.x,.5f),new Vector2(.5f,.5f),1);
                world.RenderFrame(15);
                Require(world.TryRoomRect(room,out var centered) && centered.yMin*h>=98,"pan along floor");
                return;
            }
            if(label is "HQHome" or "HQHigh" or "HQFirst" or "HQLevel1")
            {
                world.VerifyFixedLayout();
                for(int i=0;i<4;i++)
                {
                    var mark=scene.Find("Agency view/Staff markers/Staff tag "+i);
                    Require((mark && mark.gameObject.activeInHierarchy)==(a.staff[i]>=0),"tag "+i);
                    if(!mark || !mark.gameObject.activeInHierarchy)continue;
                    Rect Bounds(RectTransform t)=>new(t.anchoredPosition.x,-t.anchoredPosition.y,t.rect.width,t.rect.height);
                    for(int j=0;j<i;j++)
                    {
                        var other=scene.Find("Agency view/Staff markers/Staff tag "+j);
                        if(other && other.gameObject.activeInHierarchy)
                            Require(!Bounds((RectTransform)mark).Overlaps(Bounds((RectTransform)other)),$"tags overlap {j} and {i}");
                    }
                }
                return;
            }
            if(label is "HQMenu" or "HQAlbum" or "HQFocus")
            {
                string target=label=="HQMenu"?"외주 퍼즐":label=="HQAlbum"?"앨범":"집중 모드";
                view.Find("Shortcuts/"+target).GetComponent<Button>().onClick.Invoke();
                Require(label=="HQMenu"?page==Page.PuzzleRoster:label=="HQAlbum"?page==Page.Studio || page==Page.Music:page==Page.Idle,"shortcut "+target);
                Canvas.ForceUpdateCanvases();
                if(scene.gameObject.activeSelf)world.RenderFrame(12);
                return;
            }
            bool manage=label.StartsWith("HQManage",StringComparison.Ordinal) || label.StartsWith("HQHire",StringComparison.Ordinal);
            if(manage || label.StartsWith("HQStaff",StringComparison.Ordinal) || label.StartsWith("HQBase",StringComparison.Ordinal))
            {
                int k=label[label.Length-1]-'0';
                world.Pick(world.ReviewStaffPoint(k));
                Require(StaffInfoOpen && staffInfo.Find("Staff profile/Staff tier S") &&
                    staffInfo.Find("Staff profile/Staff tier "+Agency.Grades[a.staff[k]]+"/Active"),"NPC pick "+k);
                if(manage)CheckStaffManagement(k);
                return;
            }
            bool lounge=label.StartsWith("HQLounge",StringComparison.Ordinal);
            bool detail=label.StartsWith("HQDetail",StringComparison.Ordinal) || lounge;
            int id=lounge?4:label.StartsWith("HQRoom",StringComparison.Ordinal) || detail ? label[label.Length-1]-'0':0;
            Require(world.TryRoomRect(id,out var before),"missing room");
            // 기획실은 왼쪽 책장을, 나머지 방은 뒷벽을 선택하여 클릭 가능한 직원 명패를 피한다.
            var blank=id==0?new Vector2(.045f,.52f):new Vector2(.50f,.90f);
            world.Pick(Rect.NormalizedToPoint(before,blank));
            Require(page==Page.Home && !StaffInfoOpen && selectedRoom==id && world.IsZoomed,"room tap");
            Canvas.ForceUpdateCanvases();
            world.RenderFrame(10.05f);
            Require(world.TryRoomRect(id,out var halfway) && halfway.width>before.width,"zoom transition");
            world.RenderFrame(12);
            Require(!world.RainVisible && world.TryRoomRect(id,out var after) && after.width>before.width*1.1f &&
                after.width>halfway.width && after.xMin>=0 && after.xMax<=1 && after.yMin>=0 &&
                after.yMax<=1 && roomEntry.gameObject.activeInHierarchy,"zoom frame");
            if(id==0)Require(staffStrip && staffStrip.childCount==4,"four staff");
            if(label=="HQEmpty")staffStrip.GetChild(1).GetComponent<Button>().onClick.Invoke();
            if(label=="HQCards" || label=="HQInfo" || detail)
            {
                roomEntry.onClick.Invoke();
                Require(page==Page.Room && roomId==id,"detail");
                Canvas.ForceUpdateCanvases();
                world.RenderFrame(14);
                Require(!world.RainVisible,"focus art leaked into room controls");
                if(lounge && label!="HQLoungeFull")
                {
                    TapSeat(label=="HQLoungeRest"?"Room slot 0":"Room slot 1");
                    if(label=="HQLoungeChoice")TapSeat("Candidate 2");
                    if(label=="HQLoungeMax")TapSeat("Candidate 3");
                    if(label=="HQLoungeBusy")Require(seatPanel.selected==null,"no automatic interruption");
                    else CheckLoungeCard(seatPanel.body.Find("Lounge selection/Artist card"),seatPanel.selected);
                }
                if(label=="HQInfo")
                    view.GetComponentsInChildren<Button>().First(b=>b.name.StartsWith("Staff info ",StringComparison.Ordinal)).onClick.Invoke();
            }
        }

        // 투영 좌표와 버튼 범위를 기록하여 상호작용 영역이 안전 영역 밖에 있는지 확인한다.
        void CheckHomeLayout(string file)
        {
            using var output=new StreamWriter(Path.ChangeExtension(file,"tsv"));
            var corners=new Vector3[4];
            void Record(string key,RectTransform rect)
            {
                rect.GetWorldCorners(corners);
                var p=(Vector2)safe.InverseTransformPoint(corners[1]);
                var q=(Vector2)safe.InverseTransformPoint(corners[3]);
                float x=p.x-safe.rect.xMin,y=safe.rect.yMax-p.y;
                if(x<-.5f || y<-.5f || x+q.x-p.x>w+.5f || y+p.y-q.y>h+.5f)
                    throw new InvalidOperationException("Button clipped "+key);
                output.WriteLine($"{key}\t{x:F0}\t{y:F0}\t{q.x-p.x:F0}\t{p.y-q.y:F0}");
            }
            if(StaffInfoOpen)
            {
                Record("Profile",(RectTransform)staffInfo.Find("Staff profile"));
                foreach(var b in staffInfo.GetComponentsInChildren<Button>())Record(b.name,(RectTransform)b.transform);
                return;
            }
            if(page!=Page.Home && page!=Page.Room && page!=Page.Office)return;
            foreach(var b in view.GetComponentsInChildren<Button>())
                if(b.IsInteractable())
                {
                    var list=b.GetComponentInParent<ScrollRect>();
                    if(list && list.name=="Member list")Record(list.name,list.viewport);
                    else Record(b.name,(RectTransform)b.transform);
                }
            if(page!=Page.Home || review)return;
            for(int i=0;i<Agency.Rooms.Length;i++)
                if(world.TryRoomRect(i,out var r) && !world.IsZoomed)
                    output.WriteLine($"Room {i}\t{r.xMin*w:F0}\t{(1-r.yMax)*h:F0}\t{r.width*w:F0}\t{r.height*h:F0}");
            for(int i=0;i<Agency.Staff.Length;i++)
            {
                var mark=(RectTransform)scene.Find("Agency view/Staff markers/Staff tag "+i);
                if(!mark || !mark.gameObject.activeInHierarchy)continue;
                Record(mark.name,mark);
                var pt=world.ReviewStaffPoint(i);
                output.WriteLine($"Face {i}\t{pt.x*w:F0}\t{(1-pt.y)*h:F0}");
            }
        }

        void CheckStaffManagement(int id)
        {
            int grade=a.staff[id];
            long price=a.StaffPrice(id),funds=a.money;
            var action=staffInfo.GetComponentsInChildren<Button>().Single(b=>b.name=="Upgrade staff "+id);
            bool allowed=grade<3 && a.StaffRankNeeded(id)<=a.rank && price<=funds;
            if(action.interactable!=allowed)throw new InvalidOperationException("Staff upgrade gate");
            if(!allowed)return;
            action.onClick.Invoke();
            if(page!=Page.Home || !StaffInfoOpen || a.staff[id]!=grade+1 || a.money!=funds-price ||
                !staffInfo.Find("Staff profile/Staff tier "+Agency.Grades[grade+1]+"/Active"))
                throw new InvalidOperationException("Direct staff upgrade");
        }

        void CheckHomeControls(string label)
        {
            if(label=="HQLoungeChoice")
            {
                var effects=seatPanel.body.GetComponentsInChildren<Coffee.UIEffects.UIEffect>();
                if(effects.Count(e=>e.transitionFilter==Coffee.UIEffects.TransitionFilter.Shiny && e.transitionTexture)!=1 ||
                    effects.Count(e=>e.toneFilter==Coffee.UIEffects.ToneFilter.Grayscale)!=1 ||
                    effects.Count(e=>e.gradationMode==Coffee.UIEffects.GradationMode.Vertical)!=2)
                    throw new InvalidOperationException("Lounge selection effects missing");
                var member=seatPanel.selected;
                int expected=a.RestDuration(member);
                TapSeat("Seat back");
                if(seatPanel.pos!=-1 || member.Room==4)throw new InvalidOperationException("Back assigned a seat");
                TapSeat("Room slot 1");
                TapSeat("Candidate 2");
                TapSeat("Apply seat");
                if(member.Room!=4 || a.RestSecondsLeft(member)!=expected || SeatOf(member)!=1)
                    throw new InvalidOperationException("Lounge forecast or assignment mismatch");
                TapSeat("Room slot 1");
                TapSeat("Apply seat");
                if(member.Room==4)throw new InvalidOperationException("Lounge release failed");
                return;
            }
            if(label.StartsWith("HQFloor",StringComparison.Ordinal))
            {
                overview.onClick.Invoke();
                world.RenderFrame(17);
                if(world.IsZoomed || !world.TryRoomRect(0,out var room) || room.yMin<0)
                    throw new InvalidOperationException("First floor reset");
                return;
            }
            if(label.StartsWith("HQGrowth",StringComparison.Ordinal)){CheckGrowth(label);return;}
            if(label.StartsWith("HQRecordingMeter",StringComparison.Ordinal)){CheckRecordingMeter(label);return;}
            if(label.StartsWith("HQRegularRecording",StringComparison.Ordinal)){CheckRegularRecordingControl(label);return;}
            if(label is "HQHome" or "HQHigh" or "HQLevel1")
            {
                for(int i=0;i<4;i++)
                {
                    var tag=(RectTransform)scene.Find("Agency view/Staff markers/Staff tag "+i);
                    var p=tag.anchoredPosition+new Vector2(tag.rect.width,-tag.rect.height)*.5f;
                    world.Pick(new Vector2(p.x/w,1+p.y/h));
                    if(!StaffInfoOpen || !staffInfo.GetComponentsInChildren<Text>().Any(t=>t.text==Agency.Staff[i]))
                        throw new InvalidOperationException($"Tag {i} picked another target");
                    CloseStaffInfo();
                    world.Pick(world.ReviewStaffPoint(i));
                    if(!StaffInfoOpen || !staffInfo.GetComponentsInChildren<Text>().Any(t=>t.text==Agency.Staff[i]))
                        throw new InvalidOperationException($"NPC {i} picked another target");
                    CloseStaffInfo();
                }
                world.CheckPicks();
                if(label=="HQHome")
                {
                    int rank=a.rank;
                    try
                    {
                        for(int grade=0;grade<Agency.Grades.Length;grade++)
                        {
                            a.rank=grade;
                            world.Refresh();
                            world.RenderFrame(20+grade*2);
                            world.VerifyFixedLayout();
                        }
                    }
                    finally
                    {
                        a.rank=rank;
                        world.Refresh();
                    }
                }
                return;
            }
            if(label.StartsWith("HQRoom",StringComparison.Ordinal))
            {
                int id=selectedRoom;
                if(id==0)for(int i=0;i<4;i++)
                {
                    staffStrip.GetChild(i).GetComponent<Button>().onClick.Invoke();
                    if(!CloseStaffInfo())throw new InvalidOperationException("Staff chip "+i);
                }
                roomEntry.onClick.Invoke();
                if(page!=Page.Room || roomId!=id)throw new InvalidOperationException("Missing room details");
                view.GetComponentsInChildren<Button>().Single(b=>b.name=="Close room").onClick.Invoke();
                if(page!=Page.Home || selectedRoom!=id)throw new InvalidOperationException("Lost room selection");
                overview.onClick.Invoke();
                if(world.IsZoomed || selectedRoom!=-1)throw new InvalidOperationException("Overview failed");
            }
            if(label.StartsWith("HQStaff",StringComparison.Ordinal) || label.StartsWith("HQBase",StringComparison.Ordinal))
            {
                CheckStaffManagement(label[label.Length-1]-'0');
            }
        }
    }

    public sealed partial class AgencyWorld
    {
        internal Vector2 ReviewStaffPoint(int id)
        {
            if(!staff.TryFigure(id,out var top,out var foot))throw new InvalidOperationException("No staff "+id);
            return lens.WorldToViewportPoint(Vector3.Lerp(foot,top,.70f));
        }
    }
}
#endif
