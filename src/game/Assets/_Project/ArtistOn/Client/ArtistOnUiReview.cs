#if UNITY_EDITOR || ARTIST_ON_STAGE
using System;
using System.IO;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    // Runs once in a dedicated batch editor. Never launch the normal app or attach a save store.
    public sealed partial class ArtistOnApp
    {
#if UNITY_EDITOR
        public static int CaptureReview()
        {
            string output = Environment.GetEnvironmentVariable("ARTIST_ON_PREVIEWS");
            if (!Application.isBatchMode || Application.isPlaying || string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Run tools/artist-on-harness/Review.ps1 in a fresh batch editor.");
            Directory.CreateDirectory(output);
            AlbumPlayer.CheckMusicGrid();
            AgencySky.Verify();
            CharacterActing.Verify();
            Agency.VerifyBonds();
            Agency.VerifyDuet();
            Agency.VerifyMoments();
            Agency.VerifyShows();
            Agency.VerifyStudioPlays();
            VerifyListening();
            AlbumPlayer.CheckParts();
            PerformanceRig.VerifyLife();
            FocusBudget.Verify();
            ReviewTransitions(Path.Combine(output, "transitions.csv"));
            var pages = new[] { "Tour", "Home", "Office", "Work", "Practice", "Choose", "Rookie",
                                "Recording", "Release", "Lounge", "Piece", "Focus", "FocusMusic",
                                "Warning", "Confirm", "StartWork", "Manage", "Return", "Requirements", "Booked",
                                "PracticeBeat", "AltBand", "Quiet", "FocusRooms", "FocusBand",
                                "FocusAlt", "FocusOffice", "FocusRecording", "FocusLounge",
                                "FocusIntro", "FocusLift", "FocusEnd", "FocusTired",
                                "FocusBond", "FocusDuet", "FocusHaram", "FocusSage", "FocusPlum", "FocusNavy", "FocusBallad", "FocusRnb",
                                "TakeDuet","TakeLetter","TakeLive","LineupPairs","PairConfirm","PairRecord",
                                "LetterHaram","LetterSage","LetterPlum","LetterNavy","FanStage","FanReceipt",
                                "CityMorning", "CityDay", "CityRain", "CitySnow", "CityCycle" };
            if (Environment.GetCommandLineArgs().Contains("-artistStudio")) pages=StudioPages;
            if (Environment.GetCommandLineArgs().Contains("-artistRooms")) pages=RoomPages;
            if (Environment.GetCommandLineArgs().Contains("-artistFacilities")) pages=RoomPages.Concat(FacilityPages).ToArray();
            if(Environment.GetCommandLineArgs().Contains("-artistBandRewards"))
                pages=new[]{"BandOffer","BandResult","BandStage","BandReceipt","BandRnb","BandReplay"};
            if(Environment.GetCommandLineArgs().Contains("-artistRecovery"))
                pages=new[]{"RestFull","RestSingle","RestColor","RestControl","RestMove","RestIdle",
                        "RestQuiet","RestOverview","RestZoom","RestEmpty"};
            bool readability=Environment.GetCommandLineArgs().Contains("-artistReadability");
            bool slots=Environment.GetCommandLineArgs().Contains("-artistSlots");
            bool puzzleUx=Environment.GetCommandLineArgs().Contains("-artistPuzzleUX");
            bool income=Environment.GetCommandLineArgs().Contains("-artistIncome");
            if(puzzleUx){readability=true;pages=PuzzleShots;}
            else if(income){Agency.VerifyIncome();Agency.VerifyRunway();readability=true;pages=IncomeShots;}
            else if(slots){readability=true;pages=SlotShots;}
            else if(readability)pages=ReadabilityShots;
            bool weekly=Environment.GetCommandLineArgs().Contains("-artistWeekly");
            if(weekly){readability=true;pages=WeeklyShots;}
            bool mailUx=Environment.GetCommandLineArgs().Contains("-artistMailUX");
            if(mailUx)pages=MailShots;
            bool storageUx=Environment.GetCommandLineArgs().Contains("-artistStorageUX");
            if(storageUx)pages=StorageShots.Concat(MailShots).ToArray();
            bool scoutUx=Environment.GetCommandLineArgs().Contains("-artistScoutUX");
            if(scoutUx)pages=ScoutShots;
            if(Environment.GetCommandLineArgs().Contains("-artistHomeShortcuts"))pages=new[]{"Home","Manage","Return","HQMenu"};
            bool foundingUx=Environment.GetCommandLineArgs().Contains("-artistFoundingUX");
            if(foundingUx)pages=new[]{"FoundingName","FoundingStart","FoundingRoom","FoundingAssign","FoundingPuzzle","FoundingPractice",
                "FoundingRest","FoundingLineup","FoundingRelease","FoundingComplete","FoundingHome","ReleaseBlocked","ReleaseReady","FoundingAI","WorkShortcutPrompt","WorkShortcutBoard"};
            var sizes = new[] { new Vector2Int(1460,720), new Vector2Int(720,1490), new Vector2Int(720,900) };
            if(foundingUx)sizes=new[]{new Vector2Int(1280,720),new Vector2Int(720,1280)};
            if(scoutUx)sizes=sizes.Concat(new[]{new Vector2Int(820,720),new Vector2Int(1280,720),new Vector2Int(720,720)}).ToArray();
            if(readability)sizes=sizes.Concat(new[] {
                new Vector2Int(1280,720),new Vector2Int(1000,720),new Vector2Int(820,720),new Vector2Int(1412,652),new Vector2Int(652,1412)
            }).ToArray();
            int count = 0;
            if(pages.Contains("RestFull")) File.WriteAllText(Path.Combine(output,"hair.csv"),
                "shot,frame,member,barCentre,barBottom,hairTop,gap,offsetX,width,height\n");
            using var index = new StreamWriter(Path.Combine(output, "states.csv"));
            index.WriteLine("image,width,height,page,activeButtons,activeLabels,focusStarted,rewardsPending");
            foreach (var size in sizes)
            foreach (string label in pages)
            {
                // 온라인 버전의 CanvasScaler는 너비와 높이를 함께 고려해 크기를 조정한다. 오프라인 버전의 짧은 변은 최소 720이다.
                if(readability)
                {
                    if(size.x==1280 && !label.StartsWith("Hall",StringComparison.Ordinal))continue;
                    bool online=label.StartsWith("Online",StringComparison.Ordinal);
                    if(online ? size.x==820 : Math.Min(size.x,size.y)<720)continue;
                }
                var root = new GameObject("Review " + label, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
                var app = root.AddComponent<ArtistOnApp>();
                app.enabled = false;
                string name = label + (size.y == 900 ? "Mini" : size.x==size.y?"Square":"") + size.x + ".png";
                app.ReviewPage(size.x, size.y, label, Path.Combine(output, name));
                int buttons = root.GetComponentsInChildren<Button>().Count(b => b.isActiveAndEnabled && b.IsInteractable());
                int labels = root.GetComponentsInChildren<Text>().Count(t => t.isActiveAndEnabled && !string.IsNullOrWhiteSpace(t.text));
                index.WriteLine($"{name},{size.x},{size.y},{app.page},{buttons},{labels},{app.a.rewards.focus},{app.RewardsOpen}");
                app.VerifyReviewAction(label);
                if(scoutUx)app.CheckScout(label);
                if(weekly)app.CheckWeekly(label);
                else if(storageUx && StorageShots.Contains(label))app.CheckStorage(label);
                else if(mailUx||storageUx)app.CheckMail(label);
                else if(income)app.CheckIncomeView(label);
                else if(readability && !puzzleUx)app.CheckMenuInteraction(label);
                // Each app owns a stage outside its canvas. Isolate the next frame, then exit the editor.
                root.SetActive(false);
                GameObject.Find("ARTIST ON • Diorama")?.SetActive(false);
                count++;
            }
            return count;
        }

        void CaptureRecovery(string file,Camera cam,RenderTexture target,Texture2D texture)
        {
            const int fps=12;
            var start=a.clock;
            a.recoveryClock=start;
            var folder=Path.Combine(Path.GetDirectoryName(file),"slide");
            Directory.CreateDirectory(folder);
            var previous=new float[4];
            for(int frame=0;frame<fps*10;frame++)
            {
                float seconds=frame/(float)fps;
                a.Advance(start+frame/fps);
                a.recoveryFraction=seconds-frame/fps;
                world.RenderFrame(10+seconds);
                Canvas.ForceUpdateCanvases();
                foreach(var member in a.artists)
                {
                    var node=scene.GetComponentsInChildren<RectTransform>().FirstOrDefault(r=>r.name=="Recovery "+member.id);
                    if(node==null)throw new InvalidOperationException("Missing recovery gauge "+member.id);
                    world.VerifyRecoveryBar(member.id,node,file,"Recovery",frame);
                    var fill=(RectTransform)node.Find("Track/Energy");
                    float value=fill.anchorMax.x;
                    if(value<=previous[member.id] || Mathf.Abs(value*120-a.RecoveryEnergy(member))>.001f)
                        throw new InvalidOperationException("Invalid recovery progress "+member.id+" frame "+frame);
                    previous[member.id]=value;
                }
                cam.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,frame.ToString("000")+".png"), texture.EncodeToPNG());
            }
            var first=a.Find(0);
            if(!a.Assign(first,2) || first.Room!=2)throw new InvalidOperationException("Move during rest");
            world.Refresh();
            world.RenderFrame(21);
            if(scene.GetComponentsInChildren<RectTransform>().Any(r=>r.name=="Recovery 0"))
                throw new InvalidOperationException("Gauge remained after leaving");
            // Reuse the same UI hierarchy, so a stale overlay cannot hide behind fresh test scenes.
            void CheckView(int room, bool idle, bool sheet, int expected, float time)
            {
                world.Focus(room,idle,sheet);
                world.RenderFrame(time);
                Canvas.ForceUpdateCanvases();
                var bars=scene.GetComponentsInChildren<RectTransform>().Count(r=>r.name.StartsWith("Recovery ",StringComparison.Ordinal));
                if(bars!=expected) throw new InvalidOperationException($"Stale recovery bars after focus change {room}/{idle}/{sheet} {bars}/{expected}");
            }
            CheckView(4,true,false,0,22);
            CheckView(-1,true,false,3,23);
            CheckView(4,false,true,0,24);
            CheckView(-1,false,false,3,25);
            Debug.Log("LOUNGE GAUGE PASS 4 persons x 120 frames, interrupt hides gauge, transitions 0/3/0/3");
        }

        void CaptureLoungeWalk(string file,Camera cam,RenderTexture target,Texture2D texture,RectTransform bar)
        {
            var folder=Path.Combine(Path.GetDirectoryName(file),"walk");
            Directory.CreateDirectory(folder);
            float minX=float.MaxValue, maxX=float.MinValue;
            var start=a.clock;
            a.recoveryClock=start;
            for(int frame=0;frame<216;frame++)
            {
                a.Advance(start+frame/12);
                a.recoveryFraction=frame%12/12f;
                world.RenderFrame(10+frame/12f);
                Canvas.ForceUpdateCanvases();
                world.VerifyRecoveryBar(3,bar,file,"Walk",frame);
                minX=Mathf.Min(minX,bar.anchoredPosition.x);
                maxX=Mathf.Max(maxX,bar.anchoredPosition.x);
                cam.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,frame.ToString("000")+".png"),texture.EncodeToPNG());
            }
            if(maxX-minX<100 || bar.anchoredPosition.x>minX+12)
                throw new InvalidOperationException("Turntable walk or return missing");
            Debug.Log($"HEAD TRACK PASS 216 walk frames, travel {maxX-minX}px");
        }

        void CaptureRecoveryZoom(string file,Camera cam,RenderTexture target,Texture2D texture,RectTransform[] bars)
        {
            var folder=Path.Combine(Path.GetDirectoryName(file),"zoom");
            Directory.CreateDirectory(folder);
            var start=a.clock;
            a.recoveryClock=start;
            for(int i=0;i<72;i++)
            {
                if(i==6)world.ResetView();
                if(i==40)world.Focus(4,false);
                a.Advance(start+i/24);
                a.recoveryFraction=i%24/24f;
                world.RenderFrame(10+i/24f);
                Canvas.ForceUpdateCanvases();
                foreach(var bar in bars)
                {
                    if(!bar.gameObject.activeInHierarchy)throw new InvalidOperationException("Lost gauge during zoom");
                    world.VerifyRecoveryBar(int.Parse(bar.name.Substring("Recovery ".Length)),bar,file,"Zoom",i);
                }
                cam.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,i.ToString("000")+".png"),texture.EncodeToPNG());
            }
            Debug.Log("HEAD TRACK PASS 72 zoom frames x 4 members");
        }

        void VerifyReviewAction(string label)
        {
            if(label=="WorkShortcutPrompt")
            {
                var sage=a.Find(1);
                TapSeat("취소");
                if(page!=Page.Home || review || sage.Room!=2)throw new InvalidOperationException("Work setup cancel changed assignment");
                DropArtist(1,1);
                TapSeat("퍼즐 바로가기");
                Go(puzzleOrigin);
                if(page!=Page.Home || sage.Room!=2 || a.Work(sage)!=0)
                    throw new InvalidOperationException("Leaving the empty puzzle must preserve original job");
                sage.energy=0;
                DropArtist(1,1);
                if(review || page!=Page.Home)throw new InvalidOperationException("Exhausted artist should require rest first");
                Debug.Log("WORK SHORTCUT CANCEL PASS");
            }
            if(label is "WorkShortcutBoard" or "FoundingPuzzle")
            {
                var member=a.Find(label=="FoundingPuzzle"?0:1);
                var sourceRoom=member.Room;
                long before=a.money;
                var block=a.puzzle.blocks.First(b=>b.owner<0 && b.shape==0);
                Canvas.ForceUpdateCanvases();
                var source=view.GetComponentsInChildren<PuzzleGesture>().Single(g=>g.name=="Block "+block.uid);
                int anchor=label=="FoundingPuzzle"?Puzzles.OriginForReview:Puzzles.SageTopRight-1;
                var target=view.GetComponentsInChildren<RectTransform>().Single(t=>t.name=="Cell "+anchor);
                Vector2 Point(RectTransform rect)=>RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,rect.TransformPoint(rect.rect.center));
                var ray=new UnityEngine.EventSystems.RaycastResult{gameObject=source.gameObject,module=GetComponent<GraphicRaycaster>()};
                var point=Point((RectTransform)source.transform);
                var pointer=new UnityEngine.EventSystems.PointerEventData(null){position=point,pressPosition=point,
                    eligibleForClick=true,pointerPressRaycast=ray,pointerCurrentRaycast=ray};
                source.OnPointerDown(pointer);
                source.CheckHold(PuzzleGesture.HoldSeconds);
                source.OnBeginDrag(pointer);
                pointer.position=Point(target);
                source.OnDrag(pointer);
                source.OnPointerUp(pointer);
                source.OnEndDrag(pointer);
                TapSeat("배치 확정");
                if(a.Work(member)<=0 || member.Room!=sourceRoom || block.owner!=member.id)
                    throw new InvalidOperationException("Puzzle must equip the selected member before moving");
                string startLabel=label=="FoundingPuzzle"?"첫 외주 시작":member.name+" 외주 시작";
                TapSeat(startLabel);
                if(label=="WorkShortcutBoard")
                {
                    if(!review || member.Room!=sourceRoom || !member.joinNextRecording)
                        throw new InvalidOperationException("Existing recording reservation was not protected");
                    TapSeat("취소");
                    if(page!=Page.Puzzle || member.Room!=sourceRoom || !member.joinNextRecording)
                        throw new InvalidOperationException("Cancelling work setup changed the recording reservation");
                    TapSeat(startLabel);
                    TapSeat("확인");
                    if(member.joinNextRecording)throw new InvalidOperationException("Confirmed transfer retained the old reservation");
                }
                if(page!=Page.Home || member.Room!=1 ||
                   label=="FoundingPuzzle" && (a.founderStep!=6 || a.money<=before))
                    throw new InvalidOperationException("Work setup did not start work");
                Debug.Log("WORK SHORTCUT START PASS "+label);
            }
            if(label=="FoundingName")
            {
                string submitted=a.title;
                ProgressFounding(true);
                Canvas.ForceUpdateCanvases();
                if(a.Founding || a.title!=submitted ||
                   !view.GetComponentsInChildren<Text>().Any(t=>t.name=="Agency name" && t.text==submitted))
                    throw new InvalidOperationException("The office HUD must retain the submitted name");
                Debug.Log("FOUNDING HOME NAME PASS "+submitted);
            }
            if(label=="LetterNavy")
            {
                // Simulate one practice settlement just before a stale offer is tapped.
                int x=a.MomentLead.id,y=a.MomentGuest.id;
                a.Together((1<<x)|(1<<y),29);
                long balance=a.money;
                TapStory("함께하기");
                if(!a.HasMoment || a.money!=balance || a.BondPoints(x,y)!=29)
                    throw new InvalidOperationException("Stale offer was granted");
                Debug.Log("MOMENT PASS stale_offer=blocked");
            }
            if(RoomPages.Contains(label)||FacilityShot(label))world.VerifyRoomActions(ShotRoom(label));
            if(FacilityShot(label)) CheckFacilityRoles(ShotRoom(label));
            if(label is "Transfer" or "Arrange" or "Break")
            {
                int room=ShotRoom(label);
                for(int turn=0;turn<4;turn++)
                {
                    foreach(var p in a.artists)p.job=room;
                    a.rooms[room]=1+turn%3;
                    var first=a.artists[0];
                    a.artists.RemoveAt(0);
                    a.artists.Add(first);
                    world.Refresh();
                    world.RenderFrame(20+turn);
                    world.VerifyRoomActions(room);
                }
            }
            if(label=="Interiors")world.VerifyFurnishings();
            if(label is "Unison" or "Sessions")world.VerifyHands();
            if(label is "FocusBand" or "Piano" or "Ensemble" or "Finish" or "Loft")
            {
                world.VerifyPracticeSet();
                if(label!="FocusBand" || world.RainVisible)world.CheckBandRoom();
            }
            if (label is "FocusBand" or "FocusAlt" or "FocusRecording" or "FocusBallad" or "FocusRnb")
            {
                var expected = label=="FocusBallad" ? StageGenre.Ballad : label=="FocusRnb" ? StageGenre.Rnb : StageGenre.Default;
                if (player.NowPlaying!=expected) throw new InvalidOperationException("Stage genre mismatch");
                world.VerifyDirector();
            }
            if (label=="FocusBand" || label=="FocusAlt" || label=="Focus")
                world.VerifyCues(label!="Focus");
            if(label=="Tour")
            {
                GetComponent<AudioSource>().mute=true;
                long before=a.money;
                view.GetComponentsInChildren<Button>().First(b=>b.name.EndsWith("듣고 시작하기")).onClick.Invoke();
                if(page!=Page.Studio || a.music.lineup[0]!=0 || a.money!=before || a.Touring || !a.Automated)
                    throw new InvalidOperationException("First preview must open the lead part for free");
                view.GetComponentsInChildren<Button>().First(b=>b.name=="배정 초기화").onClick.Invoke();
                player.PreviewLineup();
                if(a.music.lineup[0]!=0 || a.money!=before)throw new InvalidOperationException("Empty lineup preview");
            }
            if(label=="Requirements" && (!player.CloseStudioDialog() || a.published!=0))
                throw new InvalidOperationException("Requirements disclosure must not publish");
            if(label=="Return" && !Wide && (!overview.gameObject.activeSelf || !world.IsZoomed))
                throw new InvalidOperationException("Return to focused room needs an overview action");
            if(label=="Home" && view.GetComponentsInChildren<Button>().Count(b=>b.IsInteractable())>11)
                throw new InvalidOperationException("Home action count increased");
            if(label=="Warning" && (!DismissRecordingWarning() || a.studioTicks!=6 || a.artists[0].job!=1))
                throw new InvalidOperationException("Recording warning must preserve progress on cancel");
            if(label=="Confirm" && (!player.CloseStudioDialog() || a.studioTicks!=6 || a.published!=0))
                throw new InvalidOperationException("Closing the confirmation must not publish or reset");
            if(label=="FocusMusic" && (page!=Page.Idle || RewardsOpen || !a.rewards.focus || !player.CloseFocusQueue()))
                throw new InvalidOperationException("Focus queue interrupted playback");
            if(label!="StartWork")return;
            view.GetComponentsInChildren<Button>().First(b=>b.name=="윤하람 외주 시작").onClick.Invoke();
            if(page!=Page.Room || roomId!=1 || a.artists[0].job!=1)
                throw new InvalidOperationException("Paid assignment should return to the originating workroom");
        }

        // Observations, not assertions. A design change may legitimately change these outcomes.
        static void ReviewTransitions(string file)
        {
            var test = new Agency { clock = 1000 };
            Puzzles.Init(test);
            test.StartAgency(0);
            test.AdvanceTour(1000, true);
            var lead = test.artists[0];
            using var log = new StreamWriter(file);
            log.WriteLine("scenario,before,after,unit");
            long Income(int job)
            {
                if (!test.Assign(lead, job)) throw new InvalidOperationException("Cannot set review job");
                long balance = test.money;
                test.Advance(test.clock + 60);
                return test.money - balance;
            }
            log.WriteLine($"starter_board_idle_then_work,{Income(0)},{Income(1)},won_per_minute");
            test.money = 900000;
            int blocked = Enumerable.Range(1, 3).Count(i => test.Hire(i) != "");
            log.WriteLine($"non_manager_hiring_at_C,3,{blocked},blocked_candidates");
            test.artists.Add(new Artist { id=2, name=Agency.Names[2], job=3 });
            test.studioTicks = 6;
            if (!test.Assign(lead, 3)) throw new InvalidOperationException("Cannot join recording");
            log.WriteLine($"join_recording,6,{test.studioTicks},studio_ticks");
            test.studioTicks = 6;
            var single=new[] { -1, -1, -1, 2 };
            long expected=test.EstimateReleaseProfit(single), priorBalance=test.money;
            if (!test.Release(single, out long profit, out string error))
                throw new InvalidOperationException(error);
            if(profit!=expected || test.money!=priorBalance+expected)
                throw new InvalidOperationException("Preview must match actual net profit");
            log.WriteLine($"release_recording_member,6,{test.studioTicks},studio_ticks");
            log.WriteLine($"solo_release_net,0,{profit},won");
        }

        void ReviewPage(int width, int height, string label, string file)
        {
            w = width;
            h = height;
            var target = new RenderTexture(width, height, 24);
            var cam = new GameObject("Review camera").AddComponent<Camera>();
            var prior = RenderTexture.active;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                target.Create();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Night;
                cam.cullingMask = 1 << gameObject.layer;
                cam.orthographic = true;
                cam.orthographicSize = h / 2;
                cam.targetTexture = target;
                canvas = GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = cam;
                canvas.planeDistance = 1;
                canvas.scaleFactor = 1;
                Canvas.ForceUpdateCanvases();
                safe = Ui.Place(Ui.Node(transform, "Safe area"), 0, 0, w, h);
                scene = Ui.Node(safe, "View");
                int startSecond = label switch { "FocusIntro" => 0, "FocusLift" => 57, "FocusEnd" => 105, _ => 60 };
                bool variant = label is "FocusIntro" or "FocusLift" or "FocusEnd" or "FocusTired";
                int track = label switch { "FocusBallad" => 1, "FocusRnb" => 4, _ => 0 };
                int solo = label switch { "FocusHaram" => 0, "FocusSage" => 1, "FocusPlum" => 2, "FocusNavy" => 3, _ => -1 };
                variant |= label is "FocusBond" or "FocusDuet" || solo>=0 || track>0;
                bool roomShot=RoomPages.Contains(label)||FacilityShot(label);
                bool studioShot=StudioPages.Contains(label) || roomShot;
                SeedReview(label=="FocusDuet" ? "FocusAlt" : variant ? "FocusBand" : label);
                if(label.StartsWith("Founding",StringComparison.Ordinal))track=a.music.current;
                if(label.StartsWith("HQ",StringComparison.Ordinal))SeedHomeReview(label);
                bool recovering=label.StartsWith("Rest",StringComparison.Ordinal);
                if(recovering)
                {
                    a.rooms[4]=3;
                    a.studioTicks=0;
                    int[] energy=label=="RestFull"?new[]{12,36,55,85}:new[]{18,54,84,111};
                    foreach(var member in a.artists)
                    {
                        member.rest=0;
                        member.job=2;
                        member.energy=label=="RestSingle" && member.id==3 ? 36 : energy[member.id];
                        if(label!="RestEmpty" && (label!="RestSingle" || member.id==3))a.Assign(member,4);
                    }
                }
                if (Story(label)) StorySeed(label);
                if(roomShot)SeedRoomShot(label);
                else if(studioShot)SeedStudio(label);
                if (track>0)
                {
                    startSecond=170;
                    a.music.unlocked[track-1]=1;
                    a.music.current=track;
                }
                if (solo>=0)
                {
                    a.artists[solo].rest=10;
                    a.artists[solo].energy=45;
                }
                if (label=="FocusBond") a.Together(3,30);
                if (label=="FocusDuet") a.Together(12,10);
                if (label=="FocusTired") foreach (var artist in a.artists) artist.energy=12;
                world = gameObject.AddComponent<AgencyWorld>();
                world.Init(scene, a);
                player = gameObject.AddComponent<AlbumPlayer>();
                player.enabled = false;
                a.music.paused = true;
                a.music.volume = AudioPrefs.Bgm;
                player.Init(a, null);
                world.Playback=player;
                Go(label=="FoundingName"?Page.Title:Page.Home);
                if(label=="FoundingName")
                {
                    if(!nameField || nameField.text!="")throw new InvalidOperationException("Initial name must be empty");
                    string directory=Path.Combine(Path.GetTempPath(),"ArtistOnName-"+Guid.NewGuid().ToString("N"));
                    store=new AgencyStore(directory);
                    loaded=true;
                    try
                    {
                        nameField.text="달빛뮤직 스튜디오";
                        view.GetComponentsInChildren<Button>().First(b=>b.name=="첫 사옥으로   ›").onClick.Invoke();
                        var restored=store.Load();
                        if(!a.Founding || !a.titleConfirmed || a.title!="달빛뮤직 스튜디오" ||
                           restored.title!=a.title || !restored.titleConfirmed)
                            throw new InvalidOperationException("Submitted name was not saved");
                        if(!view.GetComponentsInChildren<Text>().Any(t=>t.text==a.title))
                            throw new InvalidOperationException("Founding HUD missing submitted agency name");
                        Debug.Log("FOUNDING NAME UI PASS submitted="+a.title+" saved="+restored.title);
                    }
                    finally
                    {
                        loaded=false;
                        foreach(string slot in new[]{"studio-0.json","studio-1.json","studio-0.json.tmp","studio-1.json.tmp"})
                            File.Delete(Path.Combine(directory,slot));
                        if(Directory.Exists(directory) && !Directory.EnumerateFileSystemEntries(directory).Any())Directory.Delete(directory);
                    }
                }
                if(label is "WorkShortcutPrompt" or "WorkShortcutBoard")
                {
                    var sage=a.Find(1);
                    if(a.Work(sage)!=0 || sage.Room!=2)throw new InvalidOperationException("Empty work board fixture");
                    if(label=="WorkShortcutBoard")sage.joinNextRecording=true;
                    DropArtist(1,1);
                    if(!review || sage.Room!=2)throw new InvalidOperationException("Work shortcut prompt missing");
                    if(label=="WorkShortcutBoard")
                    {
                        TapSeat("퍼즐 바로가기");
                        if(page!=Page.Puzzle || artist!=1 || puzzleOrigin!=Page.Home || sage.Room!=2)
                            throw new InvalidOperationException("Work shortcut opened the wrong board");
                    }
                }
                if(label is "ReleaseBlocked" or "ReleaseReady")
                {
                    a.artists.ForEach(member=>{member.rest=0;member.energy=120;member.job=0;});
                    a.music.lineup=Enumerable.Repeat(-1,8).ToArray();
                    a.music.arrangedFor[0]=-1;
                    a.music.studioRoster[0]=0;
                    a.music.genre=0;
                    if(label=="ReleaseReady")
                    {
                        foreach(var member in a.artists){member.xp[member.Main]=120;member.job=3;}
                        a.staff[3]=0;
                    }
                    else {a.Find(0).job=3;a.Find(0).xp[0]=0;}
                    Go(Page.Studio);
                }
                if(label=="FoundingAI")
                    MusicTycoon.ArtistOn.Ai.ArtistOnAiPanel.Preview(view);
                switch (roomShot ? "" : variant ? "FocusBand" : label)
                {
                    case "Piece": Go(Page.Puzzle); break;
                    case "Manage": Go(Page.Home); break;
                    case "Return": OnRoomTapped(2); Go(Page.Home); break;
                    case "StartWork":
                        a.artists[0].job=0;
                        OnRoomTapped(1);
                        OpenPuzzle(a.artists[0]);
                        break;
                    case "Warning": OnRoomTapped(3); ReviewSeatJoin(); break;
                    case "Booked":
                        OnRoomTapped(3);
                        ReviewSeatJoin();
                        view.GetComponentsInChildren<Button>().First(b=>b.name=="다음 녹음에 합류 예약").onClick.Invoke();
                        if(!a.artists[0].joinNextRecording || a.studioTicks!=6)throw new InvalidOperationException("Reservation interrupted session");
                        break;
                    case "Requirements":
                        Go(Page.Studio);
                        view.GetComponentsInChildren<Button>().First(b=>b.name=="해금 조건").onClick.Invoke();
                        break;
                    case "Confirm":
                        Go(Page.Studio);
                        view.GetComponentsInChildren<Button>().First(b=>b.name=="발매 진행").onClick.Invoke();
                        break;
                    case "Release": Go(Page.Studio); break;
                    case "Quiet": case "FocusRooms": case "FocusBand": case "FocusAlt":
                    case "FocusOffice": case "FocusRecording": case "FocusLounge":
                    case "Focus":
                    case "FocusMusic":
                        Go(Page.Idle);
                        if (page != Page.Idle || !a.rewards.focus)
                            throw new InvalidOperationException("Could not enter focus mode");
                        if (label == "FocusMusic")
                            view.Find("Focus dock/Now playing/Music bar/음악 보관함").GetComponent<Button>().onClick.Invoke();
                        if(label=="FocusRooms")FocusRooms();
                        if(label=="Quiet")QuietFocus(true);
                        int pin = solo>=0 ? 4 : variant ? 2 : label switch {
                            "FocusOffice" => 0, "FocusBand" or "FocusAlt" or "FocusIntro" or "FocusLift" or "FocusEnd" or "FocusTired" => 2,
                            "FocusRecording" => 3, "FocusLounge" => 4, _ => -1
                        };
                        if (pin >= 0)
                        {
                            if (a.rooms[pin] <= 0 || !a.artists.Any(member => member.Room == pin))
                                throw new InvalidOperationException("Empty review room " + label);
                            SetFocusRoom(pin,true);
                        }
                        break;
                    case "Office": OnRoomTapped(0); break;
                    case "Work": OnRoomTapped(1); break;
                    case "Practice": case "PracticeBeat": case "AltBand": case "Choose": case "Rookie":
                        OnRoomTapped(2);
                        if (label == "Choose") ChoosePractice(a.artists[1]);
                        break;
                    case "Recording": OnRoomTapped(3); break;
                    case "Lounge": OnRoomTapped(4); break;
                }
                if(recovering)
                {
                    if(label=="RestControl") OnRoomTapped(4);
                    else if(label=="RestMove") OnRoomTapped(2);
                    else if(label=="RestZoom") world.Focus(4,false);
                    else if(label is "RestIdle" or "RestQuiet" or "RestOverview")
                    {
                        Go(Page.Idle);
                        SetFocusRoom(label=="RestOverview"?-1:4,true);
                        if(label=="RestQuiet")QuietFocus(true);
                    }
                }
                ReviewMenu(label);
                if(MailShots.Contains(label))MailPreview(label);
                if(StorageShots.Contains(label))StoragePreview(label);
                if(ScoutShots.Contains(label))ScoutPreview(label);
                switch(label)
                {
                    default: if(WeeklyShots.Contains(label))WeeklyPreview(label);break;
                    case "WeeklyAlbum": Go(Page.Music);break;
                    case "WeeklyMenu": Go(Page.Music);break;
                    case "WeeklyHome": previewWeeklyBadge=true;Go(Page.Home);break;
                    case "WeeklyMail": Go(Page.Mail);break;
                    case "WeeklyProfile": Go(Page.Profile);break;
                }
                if(PuzzleShots.Contains(label) || label.StartsWith("BoardGrade",StringComparison.Ordinal))PuzzleReview(label);
                if(IncomeShots.Contains(label)){a.clock=a.recoveryClock=Now;IncomeMenu(label);}
                if (Story(label)) StoryOpen(label);
                if(BandShot(label))track=a.music.current;
                if(roomShot){Go(Page.Idle);SetFocusRoom(ShotRoom(label),true);if(FacilityShot(label))QuietFocus(true);}
                else if(studioShot)OpenStudioShot(label);
                if (clockLabel) clockLabel.text = "10:30";
                if(IncomeShots.Contains(label) && page==Page.Money)UpdateLedgerTimer(a.clock);
                else a.clock = Now;
                UpdateRoomTimer();
                Canvas.ForceUpdateCanvases();
                float moment = label=="PracticeBeat" ? .32f : 0;
                player.ReviewPlayback(startSecond+moment,track);
                world.ReviewSky = AgencySky.Scenario(label,moment);
                if (scene.gameObject.activeSelf) world.RenderFrame(10+moment);
                if(label.StartsWith("HQ",StringComparison.Ordinal))CheckHomeFrame(label);
                if(label=="Rotation"){world.PreviewWalk();world.RenderFrame(10+moment);}
                if(label.StartsWith("Founding",StringComparison.Ordinal) && a.Founding && highlights!=null)PlaceLevels();
                if(label=="Founders"){if(highlights!=null)PlaceLevels();world.VerifyFounding(0);}
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = target;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(file, tex.EncodeToPNG());
                if(ScoutShots.Contains(label))
                {
                    ReviewType(file,label,view);
                    if((label is "ScoutSleeves" or "ScoutUpgrade" or "ScoutNew") && width==1280 && Environment.GetCommandLineArgs().Contains("-artistMotion"))
                        CaptureScout(file,cam,target,tex);
                }
                if(label=="HallIntro" && width==1280)CaptureExchange(file,cam,target,tex);
                if(label=="HallRace")CaptureRace(file,cam,target,tex);
                if(WeeklyShots.Contains(label) && page==Page.Weekly)ReviewType(file,label,view);
                else if(MailShots.Contains(label) && page==Page.Mail)ReviewType(file,label,view);
                else if(label is "StorageExpandC" or "StorageExpandS")
                    ReviewType(file,label,view.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Expand storage"));
                else if(PuzzleShots.Contains(label) && label.StartsWith("Mix",StringComparison.Ordinal))
                    ReviewType(file,label,view.GetComponentsInChildren<RectTransform>().Single(r=>r.name=="Mix result"));
                else if(label.StartsWith("HQGrowth",StringComparison.Ordinal) || label.StartsWith("HQLounge",StringComparison.Ordinal) ||
                        Environment.GetCommandLineArgs().Any(k=>k=="-artistReadability" || k=="-artistSlots" || k=="-artistIncome")) ReviewType(file,label);
                if(recovering)
                {
                    int expected=label switch {
                        "RestSingle"=>1,
                        "RestFull" or "RestColor" or "RestZoom" or "RestOverview"=>4,
                        _=>0
                    };
                    var bars=scene.GetComponentsInChildren<RectTransform>()
                        .Where(r=>r.name.StartsWith("Recovery ",StringComparison.Ordinal)).ToArray();
                    if(bars.Length!=expected)
                        throw new InvalidOperationException($"Gauge count {label} {width}x{height}: {bars.Length}/{expected}");
                    for(int i=0;i<bars.Length;i++)
                    {
                        var r=bars[i];
                        world.VerifyRecoveryBar(int.Parse(r.name.Substring("Recovery ".Length)),r,file,Path.GetFileNameWithoutExtension(file),0);
                        var graphics=r.GetComponentsInChildren<Graphic>();
                        if(graphics.Length!=2 || graphics.Any(g=>g is not Image) || r.GetComponent<Graphic>())
                            throw new InvalidOperationException("Recovery should only have track and fill");
                        if(graphics.Any(g=>g.raycastTarget))
                            throw new InvalidOperationException("Gauge blocks taps");
                        for(int j=0;j<i;j++)
                        {
                            var other=bars[j];
                            if(Mathf.Abs(r.anchoredPosition.x-other.anchoredPosition.x)<r.rect.width &&
                               Mathf.Abs(r.anchoredPosition.y-other.anchoredPosition.y)<r.rect.height)
                                throw new InvalidOperationException("Overlapping gauges "+label);
                        }
                    }
                    Debug.Log($"OVERVIEW PASS {label} {width}x{height} bars={bars.Length} overhead, no badge or label");
                    if(label=="RestFull" && width==1460)CaptureRecovery(file,cam,target,tex);
                    if(label=="RestSingle" && width==1460)CaptureLoungeWalk(file,cam,target,tex,bars[0]);
                    if(label=="RestZoom" && width==1460)CaptureRecoveryZoom(file,cam,target,tex,bars);
                }
                if(label=="HQGrowthGains" && width==1460 && height==720 &&
                   Environment.GetEnvironmentVariable("ARTIST_GAIN_CLIP")=="1")
                {
                    using var clip=File.Create(Path.ChangeExtension(file,"rgb"));
                    for(int i=0;i<60;i++)
                    {
                        world.RenderFrame(12+i/24f);
                        Canvas.ForceUpdateCanvases();
                        cam.Render();
                        RenderTexture.active=target;
                        tex.ReadPixels(new Rect(0,0,width,height),0,0,false);
                        var rgb=tex.GetRawTextureData();
                        clip.Write(rgb,0,rgb.Length);
                    }
                }
                bool storyClip=label is "TakeDuet" or "TakeLetter" or "TakeLive";
                if(width==1460 && (studioShot || variant || storyClip || label is "Practice" or "AltBand" or "Focus" or "FocusOffice"
                    or "FocusBand" or "FocusAlt" or "FocusRecording" or "FocusLounge"
                    or "CityRain" or "CitySnow" or "CityCycle") &&
                    Environment.GetCommandLineArgs().Contains("-artistMotion"))
                {
                    // Sample the live 3D scene at its own render cadence. The review never records device audio.
                    int fps=label.StartsWith("Focus",StringComparison.Ordinal)?8:
                        (studioShot || storyClip || label.StartsWith("City",StringComparison.Ordinal))?10:20;
                    string raw=Path.Combine(Path.GetDirectoryName(file),"..",label+".rgb");
                    using var buffer=File.Create(raw);
                    for(int i=0;i<6*fps;i++)
                    {
                        if(i>0)
                        {
                            player.ReviewPlayback(startSecond+i/(double)fps,label=="Founders"?a.music.current:track);
                            world.ReviewSky = AgencySky.Scenario(label,i/(float)fps);
                            if(storyClip) StoryFrame(label,i);
                            if(roomShot)RoomFrame(label,i);
                            else if(studioShot)StudioFrame(label,i);
                            if(scene.gameObject.activeSelf) world.RenderFrame(10f+i/(float)fps);
                            if(FacilityShot(label) && i is 9 or 20 or 28 or 41 or 59)
                                world.VerifyFacility(ShotRoom(label),1+i/20,i>=40?15:7,i is 9 or 28);
                            if(label=="Transfer" && i%10==0)world.VerifyRoomActions(3);
                            if(label=="Rise" && (i%15==5 || i%15==14))world.VerifyRise(i);
                            if(label=="Founders" && i%4==0){if(highlights!=null)PlaceLevels();world.VerifyFounding(i/4);}
                            if(label=="Arrival" && i is 10 or 30 or 44 or 58)world.VerifyVisit(i);
                            Canvas.ForceUpdateCanvases();
                            cam.Render();
                            RenderTexture.active=target;
                            tex.ReadPixels(new Rect(0,0,width,height),0,0,false);
                        }
                        var rgb=tex.GetRawTextureData();
                        buffer.Write(rgb,0,rgb.Length);
                    }
                    if(FacilityShot(label) && Environment.GetEnvironmentVariable("ARTIST_ROOM_PIXELS") is string rooms &&
                       (rooms=="all" || rooms==label))
                        world.CaptureFacilityPixels(Path.Combine(Path.GetDirectoryName(raw),"pixels",label));
                    if(label=="Arrival") CaptureEntrances(Path.GetDirectoryName(raw),cam,target,tex);
                    if(label=="Ensemble") world.CheckRainMusic();
                }
            }
            finally
            {
                RenderTexture.active = prior;
                cam.targetTexture = null;
                target.Release();
                DestroyImmediate(tex);
                DestroyImmediate(target);
                DestroyImmediate(cam.gameObject);
            }
        }

