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
        static readonly string[] Use={"영입과 관리직을 담당해요.","퍼즐에 배치한 블록으로 수익을 얻어요.","30초마다 선택한 세션을 연습해요.","4인 앨범을 제작하고 정기 수익을 얻어요.","체력을 회복하고 원래 업무로 복귀해요."};
        static readonly int[] BuildOrder={0,2,1,4,3};
        int NextRoom()=>Array.Find(BuildOrder,r=>a.rooms[r]==0);
        int CurrentRoom()=>a.rooms.All(x=>x>0)?-1:NextRoom();
        void Home()
        {
            float top=88,bar=100,menu=Wide?335:Math.Min(400,h*.39f);
            float sw=Wide?w-menu-12:w,sh=h-top-bar-(Wide?0:menu);
            if(focus>=0 && a.rooms[focus]==0)focus=-1;
            Ui.Place(scene,0,top,sw,sh);
            world.Focus(focus,false);world.Refresh();
            Txt(view,a.title+"   "+Grades[a.rank],26,Theme.Ink,22,10,w-509,66,true);
            wallet=Txt(view,Cash(a.money)+" 원",24,Theme.Amber,w-496,12,206,60,true,true);
            Btn(view,"집중 모드",w-280,12,148,60,()=>Go(Page.Idle),2);
            Btn(view,"설정",w-120,12,100,60,()=>Go(Page.Options));
            Btn(view,focus<0?"사옥 전체":"‹  "+Rooms[focus]+"  Lv."+a.rooms[focus],16,top+14,194,53,()=>{
                do{focus=focus<0?4:focus-1;}while(focus>=0&&a.rooms[focus]==0);
                Go(Page.Home);
            },3);
            Btn(view,"방 보기  ›",sw-150,top+14,134,53,()=>{
                do{focus=focus==4?-1:focus+1;}while(focus>=0&&a.rooms[focus]==0);
                Go(Page.Home);
            });
            var side=Ui.Place(Ui.Node(view,"Operations"),Wide?sw+10:10,Wide?top:top+sh,Wide?menu-10:w-20,Wide?sh:menu);
            float mw=side.rect.width,mh=side.rect.height;
            int room=CurrentRoom();
            bool guiding=a.guided && (room>=0||!a.Automated);
            float card=Wide?Math.Min(166,mh*.31f):Math.Min(133,mh*.39f);
            var task=Plate(side,"Next",5,7,mw-10,card-8,Theme.Hex(0x253333));
            string goal;
            Action go;
            if(guiding)
            {
                goal=room==-1?"매니저와 자동 운영 시작":Rooms[room]+" 열기  ·  무료";
                go=()=>ContinueTour(room);
                Txt(task,room<0?"마지막 단계   /   기획실":$"시설  {a.rooms.Count(x=>x>0)+1} / 5   ·   {Rooms[room]}",21,Mint,14,2,mw-38,card*.27f,true);
                Txt(task,room<0?"휴식이 끝나면 업무를 이어가요.":Use[room],19,Theme.Ink,14,card*.25f,mw-38,card*.27f);
            }
            else
            {
                goal=room>=0?"시설 열기":a.artists.Count<4?"새 멤버 만나기":"정식 앨범 제작";
                go=()=>Go(room>=0?Page.Build:a.artists.Count<4?Page.Scout:Page.Studio);
                Txt(task,"ALBUM   "+a.music.Count+" / 6      멤버   "+a.artists.Count+" / 4",21,Mint,14,1,mw-38,card*.27f,true);
                long income=a.artists.Where(x=>x.Room==1).Sum(x=>a.Work(x));
                Txt(task,"외주  +"+Cash(income)+" / 분   ·   "+(a.Automated?"자동 운영":"수동 운영"),18,Theme.Ink,14,card*.25f,mw-38,card*.27f);
            }
            Btn(task,goal,10,card*.53f,mw-30,card*.47f-17,go,1);
            string[] tags={"아티스트","외주 퍼즐","기획실","시설 관리","앨범 제작","음악 보관함","영입 · 경매","재무"};
            Page[] pages={Page.People,Page.Puzzle,Page.Office,Page.Build,Page.Studio,Page.Music,Page.Scout,Page.Money};
            int cols=Wide?2:4;
            float cell=mw/cols,line=(mh-card-6)/(8/cols);
            for(int i=0;i<8;i++)
            {
                var p=pages[i];
                Btn(side,tags[i],i%cols*cell+5,card+6+i/cols*line,cell-10,line-10,()=>{
                    if(p==Page.Studio&&a.rooms[3]==0){Go(Page.Build);Notify("녹음실을 먼저 열어 주세요.");return;}
                    if(p==Page.Puzzle&&a.rooms[1]==0){Go(Page.Build);Notify("작업실을 먼저 열어 주세요.");return;}
                    Go(p);
                },i==1||i==5?3:0);
            }
            player.Bar(Ui.Place(Ui.Node(view,"Player"),0,h-bar,w,bar),false,()=>Go(Page.Music));
        }
        void ContinueTour(int room)
        {
            var x=a.artists[0];
            if(room>=0)
            {
                string r=a.ImproveRoom(room);
                if(r!=""){Notify(r);return;}
                focus=room;
                if(room==2)a.Assign(x,2);
                if(room==1)a.Assign(x,1);
                if(room==4&&x.energy<120)a.Assign(x,4);
                Done(Use[room]);
            }
            else
            {
                if(!a.Automated)a.Hire(0);
                a.guided=false;a.lesson=6;focus=-1;
                a.Assign(x,1);
                Done("시설 안내 완료  ·  첫 멤버에게 외주 수익을 맡겼어요.");
            }
        }
        void Idle()
        {
            Ui.Place(scene,0,0,w,h-100);
            int initial=focus>=0?focus:a.artists[0].Room;
            next=Array.IndexOf(a.artists.Select(x=>x.Room).Distinct().ToArray(),initial);
            nextScene=Time.unscaledTime+45;
            world.Focus(initial,true);
            var clock=Plate(view,"Focus time",24,22,208,96,Theme.Hex(0x141B2C,.75f),22);
            clockLabel=Txt(clock,DateTime.Now.ToString("HH:mm"),41,Theme.Ink,0,2,208,61,true,true);
            Txt(clock,"F O C U S    /    L O F I",15,Mint,6,57,196,30,true,true);
            Btn(view,"사옥으로  ›",w-189,29,165,64,()=>Go(Page.Home));
            player.Bar(Ui.Place(Ui.Node(view,"Focus dock"),0,h-100,w,100),true,()=>Go(Page.Music));
        }
        void Facilities()
        {
            Header("시설 관리   /   "+Grades[a.rank]);
            float height=Math.Min((h-204)/5,152);
            for(int i=0;i<5;i++)
            {
                int r=BuildOrder[i],lv=a.rooms[r];
                var tile=Plate(view,Rooms[r],22,94+i*height,w-44,height-8,Theme.Surface);
                Btn(tile,Rooms[r]+(lv>0?"  "+lv:""),10,9,151,height-26,lv==0?null:()=>{focus=r;Go(Page.Home);},2);
                string effect=r==4?"완전 회복   "+(lv==3?15:lv==2?20:30)+"분":r==3?"자동 녹음   "+a.Cycle/2d+"분":r==0?"보관함   "+(20+20*a.rank+10*(lv-1))+"칸":(r==2?"연습 경험치":"외주 수익")+"   +"+(lv-1)*10+"%";
                Txt(tile,lv==0?Use[r]:effect,21,Theme.Ink,179,0,w-442,height-8);
                Btn(tile,lv==0?"무료 증축":lv>=3?"최고 레벨":Cash(a.RoomCost(r))+"  개선",w-256,9,200,height-26,lv==3?null:()=>{
                    string reason=a.ImproveRoom(r);if(reason!=""){Notify(reason);return;}
                    focus=r;Done(Rooms[r]+" Lv."+a.rooms[r]+" 완성");
                },1);
            }
            float bottom=100+5*height;
            Btn(view,a.rank>=3?"S 기획사":$"기획사 {Grades[a.rank+1]} 승급   ·   {Cash(a.Permit)}원",22,bottom,w-44,74,a.rank>=3?null:()=>{
                string reason=a.Promote();if(reason!=""){Notify(reason);return;}Done("기획사 "+Grades[a.rank]+" 달성");
            },3);
        }
        void Office()
        {
            Header("기획실   /   관리직");
            float height=Math.Min((h-208)/4,172);
            for(int i=0;i<4;i++)
            {
                int k=i,grade=a.staff[i];
                var tile=Plate(view,Staff[i],22,94+i*height,w-44,height-10,Theme.Surface);
                Txt(tile,Staff[i]+"   "+(grade<0?"미채용":Grades[grade].ToString())+"     특성  ?",25,Theme.Ink,22,5,w-325,height*.43f,true);
                Txt(tile,Role[i]+(i==0&&a.Automated?"   ·   ON":""),20,Mint,22,height*.43f,w-325,height*.39f);
                long price=i==0&&grade<0?0:StaffCost(grade);
                Btn(tile,grade==3?"최고 랭크":(grade<0?"채용  ":"승급  ")+(price==0?"무료":Cash(price)),w-283,14,222,height-38,grade==3?null:()=>{
                    string error=a.Hire(k);if(error!=""){Notify(error);return;}Done(Staff[k]+"   "+Grades[a.staff[k]]);
                },grade<0?1:2);
            }
            Btn(view,"아티스트 영입",22,100+4*height,w/2-29,73,()=>Go(Page.Scout),1);
            Btn(view,"시설 개선",w/2+7,100+4*height,w/2-29,73,()=>Go(Page.Build));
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
            string[] rows={"홈에서 집중 모드로 전환","집중 모드 화면 켜 두기","시설 안내","사옥 처음부터 둘러보기","기기 저장"};
            for(int i=0;i<5;i++)Txt(view,rows[i],24,Theme.Ink,30,105+i*gap,w-365,gap,true);
            void Option(int slot,string label,Action action)=>Btn(view,label,w-324,108+slot*gap,300,gap-12,action,2);
            Option(0,a.idleDelay==0?"사용 안 함":a.idleDelay+"초 후",()=>{a.idleDelay=a.idleDelay switch{90=>180,180=>0,0=>30,_=>90};Done();});
            Option(1,a.noSleep?"켜짐":"기기 자동 잠금 유지",()=>{a.noSleep=!a.noSleep;Done();});
            Option(2,a.guided?"안내 건너뛰기":"안내 다시 켜기",()=>{a.guided=!a.guided;Done("",Page.Home);});
            Option(3,"사옥 전체 보기",()=>{focus=-1;Go(Page.Home);});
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
