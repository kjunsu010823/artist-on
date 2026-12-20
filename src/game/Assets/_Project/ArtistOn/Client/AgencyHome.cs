using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MusicTycoon.Core.UI.Kit;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] Role={"외주 수급과 자동 복귀","영입 잠재 진화와 고급 심사","연습 경험치와 집중 훈련","파트별 발매량 증가"};
        bool focusPinned, focusQuiet;
        int focusRoom;
        Text focusRoomTitle;
        RectTransform roomPicker;
        CanvasGroup focusHead,focusPlayer;

        void RefreshFocusBudget(float now)
        {
            bool stage = AgencyWorld.Enhanced && (focusRoom==2 || focusRoom==3);
            float age = FocusBudget.Age(now-touched);
            int target=FocusBudget.Rate(stage,age);
            if (Application.targetFrameRate!=target) Application.targetFrameRate=target;
            world.ReduceStage = stage && target==15;
        }

        void SetFocusRoom(int room, bool pin)
        {
            focusRoom=room;
            focusPinned=pin;
            nextScene=Time.unscaledTime+45;
            world.Focus(room,true);
            RefreshFocusBudget(Time.unscaledTime);
            if(focusRoomTitle)
                focusRoomTitle.text=(room<0?"사옥":Rooms[room])+"   ·   "+(pin?"고정":"자동")+"   ›";
        }

        void AdvanceFocusRoom()
        {
            if(focusPinned || roomPicker || player.FocusQueueOpen)return;
            var rooms=a.artists.Select(x=>x.Room).Distinct().Append(-1).ToArray();
            int index=Array.IndexOf(rooms,focusRoom);
            SetFocusRoom(rooms[(index+1)%rooms.Length],false);
        }

        bool CloseFocusRooms()
        {
            if(!roomPicker)return false;
            roomPicker.gameObject.SetActive(false);
            if(Application.isPlaying)Destroy(roomPicker.gameObject);else DestroyImmediate(roomPicker.gameObject);
            roomPicker=null;
            return true;
        }

        void FocusRooms()
        {
            if(roomPicker || player.FocusQueueOpen)return;
            roomPicker=Plate(view,"Focus rooms",0,0,w,h,Theme.Hex(0x060C19,.54f),0);
            Ui.Touch(Ui.Fill(Ui.Node(roomPicker,"Dismiss")),()=>CloseFocusRooms());
            float width=Math.Min(636,w-40), height=364;
            var card=Plate(roomPicker,"Rooms",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x151F2D),24);
            card.GetComponent<Image>().raycastTarget=true;
            Txt(card,"감상할 공간",26,Theme.Ink,24,12,width-150,64,true);
            Btn(card,"닫기",width-110,16,88,54,()=>CloseFocusRooms());
            float cell=(width-68)/3;
            for(int i=0;i<6;i++)
            {
                int room=i==5?-1:BuildOrder[i];
                bool enabled=room<0 || a.rooms[room]>0;
                Btn(card,room<0?"사옥 전체":Rooms[room],22+i%3*(cell+12),88+i/3*80,cell,68,enabled?()=>{
                    CloseFocusRooms();
                    SetFocusRoom(room,true);
                }:null,focusPinned && room==focusRoom?2:0);
            }
            Btn(card,"45초마다 자동으로 전환",22,264,width-44,74,()=>{
                CloseFocusRooms();
                SetFocusRoom(focusRoom,false);
            },focusPinned?0:2);
        }

        void QuietFocus(bool quiet)
        {
            focusQuiet=quiet;
            focusHead.alpha=focusPlayer.alpha=quiet?0:1;
            focusHead.blocksRaycasts=focusPlayer.blocksRaycasts=!quiet;
            focusHead.interactable=focusPlayer.interactable=!quiet;
            Ui.Place(scene,0,0,w,quiet?h:h-100);
            world.Refresh();
        }

        void Idle()
        {
            var surface=Ui.Fill(Ui.Node(view,"Focus canvas"));
            Ui.Touch(surface,()=>QuietFocus(!focusQuiet));
            var top=Ui.Place(Ui.Node(view,"Focus top"),0,0,w,108);
            focusHead=top.gameObject.AddComponent<CanvasGroup>();
            var clock=Plate(top,"Focus time",20,19,174,86,Theme.Hex(0x101728,.87f),22);
            clockLabel=Txt(clock,DateTime.Now.ToString("HH:mm"),36,Theme.Ink,0,1,174,53,true,true);
            Txt(clock,"집중 모드   /   LOFI",15,Mint,0,48,174,30,true,true);
            var select=Btn(top,"공간 선택",(w-226)/2,22,226,64,FocusRooms,2);
            focusRoomTitle=select.GetComponentInChildren<Text>();
            Btn(top,"사옥으로  ›",w-185,22,165,64,()=>Go(Page.Home));
            var dock=Ui.Place(Ui.Node(view,"Focus dock"),0,h-100,w,100);
            focusPlayer=dock.gameObject.AddComponent<CanvasGroup>();
            player.ShowFocusBar(dock,()=>player.ShowFocusQueue(view,w,h));
            SetFocusRoom(focusRoom,focusPinned);
            QuietFocus(focusQuiet);
        }
