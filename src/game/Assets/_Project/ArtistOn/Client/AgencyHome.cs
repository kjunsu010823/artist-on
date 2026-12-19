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
        void Idle()
        {
            Ui.Place(scene,0,0,w,h-100);
            int initial=focus>=0?focus:a.artists[0].Room;
            next=Array.IndexOf(a.artists.Select(x=>x.Room).Distinct().ToArray(),initial);
            nextScene=Time.unscaledTime+45;
            world.Focus(initial,true);
            var clock=Plate(view,"Focus time",24,22,208,96,Theme.Hex(0x141B2C,.75f),22);
            clockLabel=Txt(clock,DateTime.Now.ToString("HH:mm"),41,Theme.Ink,0,2,208,61,true,true);
            Txt(clock,"집중 모드    /    LOFI",17,Mint,6,57,196,30,true,true);
            Btn(view,"사옥으로  ›",w-189,29,165,64,()=>Go(Page.Home));
            player.ShowFocusBar(Ui.Place(Ui.Node(view,"Focus dock"),0,h-100,w,100),
                ()=>player.ShowFocusQueue(view,w,h));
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
                Tap("사옥으로  ›");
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
            Header("기획실   /   관리직");
            float height=Math.Min((h-208)/4,172);
            for(int i=0;i<4;i++)
            {
                int k=i,grade=a.staff[i];
                if(i==1 && a.rank==0)
                {
                    StaffUnlock(view,22,94+height,w-44,height*2-10);
                    break;
                }
                var tile=Plate(view,Staff[i],22,94+i*height,w-44,height-10,Theme.Surface);
                Txt(tile,Staff[i]+"   "+(grade<0?"미채용":Grades[grade].ToString())+"     특성  ?",25,Theme.Ink,22,5,w-325,height*.43f,true);
                Txt(tile,Role[i]+(i==0&&a.Automated?"   ·   ON":""),20,Mint,22,height*.43f,w-325,height*.39f);
                long price=i==0&&grade<0?0:StaffCost(grade);
                Btn(tile,grade>=a.rank?(grade==3?"최고 랭크":Grades[grade+1]+"부터 승급"):(grade<0?"채용  ":"승급  ")+(price==0?"무료":Cash(price)),w-283,14,222,height-38,grade>=a.rank?null:()=>{
                    string error=a.Hire(k);if(error!=""){Notify(error);return;}Done(Staff[k]+"   "+Grades[a.staff[k]]);
                },grade<0?1:2);
            }
            Btn(view,"아티스트 영입",22,100+4*height,w/2-29,73,()=>Go(Page.Scout),1);
            Btn(view,"건설 모드",w/2+7,100+4*height,w/2-29,73,()=>Construction());
        }
        void Money()
        {
            Header("기획사 장부");
            float step=Math.Min(73,(h-252)/7);
            string[] titles={"누적 운영 수입","누적 지출","고정비  /  현실 24시간","정기 공급 횟수","정식 발매 횟수","남은 대출금  ·  하루 원금의 2% 이자","대출 가능액"};
            string[] values={Cash(a.earned)+" 원",Cash(a.spent)+" 원",Cash(a.DailyBill)+" 원",a.contracts+" 회",a.published+" 회",Cash(a.debt)+" 원",Cash(a.debt>0?0:a.LoanLimit)+" 원"};
            for(int i=0;i<titles.Length;i++)
            {
                float y=96+i*step;
                Txt(view,titles[i],21,Theme.Muted,32,y,w*.6f,step);
                Txt(view,values[i],23,i==0?Mint:Theme.Ink,w*.64f,y,w*.33f,step,true,true);
            }
            Btn(view,a.debt==0?"대출 받기  ·  "+Cash(a.LoanLimit):"보유액 안에서 상환",22,114+step*7,w-44,73,()=>{
                if(a.debt==0)Confirm("하루 이자 2%  ·  "+Cash(a.LoanLimit)+"원을 빌릴까요?",()=>{a.Loan();Done("대출금을 받았어요.");});
                else{long pay=a.Repay();Done(Cash(pay)+"원 상환했어요.");}
            },2);
            Txt(view,"초기 지원금과 대출·상환은 누적 영업 수지에서 제외해요.",18,Theme.Muted,22,194+step*7,w-44,40,false,true);
        }
        void Options()
        {
            Header("설정");
            float gap=Math.Min(115,(h-195)/5);
            string[] rows={"홈에서 집중 모드로 전환","집중 모드 화면 켜 두기","시설 안내","사옥 카메라","기기 저장"};
            for(int i=0;i<5;i++)Txt(view,rows[i],24,Theme.Ink,30,105+i*gap,w-365,gap,true);
            void Option(int slot,string label,Action action)=>Btn(view,label,w-324,108+slot*gap,300,gap-12,action,2);
            Option(0,a.idleDelay==0?"사용 안 함":a.idleDelay+"초 후",()=>{a.idleDelay=a.idleDelay switch{90=>180,180=>0,0=>30,_=>90};Done();});
            Option(1,a.noSleep?"켜짐":"기기 자동 잠금 유지",()=>{a.noSleep=!a.noSleep;Done();});
            Option(2,"시설 설명 다시 보기",()=>{guideOnly=true;guideIndex=0;Go(Page.Home);});
            Option(3,"사옥 전체 보기",()=>{focus=-1;world.ResetView();Go(Page.Home);});
            Option(4,"지금 저장",()=>{Save();Notify("이 기기에 저장했어요.");});
            Txt(view,"운영은 앱을 닫아도 이어져요. 한 번에 최대 30일까지 정산해요.",20,Theme.Muted,22,h-71,w-44,55,false,true);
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
            Btn(card,"취소",18,140,width/2-25,76,()=>Destroy(shade.gameObject));
            Btn(card,"확인",width/2+7,140,width/2-25,76,()=>{shade.gameObject.SetActive(false);Destroy(shade.gameObject);yes();},1);
        }
    }
}