#endif
        void SeedReview(string label)
        {
            if(label=="FoundingName")
            {
                a=new Agency{clock=Now};
                draftName="";
                return;
            }
            if(label.StartsWith("Founding",StringComparison.Ordinal))
            {
                a=new Agency{clock=Now,title="라이트웨이브 스튜디오"};
                a.BeginFounding(Now);
                int step=label switch {"FoundingStart"=>0,"FoundingRoom"=>2,"FoundingAssign"=>2,"FoundingPuzzle"=>5,
                    "FoundingPractice"=>7,"FoundingRest"=>8,"FoundingLineup"=>12,"FoundingRelease"=>13,
                    "FoundingComplete"=>14,_=>15};
                while(a.founderStep<step)a.NextFounding(Now);
                if(label is "FoundingAssign" or "FoundingPuzzle" or "FoundingRest")a.PrepareFoundingRoom();
                if(label=="FoundingLineup")a.ChooseFoundingPart(0,0);
                return;
            }
            a = new Agency { clock = 1000 };
            Puzzles.Init(a);
            a.StartAgency(0);
            if (label != "Tour")
            {
                a.AdvanceTour(1000, true);
                a.artists.Add(new Artist { id=1, name=Agency.Names[1], job=2 });
                a.artists.Add(new Artist { id=2, name=Agency.Names[2], job=3 });
                a.artists.Add(new Artist { id=3, name=Agency.Names[3], job=0 });
                a.BeginFocus();
                a.Accrue(1540, false, out _);
                a.rewards = new RewardLedger();
                a.money = 900000;
                a.artists[0].job = 1;
                a.artists[1].session = 1;
                a.artists[1].xp[1] = 92;
                a.artists[3].job = 2;
                a.artists[3].session = 2;
                a.artists[3].rest = 10;
                a.artists[3].energy = 62;
                a.studioTicks = 6;
                if (label == "FocusOffice") a.artists[0].job = 0;
                if (label is "Practice" or "PracticeBeat" or "AltBand" or "Choose" or "FocusBand" or "FocusAlt")
                {
                    var sessions = label is "AltBand" or "FocusAlt" ? new[] { 5, 4, 3, 0 } : new[] { 0, 1, 3, 2 };
                    for (int i = 0; i < 4; i++)
                    {
                        a.artists[i].session = sessions[i];
                        a.artists[i].job = 2;
                        a.artists[i].rest = 0;
                        a.artists[i].xp[sessions[i]] = 80 - i * 14;
                    }
                }
                if (label == "Rookie") a.artists.RemoveRange(1, 3);
            }
            a.clock = Now;
        }
    }
}
#endif