#if UNITY_EDITOR
        internal static void CheckPlaybackPages()
        {
            var host=new GameObject("Music page checks",typeof(RectTransform));
            int fps=Application.targetFrameRate, sleep=Screen.sleepTimeout;
            try
            {
                var app=host.AddComponent<ArtistOnApp>();
                app.safe=(RectTransform)host.transform;
                app.scene=Ui.Node(app.safe,"Diorama");
                app.a=new Agency{clock=Now};
                app.a.StartAgency(0);
                app.a.AdvanceTour(Now,true);
                app.a.music.paused=true;
                app.a.music.volume=MusicTycoon.Features.Playback.AudioPrefs.Bgm;
                app.world=host.AddComponent<AgencyWorld>();
                app.player=host.AddComponent<AlbumPlayer>();
                app.player.Init(app.a,null);
                void Visit(Page target,int width,int height)
                {
                    app.w=width;
                    app.h=height;
                    app.safe.sizeDelta=new Vector2(width,height);
                    app.Go(target);
                    int bars=host.GetComponentsInChildren<RectTransform>().Count(t=>t.name=="Music bar");
                    if(app.page!=target || bars!=(target==Page.Idle?1:0))
                        throw new InvalidOperationException("Music bar visibility on "+target);
                    if(target==Page.Home && (!app.view.Find("Shortcuts/앨범") || !app.view.Find("Shortcuts/관리") ||
                        !Mathf.Approximately(app.scene.rect.height,height-Theme.Hud-HomeDockHeight)))
                        throw new InvalidOperationException("Home shortcut and available room height");
                    if(target==Page.Music && !app.view.Find("Album player/Album content/Album controls"))
                        throw new InvalidOperationException("Missing library controls");
                }
                Visit(Page.Home,1460,720);
                app.view.Find("Shortcuts/관리").GetComponent<Button>().onClick.Invoke();
                if(!app.review || !app.review.Find("Menu/외주 퍼즐"))throw new InvalidOperationException("Management shortcuts");
                app.review.Find("Menu/닫기").GetComponent<Button>().onClick.Invoke();
                var home=app.view;
                app.CheckRoomPages();
                Visit(Page.People,1460,720);
                Visit(Page.Home,1460,720);
                if(app.view!=home)throw new InvalidOperationException("Expected cached home");
                Visit(Page.Music,1460,720);
                Visit(Page.Home,720,1460);
                Visit(Page.Idle,720,1460);
                void Tap(string path) => app.view.Find(path).GetComponent<Button>().onClick.Invoke();
                const string bar = "Focus dock/Now playing/Music bar/";
                const string queue = "Focus queue/Tracks/";
                var ledger = app.a.rewards;
                Tap(bar+"셔플");
                Tap(bar+"음악 보관함");
                if (app.view.Find(queue+"Track 1") || !app.view.Find(queue+"Track 0"))
                    throw new InvalidOperationException("Focus queue must only show available tracks");
                Tap(queue+"Close");
                if (app.page!=Page.Idle || app.RewardsOpen || !app.a.music.paused || app.view.Find("Focus queue"))
                    throw new InvalidOperationException("Closing focus queue must preserve the session");
                app.a.music.unlocked[0]=Now;
                host.GetComponent<AudioSource>().mute=true;
                Visit(Page.Idle,720,900);
                Tap(bar+"목록");
                Tap(queue+"Track 1");
                if (app.page!=Page.Idle || app.RewardsOpen || app.a.music.current!=1 || app.view.Find("Focus queue"))
                    throw new InvalidOperationException("Focus track selection must preserve the session");
                Visit(Page.Idle,1460,720);
                Tap(bar+"목록");
                if (!app.player.CloseFocusQueue() || app.player.CloseFocusQueue() || app.RewardsOpen ||
                    app.a.rewards!=ledger || !ledger.focus)
                    throw new InvalidOperationException("Focus back should dismiss the queue once");
                Tap("Focus top/공간 선택");
                Tap("Focus rooms/Rooms/연습실");
                app.AdvanceFocusRoom();
                if(!app.focusPinned || app.focusRoom!=2)throw new InvalidOperationException("Pinned room changed");
                Tap("Focus canvas");
                if(!app.focusQuiet || app.focusPlayer.blocksRaycasts || app.RewardsOpen)
                    throw new InvalidOperationException("Quiet focus still captures touches");
                Tap("Focus canvas");
                Tap("Focus top/공간 선택");
                Tap("Focus rooms/Rooms/45초마다 자동으로 전환");
                app.AdvanceFocusRoom();
                if(app.focusPinned || app.focusRoom==2 || app.a.rewards!=ledger)
                    throw new InvalidOperationException("Automatic room transition broke the session");
                Tap("Focus top/사옥으로  ›");
                app.Go(Page.Idle);
                if(app.page!=Page.Home || !app.RewardsOpen || !app.a.music.shuffle ||
                    !app.a.AcknowledgeRewards() || app.a.AcknowledgeRewards())
                    throw new InvalidOperationException("Focus exit and music state");
            }
            finally
            {
                DestroyImmediate(host);
                Application.targetFrameRate=fps;
                Screen.sleepTimeout=sleep;
            }
        }
