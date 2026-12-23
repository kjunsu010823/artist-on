using System;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp : MonoBehaviour
    {
        enum Page { Title, Home, Build, People, Office, Scout, Auction, PuzzleRoster, Puzzle, Mail, Alerts, Profile, Studio, Music, Money, Options, Idle, Room, Moment, Live, Receipt, Weekly, Exchange, ScoutSigned, Artists }
        Agency a;
        AgencyStore store;
        AgencyWorld world;
        AlbumPlayer player;
        RectTransform safe,scene,view,toast,review;
        Canvas canvas;
        Rect previous;
        float w,h,touched,check,toastUntil,nextScene;
        int artist, focus=-1, bidUnits, lot;
        bool loaded;
        Page page;
        Page puzzleOrigin = Page.PuzzleRoster;
        Page auctionOrigin = Page.Home;
        Page scoutOrigin = Page.Home;
        Text wallet,clockLabel;
        InputField nameField;
        string draftName;
        const float Pad=22;
        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        static readonly Color Mint=Theme.Hex(0x7BE2C3), Lilac=Theme.Hex(0xBDAAFF),Night=Theme.Hex(0x121724);
        bool Wide=>w>=h;
        static string Cash(long n)
        {
            if(n<0)return "-"+Cash(-n);
            return n>=100000000?(n/100000000d).ToString("0.##")+"억":
                n>=100000?(n/10000d).ToString("#,0.##")+"만":n.ToString("N0");
        }
#if ARTIST_ON_LOCAL
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var old=GameObject.Find("Hub UI");
            if(old)old.SetActive(false);
            var host=new GameObject("ARTIST ON",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            host.AddComponent<ArtistOnApp>();
        }
#endif
        void Start()
        {
#if ARTIST_ON_QA
            AudioListener.volume=0;
#endif
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=30;
            if(Camera.main){Camera.main.cullingMask=0;Camera.main.clearFlags=CameraClearFlags.SolidColor;Camera.main.backgroundColor=Night;}
            if(!EventSystem.current)new GameObject("Input",typeof(EventSystem),typeof(StandaloneInputModule));
            canvas=GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=500;
            Ui.Fill(Ui.Shape(transform,"Night",null,Night,Image.Type.Simple).rectTransform);
            safe=Ui.Node(transform,"Safe Area");
            Layout();
            scene=Ui.Node(safe,"Diorama");
            store=new AgencyStore(Application.persistentDataPath);
#if ARTIST_ON_STAGE
            if (StageProbe.ReadLaunch())
            {
#if UNITY_ANDROID
                if (StudioSolo.TryLaunch(transform)) return;
#endif
                SeedReview("FocusBand");
                a.music.paused = true;
            }
            else
#endif
            try { a=store.Load(); }
            catch(Exception e)
            {
                Debug.LogException(e);
                Txt(safe,"저장 기록을 열 수 없어요. 원본은 그대로 보존했어요.",28,Theme.Ink,16,0,w-32,h,true,true);
                return;
            }
#if ARTIST_ON_QA && UNITY_ANDROID
            string auctionGuest=ReadAuctionQaGuest();
            if(!string.IsNullOrEmpty(auctionGuest))
            {
                a=new Agency { clock=Now };
                Puzzles.Init(a);
                a.StartAgency(0);
                a.AdvanceTour(Now,true);
                AudioListener.volume=1;
            }
#endif
            Puzzles.Init(a);
            world=gameObject.AddComponent<AgencyWorld>();
            world.Init(scene,a);
            player=gameObject.AddComponent<AlbumPlayer>();
            world.Playback=player;
            draftName=a.HasConfirmedTitle?a.title:"";
            if(a.Founding || a.artists.Count>0)
            {
                artist=a.artists.Count>0?a.artists[0].id:0;
                player.Init(a,Save);
            }
            loaded=true;
            restoreGuest=!GameSession.IsLoggedIn;
            Progress(true);
            Go(a.artists.Count==0 && !a.Founding?Page.Title:Page.Home);
#if ARTIST_ON_QA && UNITY_ANDROID
            if(!string.IsNullOrEmpty(auctionGuest))
            {
                restoreGuest=false;
                GameSession.SetServer("http://127.0.0.1:18082/");
                StartCoroutine(AuthApi.LoginGuest(auctionGuest, session=>{
                    GameSession.Begin(session,true);
                    Go(Page.Exchange);
                }, error=>Debug.LogError("Auction QA login failed: "+error.message)));
            }
#endif
#if ARTIST_ON_STAGE
            if (StageProbe.Active) StartCoroutine(RunStageProbe());
#endif
        }
#if ARTIST_ON_QA && UNITY_ANDROID
        static string ReadAuctionQaGuest()
        {
            using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent=activity.Call<AndroidJavaObject>("getIntent");
            return intent.Call<string>("getStringExtra","auctionQaGuest");
        }
#endif
        void Layout()
        {
            Rect r=Screen.safeArea;
            if(r.width<1||r.height<1)r=new Rect(0,0,Screen.width,Screen.height);
            previous=r;
            LayoutGameArea(r);
        }
        void Progress(bool returning)
        {
#if ARTIST_ON_STAGE
            if (StageProbe.Soak) return;
#endif
            long now=Now;
            bool producing=a.Producing;
            int count=RewardProgress(now,returning,out bool settled);
            if(count>0||settled||a.restCompleted)
            {
                Save();world.Refresh();
                if(wallet)wallet.text=Cash(a.money)+" 원";
                RefreshHud();
                if(settled && page==Page.Scout)Go(Page.Scout);
                else RefreshAfterSettlement();
                if(producing && a.receiptTrack>0 && page is not (Page.Idle or Page.Music or Page.Studio))
                    Notify($"신곡 발매 완료  ·  외주 수익 +{a.CatalogPercent}%  ·  앨범에서 확인");
                else if(!returning && settled && page!=Page.Idle)Notify(a.settlement);
            }
        }
        void RefreshAfterSettlement()
        {
            if(!view || RewardsOpen)return;
            if(review){refreshPracticeQuote?.Invoke();return;}
            if(page==Page.People)People();
            else if(page==Page.Room || page==Page.Office)refreshRoom?.Invoke();
            else if(page==Page.Mail && !auctionInbox)RefreshMailboxStock();
            else if(page==Page.Artists || page==Page.PuzzleRoster || page==Page.Money || page==Page.Auction || page==Page.Profile || page==Page.Moment)Go(page);
        }
        void Save() => TrySave();
        bool TrySave()
        {
            if(!loaded)return true;
#if ARTIST_ON_STAGE
            if (StageProbe.Active) return true;
#endif
            try{store.Write(a);return true;}
            catch(Exception e){Debug.LogException(e);Notify("저장에 실패했어요. 기기의 여유 공간을 확인해 주세요.",8);return false;}
        }
        void OnApplicationPause(bool pause)
        {
            if(!loaded)return;
            listeningPaused=pause;
            cursor=default;
            if(pause){world.CancelTouches();Save();}
            else{Progress(true);DrawRewards();touched=Time.unscaledTime;}
        }
        void OnApplicationQuit(){if(loaded)Save();}
        void Update()
        {
            if(!loaded)return;
            float t=Time.unscaledTime;
            if(page==Page.Exchange)TickExchange();
            if(page==Page.Scout && scoutDraw!=null)TickScout(Time.unscaledDeltaTime);
            if(page==Page.ScoutSigned)scoutSigning.Tick(Time.unscaledDeltaTime);
            if(page==Page.Home)CheckHomeTrend(t);
            if(page==Page.Weekly && WeeklyTick())return;
            CountListening();
            CheckPlays(t);
            TickStudioBudget(t);
            hud?.Tick();
            world.Interactive=CanExplore || FoundingWorldActive;
            if (page==Page.Home && CanExplore) WarmArtistDetails();
            if(previous!=Screen.safeArea && Screen.safeArea.width>0)
            {
                Layout();
                DismissRecordingWarning();
                if(page!=Page.Puzzle && page!=Page.Music && page!=Page.Studio)Go(page);
                else DrawRewards();
            }
            if(toast&&t>=toastUntil)ClearToast();
            if(Input.touchCount>0||Input.GetMouseButton(0)||Input.anyKeyDown||Input.mouseScrollDelta!=Vector2.zero)touched=t;
            if(page==Page.Idle)RefreshFocusBudget(t);
            if(page==Page.Live)ShowFrame(player.ShowPosition);
            if(Input.GetKeyDown(KeyCode.Escape))
            {
                if(world.DraggingArtist){world.CancelTouches();return;}
                if(DismissRewards())return;
                if(CloseStaffInfo())return;
                if(DismissRecordingWarning())return;
                if(page==Page.Idle && (player.CloseFocusQueue() || CloseFocusRooms()))return;
                if(page==Page.Idle && focusQuiet){QuietFocus(false);return;}
                if((page==Page.Studio||page==Page.Music) && player.CloseStudioDialog())return;
                if(page==Page.Exchange){ExchangeBack();return;}
                if(page==Page.Weekly){WeeklyBack();return;}
                if(Guiding){if(review){Destroy(review.gameObject);review=null;}else if(!Puzzles.TryBack(view))SkipTour();return;}
                if(page==Page.Puzzle){if(!Puzzles.TryBack(view))Go(puzzleOrigin);return;}
                if(review)
                {
                    Destroy(review.gameObject);
                    review=null;
                    refreshPracticeQuote=null;
                    if(page==Page.Room)refreshRoom?.Invoke();
                    return;
                }
                if(page==Page.Room && CancelSeatSelection())return;
                if(page==Page.People){CloseMember();return;}
                if(page==Page.Home && world.IsZoomed){FitBuilding();return;}
                if(page==Page.Auction)Go(auctionOrigin);
                else if(page==Page.Scout || page==Page.ScoutSigned)Go(scoutOrigin);
                else if(page==Page.Moment)Go(Page.Alerts);
                else if(page==Page.Idle)Go(Page.Home);
                else if(page!=Page.Home&&page!=Page.Title)Go(Page.Home);
                else {Save(); Application.Quit();}
                return;
            }
            var utc=DateTimeOffset.UtcNow;
            a.recoveryFraction=utc.Millisecond*.001f;
            if(t>=check || (utc.ToUnixTimeSeconds()>a.recoveryClock))
            {
                check=t+1;
                Progress(false);
                RefreshRestStatus();
                if(page==Page.Money && !RewardsOpen)UpdateLedgerTimer();
                if(page==Page.Idle)
                {
                    if(clockLabel)clockLabel.text=DateTime.Now.ToString("HH:mm");
                    if(t>=nextScene)AdvanceFocusRoom();
                }
                else if(page==Page.Home && CanExplore && a.idleDelay>0 && t-touched>=a.idleDelay)Go(Page.Idle);
            }
        }
        void BeginContractFromPuzzle()
        {
            var x = a.Find(artist);
            if (x == null || a.Work(x) <= 0 || a.CurrentEnergy(x) <= 0) {
                Notify("블록을 배치하고 체력이 1 이상일 때 시작하세요.");
                return;
            }
            if(x.Room==1){Go(puzzleOrigin);return;}
            void StartWork()=>WithRecordingWarning(x,1,()=>{
                if (page != Page.Puzzle || a.CurrentEnergy(x) <= 0 || a.Work(x) <= 0) return;
                double before=a.Income().Net;
                if(puzzleSeat!=null)
                {
                    if(!ApplySeat(puzzleSeat))return;
                }
                else if(!a.Assign(x,1))return;
                bool saved=TrySave();
                world.Refresh();
                Go(puzzleOrigin);
                if(saved)TransferNotice(x,before);
                else Notify("저장에 실패했어요. 기기의 여유 공간을 확인해 주세요.",8);
            },outgoing:puzzleSeat?.previous);
            if(x.joinNextRecording && x.Room!=3)
            {
                int source=x.Room;
                Confirm(x.name+"의 다음 녹음 예약을 취소하고\n작업실로 이동할까요?",()=>{
                    if(page!=Page.Puzzle || a.Find(artist)!=x || x.Room!=source || !x.joinNextRecording)
                    {
                        Notify("배정 상태가 바뀌었어요. 다시 선택하세요.");
                        return;
                    }
                    StartWork();
                });
            }
            else StartWork();
        }

        void Go(Page p)
        {
            if(Guiding && p!=Page.Home)return;
            if(p==Page.Scout && page is not (Page.Scout or Page.Exchange or Page.Auction or Page.ScoutSigned))
                scoutOrigin=page==Page.Artists || StaffInfoOpen && (page is Page.Room or Page.Office) ? page : Page.Home;
            if(page==Page.Artists)LeaveArtistRoster();
            if(page==Page.Exchange && p!=page)LeaveExchange();
            if(page==Page.Scout && p!=page)scoutDraw=null;
            if(page==Page.ScoutSigned && p!=page)scoutSigning=null;
            if(page==Page.Mail && p!=page){auctionInbox=false;mailPage=0;}
            if(p==Page.Exchange && page!=p)BeginExchange();
            if(page==Page.Weekly && p!=Page.Weekly)LeaveWeekly();
            world.CancelTouches();
            if(page==Page.Live && p!=Page.Live){world.Concert(null);player.EndSong();}
            if(p==Page.Idle && RewardsOpen)return;
            CloseStaffInfo();
            if(p==Page.Idle && page!=Page.Idle)
            {
                focusRoom=focus>=0?focus:a.artists[0].Room;
                focusPinned=focusQuiet=false;
            }
            if(p==Page.Auction && page!=Page.Auction)
                auctionOrigin=page==Page.Scout || page==Page.Alerts ? page : Page.Home;
            if(p==Page.Puzzle && page!=Page.Puzzle)
                puzzleOrigin=page is Page.Room or Page.People || (page==Page.Home && !openMix && !openStorageExpansion)
                    ?page:Page.PuzzleRoster;
            if(p!=Page.Puzzle) puzzleSeat=null;
            if(p!=Page.Money)ledgerHistory=false;
            refreshPracticeQuote=null;
            seatPanel=null;
            refreshRoom=null;
            roomTimer=null;
            // Music keeps playing while the focus controls belong to a single page.
            player.HideFocusBar();
            RewardTransition(p);
            if(page!=Page.Idle || p!=Page.Idle)world.ClearGains();
            highlights=null;
            if(nameField)draftName=nameField.text;
            if(p!=Page.People)DetachArtistDetails();
            bool resumeHome=SwitchHome(p);
            if(view)
            {
                view.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(view.gameObject);
                else DestroyImmediate(view.gameObject);
            }
            ClearToast();
            bool rosterMix=openMix && page==Page.PuzzleRoster;
            page=p;
            touched=Time.unscaledTime;
            wallet=null;clockLabel=null;nameField=null;review=null;
            view=resumeHome?cachedHome:Ui.Fill(Ui.Node(safe,p.ToString()));
            scene.gameObject.SetActive(p==Page.Home||p==Page.Build||p==Page.People||p==Page.Idle||p==Page.Room||p==Page.Live);
            world.HomeInsets();
            world.RoomTapped=p==Page.Home || p==Page.Build ? OnWorldRoomTapped : null;
            world.StaffTapped=p==Page.Home && !Guiding ? OnHomeStaffTapped : null;
            world.ArtistTapped=p==Page.Home?OnArtistTapped:null;
            world.ArtistDrag=p==Page.Home && !Guiding?ShowDrag:null;
            world.ArtistRelease=p==Page.Home && !Guiding?EndDrag:null;
            world.Interactive=CanExplore || FoundingWorldActive;
            world.ReduceStage=false;
            Application.targetFrameRate=p==Page.Idle?12:30;
            Screen.sleepTimeout=p==Page.Idle && a.noSleep ? SleepTimeout.NeverSleep:SleepTimeout.SystemSetting;
            switch(p)
            {
                case Page.Title: Title();break;
                case Page.Home: Home(resumeHome);break;
                case Page.Build: Facilities();break;
                case Page.Money: Money();break;
                case Page.Options: Options();break;
                case Page.Office: Office();break;
                case Page.Scout: Scout();break;
                case Page.ScoutSigned: ShowScoutSigning();break;
                case Page.Exchange: DrawExchange();break;
                case Page.Auction: Auction();break;
                case Page.People: People();break;
                case Page.Artists: Artists();break;
                case Page.Room: RoomControls();break;
                case Page.PuzzleRoster: PuzzleRoster();break;
                case Page.Puzzle:
                    Puzzles.Show(view,a,artist,Save,()=>Go(puzzleOrigin),openMix,BeginContractFromPuzzle,
                        x=>"순수익 "+SignedRate(a.Income(x,1,puzzleSeat?.previous).Net-a.Income().Net)+"/분",rosterMix,openStorageExpansion);
                    openMix=openStorageExpansion=false;
                    break;
                case Page.Mail: Inbox(false);break;
                case Page.Alerts: Inbox(true);break;
                case Page.Moment: MomentPage();break;
                case Page.Live: StageScreen();break;
                case Page.Receipt: ShowReceipt();break;
                case Page.Profile: Profile();break;
                case Page.Weekly: WeeklyPage();break;
                case Page.Studio: case Page.Music:
                    player.OpenTrend=()=>OpenWeekly(Page.Music);
                    player.Show(view,p==Page.Studio,()=>Go(Page.Home));break;
                case Page.Idle: Idle();break;
            }
            DrawRewards();
            if(loaded && !Guiding && !RewardsOpen)FirstVisitHint(p);
        }
        void FirstVisitHint(Page page)
        {
            int flag=page switch {Page.Puzzle=>1,Page.Auction or Page.Exchange=>2,Page.Weekly=>4,_=>0};
            if(flag==0 || (a.tutorialSeen&flag)!=0)return;
            a.tutorialSeen|=flag;
            Save();
            Notify(flag==1?"블록을 길게 눌러 판에 배치하고, 효과와 예상 수익을 확인하세요.":
                flag==2?"아티스트의 잠재력과 현재 입찰가를 확인한 뒤 입찰하세요.":
                "주간 추천곡과 영향력을 확인하고, 앨범에서 음악을 감상해 보세요.",6);
        }
        RectTransform Plate(Transform parent,string title,float x,float y,float width,float height,Color ink,int radius=16)
        {
            var m=Ui.Shape(parent,title,radius==0?null:Shapes.Fill(radius),ink,radius==0?Image.Type.Simple:Image.Type.Sliced);
            return Ui.Place(m,x,y,width,height);
        }
        Text Txt(Transform parent,string text,int size,Color color,float x,float y,float width,float height,bool bold=false,bool center=false)
        {
            return Ui.Shrink(Ui.Line(parent,text,size,color,x,y,width,height,bold,center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft),Math.Max(12,size-10));
        }
        Button Btn(Transform parent,string text,float x,float y,float width,float height,Action click,int kind=0)
        {
            Color bg=click==null?Theme.Track:kind==1?Theme.Amber:kind==2?Theme.Hex(0x21403E):kind==3?Theme.Hex(0x393251):Theme.Raised;
            var rt=Plate(parent,text,x,y,width,height,bg,15);
            var image=rt.GetComponent<Image>();image.raycastTarget=true;
            var b=rt.gameObject.AddComponent<Button>();b.targetGraphic=image;b.interactable=click!=null;
            if(click!=null)b.onClick.AddListener(()=>{if(rt && rt.gameObject.activeInHierarchy){touched=Time.unscaledTime;click();}});
            Txt(rt,text,22,click==null?Theme.Disabled:kind==1?Theme.AmberInk:kind==2?Mint:kind==3?Lilac:Theme.Ink,6,2,width-12,height-4,true,true);
            return b;
        }
        void Notify(string msg,float seconds=3.5f)
        {
            if(!safe||string.IsNullOrEmpty(msg))return;
            ClearToast();
            float width=Math.Min(w-44,800);
            toast=Plate(safe,"Notice",(w-width)/2,92,width,62,Theme.Hex(0x35425B));
            Txt(toast,msg,21,Color.white,12,0,width-24,62,true,true);
            toastUntil=Time.unscaledTime+seconds;
        }
        void Done(string msg="",Page? dest=null)
        {
            Save();world.Refresh();Go(dest??page);Notify(msg);
        }
        void Header(string title,Page back=Page.Home)
        {
            Plate(view,"Header",0,0,w,84,Theme.Hex(0x0F141F),0);
            var arrow=Btn(view,"",18,10,68,64,()=>Go(back));
            arrow.name="돌아가기";
            Ui.Icon(arrow.transform,"back",30,Theme.Ink,19,17);
            Txt(view,title,30,Theme.Ink,108,10,w-344,64,true);
            wallet=Txt(view,Cash(a.money)+" 원",24,Theme.AmberTop,w-230,10,208,64,true);
            wallet.alignment=TextAnchor.MiddleRight;
        }
        void Title()
        {
            var art=Resources.Load<Texture2D>("ArtistOnTitle");
            if(art)
            {
                var pic=Ui.Node(view,"Title art").gameObject.AddComponent<RawImage>();pic.texture=art;
                float scale=Math.Max(w/art.width,h/art.height);
                Ui.Place(pic,(w-art.width*scale)/2,(h-art.height*scale)/2,art.width*scale,art.height*scale);
            }
            Plate(view,"Shade",0,0,w,h,new Color(.03f,.045f,.1f,.35f),0);
            var glass=Plate(view,"Welcome",36,Wide?24:Mathf.Min(h-354,h*.14f),Math.Min(608,w-72),312,Theme.Hex(0x101827,.94f),24);
            Txt(glass,"ARTIST  ON",45,Theme.Ink,28,10,420,70,true);
            Txt(glass,"나의 작은 기획사   /   기기에 저장되는 싱글 플레이",21,Mint,30,74,glass.rect.width-60,42);
            float width=glass.rect.width-56;
            var box=Plate(glass,"Agency name",28,124,width,66,Theme.Raised);
            Txt(box,"기획사 이름",20,Mint,16,0,135,66,true);
            var field=Plate(box,"Agency",146,5,width-152,56,Theme.Track);
            var hint=Txt(field,"기획사명을 입력하세요",21,Theme.Muted,15,0,width-182,56);
            var text=Txt(field,"",23,Theme.Ink,15,0,width-182,56);
            var face=field.GetComponent<Image>();face.raycastTarget=true;
            nameField=field.gameObject.AddComponent<InputField>();nameField.targetGraphic=face;
            nameField.textComponent=text;nameField.placeholder=hint;nameField.characterLimit=12;
            nameField.lineType=InputField.LineType.SingleLine;nameField.shouldHideMobileInput=true;nameField.text=draftName??"";
            nameField.onValueChanged.AddListener(value=>draftName=value);
            Btn(glass,"첫 사옥으로   ›",28,211,width,75,()=>{
                string title=Agency.ValidTitle(nameField.text);
                if(title==null){Notify("기획사 이름을 2~12글자로 입력해 주세요.");return;}
                if(!SaveFounding(()=>{
                    if(!a.BeginNamedFounding(Now,title))throw new InvalidOperationException("기획사 생성 상태를 확인해 주세요.");
                }) || !a.Founding)return;
                artist=0;
                player.Init(a,Save);
                Go(Page.Home);
            },1);
        }
    }
}