#endif
        void Office()
        {
            Header("관리직");
            float width=Math.Min(w-44,900),left=(w-width)/2;
            float pitch=Math.Min((h-256)/4,128);
            Txt(view,"근무 중  "+a.staff.Count(v=>v>=0)+" / 4명",24,Mint,left,92,width-280,46,true);
            Txt(view,a.Automated?"자동 운영 중":"수동 운영",21,Theme.Ink,left+width-272,92,272,46,true).alignment=TextAnchor.MiddleRight;
            int count=a.rank==0?1:4;
            var list=Plate(view,"Staff",left,152,width,pitch*count,Theme.Hex(0x1C2332));
            for(int i=0;i<count;i++)
            {
                if(i>0)Plate(list,"Divider",16,i*pitch,width-32,1,Theme.Line,0);
                StaffSlot(Ui.Place(Ui.Node(list,Staff[i]),0,i*pitch,width,pitch),i);
            }
            float y=152+pitch*count+16;
            if(count==1)
            {
                StaffUnlock(view,left,y,width,161);
                y+=177;
            }
            Btn(view,"아티스트 영입  ›",left,y,width/2-7,70,()=>Go(Page.Scout),2);
            Btn(view,"건설 모드  ›",w/2+7,y,width/2-7,70,()=>Construction());
        }
        void Money()
        {
            Header("재무 장부");
            float width=Math.Min(900,w-44),left=(w-width)/2;
            float step=Math.Min(87,(h-326)/7);
            var ledger=Plate(view,"Ledger",left,102,width,4*step+28,Theme.Surface);
            void Line(RectTransform parent,string label,string value,float top,bool main=false)
            {
                float half=width/2;
                Txt(parent,label,main?24:21,main?Theme.Ink:Theme.Muted,24,top,half-28,step,main);
                var ink=main?(a.earned>=a.spent?Mint:Theme.Coral):Theme.Ink;
                Txt(parent,value,main?29:23,ink,half,top,half-24,step,true).alignment=TextAnchor.MiddleRight;
            }
            long net=a.earned-a.spent;
            Line(ledger,"누적 수지",(net>0?"+":"")+Cash(net)+"원",9,true);
            Plate(ledger,"Divider",24,step+13,width-48,1,Theme.Line,0);
            Line(ledger,"누적 수입",Cash(a.earned)+"원",step+18);
            Line(ledger,"누적 지출",Cash(a.spent)+"원",step*2+18);
            Line(ledger,"하루 고정비",Cash(a.DailyBill)+"원",step*3+18);
            float y=130+step*4;
            Txt(view,$"정기 녹음  {a.contracts:N0}회     ·     정식 발매  {a.published:N0}회",
                21,Theme.Ink,left+20,y,width-40,step,true);

            bool owing=a.debt>0;
            var loan=Plate(view,"Loan",left,y+step+12,width,step*2+102,Theme.Surface);
            Line(loan,"남은 대출금",Cash(a.debt)+"원",6);
            Line(loan,"대출 가능액",Cash(owing?0:a.LoanLimit)+"원",step+6);
            Txt(loan,"하루 이자는 남은 원금의 2%예요.",19,Theme.Muted,24,step*2+16,width-328,66);
            Btn(loan,owing?"보유액 안에서 상환":"대출 받기",width-288,step*2+16,268,66,()=>{
                if(!owing)Confirm("하루 이자 2%  ·  "+Cash(a.LoanLimit)+"원을 빌릴까요?",()=>{a.Loan();Done("대출금을 받았어요.");});
                else{long pay=a.Repay();Done(Cash(pay)+"원 상환했어요.");}
            },2);
            string note=a.PayrollSupported
                ? $"창립 급여 지원 중   ·   {(a.founderPayTicks+1)/2:N0}분 남음   ·   하루 9만 원 차감"
                : "초기 지원금과 대출·상환 금액은 누적 수지에 포함되지 않아요.";
            Txt(view,note,19,Theme.Muted,left+4,y+3*step+126,width-8,42);
        }
        void Options()
        {
            Header("설정");
            float width=Math.Min(900,w-44),left=(w-width)/2;
            float step=Math.Min(124,(h-280)/5),key=Math.Min(76,step-20);
            float span=Math.Min(444,width-272),x=width-20-span;
            RectTransform Group(string title,float y,int count)
            {
                Txt(view,title,23,Theme.Ink,left+4,y,width-8,44,true);
                var panel=Plate(view,title,left,y+48,width,count*step,Theme.Surface);
                for(int i=1;i<count;i++)Plate(panel,"Divider",20,i*step,width-40,1,Theme.Line,0);
                return panel;
            }

            var focusSettings=Group("집중 모드",96,2);
            Txt(focusSettings,"자동 전환",23,Theme.Ink,22,step/2-34,x-34,36,true);
            Txt(focusSettings,"사옥에서 조작이 없을 때",18,Theme.Muted,22,step/2,x-34,32);
            Txt(focusSettings,"화면 자동 잠금",23,Theme.Ink,22,step,x-34,step,true);
            void Choice(int row,int index,int count,string label,bool selected,Action choose)
            {
                float pitch=(span+8)/count;
                var option=Btn(focusSettings,label,x+index*pitch,row*step+(step-key)/2,pitch-8,key,choose);
                if(selected)
                {
                    option.image.color=Mint;
                    option.GetComponentInChildren<Text>().color=Theme.TealInk;
                }
            }
            int[] delays={0,30,90,180};
            for(int i=0;i<delays.Length;i++)
            {
                int seconds=delays[i];
                Choice(0,i,delays.Length,seconds==0?"끔":seconds+"초",a.idleDelay==seconds,()=>{
                    a.idleDelay=seconds;Done();
                });
            }
            Choice(1,0,2,"기기 설정대로",!a.noSleep,()=>{a.noSleep=false;Done();});
            Choice(1,1,2,"화면 켜 두기",a.noSleep,()=>{a.noSleep=true;Done();});

            float y=164+2*step;
            var tools=Group("안내 및 저장",y,3);
            void Tool(int i,string title,string label,Action open)
            {
                Txt(tools,title,23,Theme.Ink,22,i*step,width-294,step,true);
                Btn(tools,label,width-250,i*step+(step-key)/2,230,key,open);
            }
            Tool(0,a.founderAgency?"창립 이야기":"시설 안내","다시 보기  ›",()=>{guideOnly=true;guideIndex=0;Go(Page.Home);});
            Tool(1,"사옥 카메라","전체 보기  ›",()=>{focus=-1;world.ResetView();Go(Page.Home);});
            Tool(2,"이 기기에 저장","지금 저장",()=>{if(TrySave())Notify("이 기기에 저장했어요.");});
            Txt(view,"앱을 닫아도 운영은 이어져요. 복귀할 때 최대 30일분을 정산해요.",19,Theme.Muted,left+4,y+58+3*step,width-8,42);
        }
        void Confirm(string text,Action yes)
        {
            if(review)return;
            var shade=Plate(view,"Review",0,0,w,h,Theme.Hex(0x020510,.78f),0);
            review=shade;
            shade.GetComponent<Image>().raycastTarget=true;
            float width=Math.Min(690,w-44);
            var card=Plate(shade,"Confirm",(w-width)/2,h/2-120,width,240,Theme.Surface);
            Txt(card,text,24,Theme.Ink,20,15,width-40,110,true,true);
            void Close()
            {
                review=null;
                shade.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(shade.gameObject);else DestroyImmediate(shade.gameObject);
            }
            Btn(card,"취소",18,140,width/2-25,76,Close);
            Btn(card,"확인",width/2+7,140,width/2-25,76,()=>{Close();yes();},1);
        }
    }
}
