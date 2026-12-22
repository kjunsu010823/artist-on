using System;
using System.Linq;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Mail;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        public int openedLetters,seenAlerts;
        public string seenSettlement;
    }

    public sealed partial class ArtistOnApp
    {
        int LetterMask=>1 | (a.Automated?2:0) | (a.music.Count>0?4:0) | (a.music.Count==6?8:0);
        int AlertMask=>(a.artists.Count==4?1:0) | (a.artists.Any(x=>x.rest>0)?2:0)
            | (a.rank<3 && a.artists.Any(x=>x.Rank>a.rank)?4:0)
            | (Puzzles.IsFull(a)?32:a.puzzle.blocks.Any(b=>b.owner<0)?8:0)
            | (a.artists.Any(x=>x.job==0 && x.rest==0)?16:0);
        static int CountBits(int n)
        {
            int total=0;
            for(;n>0;n>>=1)total+=n&1;
            return total;
        }
        int UnreadLetters=>CountBits(LetterMask&~a.openedLetters);
        int UnreadAlerts=>(a.NextShow!=null?1:0)+(a.HasMoment?1:0)+CountBits(AlertMask&~a.seenAlerts)+
            (!string.IsNullOrEmpty(a.settlement)&&a.settlement!=a.seenSettlement?1:0);

        bool auctionInbox, mailBusy;
        MailApi.Board auctionLetters;
        string auctionMailError;

        void OpenAuctionMail()
        {
            auctionInbox=true;
            auctionLetters=null;
            auctionMailError=null;
            Go(Page.Mail);
            if(!rehearsal && ConnectedMarket)FetchAuctionLetters();
        }

        void FetchAuctionLetters(long claim=0)
        {
            if(mailBusy || !ConnectedMarket)return;
            mailBusy=true;
            auctionMailError=null;
            int version=GameSession.Version;
            Action<MailApi.Board> done=reply=>{
                mailBusy=false;
                if(GameSession.Version!=version)return;
                auctionLetters=reply;
                if(page==Page.Mail && auctionInbox)Go(Page.Mail);
            };
            Action<ApiError> fail=error=>{
                mailBusy=false;
                auctionMailError=error?.message??"우편함을 다시 확인해 주세요.";
                if(page==Page.Mail && auctionInbox)Go(Page.Mail);
            };
            StartCoroutine(claim==0?MailApi.Get(done,fail):MailApi.Claim(claim,done,fail));
        }

        void DrawAuctionInbox()
        {
            Header("경매 우편함");
            Btn(view,"일반 우편",20,88,160,56,()=>{auctionInbox=false;Go(Page.Mail);});
            Btn(view,"새로고침",w-170,88,150,56,mailBusy?null:()=>FetchAuctionLetters());
            if(auctionLetters?.mails==null)
            {
                Txt(view,auctionMailError??"경매 우편 확인 중",24,Theme.Muted,20,h/2-40,w-40,80,false,true);
                return;
            }
            var letters=auctionLetters.mails.Where(m=>m.type=="AUCTION_WON" || m.type=="AUCTION_REFUND").ToArray();
            if(letters.Length==0)Txt(view,"받을 경매 우편이 없어요.",24,Theme.Muted,20,h/2-40,w-40,80,false,true);
            float width=Mathf.Min(900,w-40);
            float left=(w-width)/2;
            const float row=104;
            var holder=Ui.Place(Ui.Node(view,"Auction mail list"),left,160,width,h-180);
            var content=MemberScroll(null,holder,0,width,h-180,Mathf.Max(h-180,letters.Length*row));
            for(int i=0;i<letters.Length;i++)
            {
                var mail=letters[i];
                var tile=Plate(content,"Auction mail",0,i*row,width-10,row-8,Theme.Surface);
                string resource=mail.title.EndsWith("반박",StringComparison.Ordinal)?"banbak":
                    mail.title.EndsWith("강다온",StringComparison.Ordinal)?"daon":null;
                if(resource!=null) {
                    var avatar=Ui.Place(Ui.Node(tile,"Artist portrait"),8,8,80,80).gameObject.AddComponent<Picture>();
                    avatar.Texture=Resources.Load<Texture2D>("Portraits/"+resource);
                    avatar.FocusY=.78f;
                    avatar.Radius=9;
                    avatar.raycastTarget=false;
                }
                else Ui.Icon(tile,"gavel",36,AuctionGold,28,29);
                Txt(tile,mail.title,22,AuctionGold,100,10,width-264,34,true);
                string value=mail.type=="AUCTION_WON"?"아티스트 영입 · 기한 없음":$"{mail.currencyAmount:N0}원 반환";
                Txt(tile,value,18,Theme.Muted,100,48,width-264,34);
                Btn(tile,mail.claimed?"수령 완료":"받기",width-146,15,126,66,
                    mail.claimed || mailBusy?null:()=>FetchAuctionLetters(mail.mailId),1);
            }
            if(auctionMailError!=null)Notify(auctionMailError);
        }

        void Inbox(bool alerts)
        {
            if(!alerts && auctionInbox){DrawAuctionInbox();return;}
            Header(alerts?"알림":"우편함");
            wallet.gameObject.SetActive(false);
            if(alerts)
                Btn(view,"우편함",w-184,12,164,62,()=>Go(Page.Mail),2);
            else
            {
                Btn(view,$"알림 {UnreadAlerts}",w-184,12,164,62,()=>Go(Page.Alerts),2);
                if(ConnectedMarket)
                    Btn(view,"경매 우편",w-356,12,164,62,OpenAuctionMail,2);
            }
            var rows=new List<(string title,string note,Action open)>();
            var old=alerts?a.seenAlerts:a.openedLetters;
            int current=alerts?AlertMask:LetterMask;
            void Item(int mask,string title,string msg,Action click)
            {
                if((current&mask)!=0)rows.Add((((old&mask)==0?"●  ":"")+title,msg,click));
            }
            if(alerts)
            {
                if(a.HasMoment)rows.Add(("●  "+a.MomentLead.name+"의 이야기",MomentTitles[a.MomentLead.id],()=>Go(Page.Moment)));
                if(a.NextShow!=null)rows.Add(("●  공연 초대  ·  "+a.invitations.Count+"건",a.NextShow.PairName+"   /   "+AlbumPlayer.TitleOf(a.NextShow.track),BeginShow));
                if(!string.IsNullOrEmpty(a.settlement))rows.Add(("경매 종료",a.settlement,()=>Go(Page.Auction)));
                Item(4,"기획사 승급","상위 랭크 멤버가 있어요. 승급 조건을 확인하세요.",()=>Go(Page.Profile));
                Item(32,"퍼즐 보관함이 가득 찼어요","블록을 배치하거나 조합해 빈칸을 만드세요.",StorageChoice);
                Item(8,"외주 도착","공용 보관함에 블록 "+a.puzzle.blocks.Count(b=>b.owner<0)+"개가 있어요.",()=>Go(Page.PuzzleRoster));
                Item(2,"회복 중",string.Join(", ",a.artists.Where(x=>x.rest>0).Select(x=>x.name))+" · 휴게실을 확인하세요.",()=>OpenRoom(4));
                Item(16,"배정 대기","사옥에서 멤버를 누르면 업무를 정할 수 있어요.",()=>{focus=0;Go(Page.Home);});
                Item(1,"네 명이 모였어요","녹음실에서 네 파트를 채워 새 음원 해금에 도전해 보세요.",()=>Go(Page.Studio));
                a.seenAlerts=current;
                a.seenSettlement=a.settlement;
            }
            else
            {
                Item(8,"전곡 수집 축하 편지","여섯 장을 다 모았어요. 오늘의 재생 목록을 골라 볼까요?",()=>Go(Page.Music));
                Item(4,"녹음실에서 보낸 편지","해금한 음원을 음악 보관함에 넣어 두었어요.",()=>Go(Page.Music));
                Item(2,"매니저의 첫 보고","외주는 제가 가져올게요. 퍼즐에 놓을 자리를 골라 주세요.",()=>Go(Page.PuzzleRoster));
                Item(1,a.title+"에 오신 걸 환영해요","시설별 설명은 설정에서 다시 볼 수 있어요.",()=>Go(Page.Options));
                a.openedLetters=current;
            }
            Save();
            if(rows.Count==0)Txt(view,"새 소식이 없어요.",24,Theme.Muted,24,h/2-40,w-48,80,false,true);
            float gap=Math.Min(136,(h-118)/Math.Max(1,rows.Count));
            for(int i=0;i<rows.Count;i++)
            {
                var row=rows[i];
                var b=Btn(view,"",22,96+i*gap,w-44,gap-9,row.open);
                if(alerts && i==0 && a.HasMoment)b.name="멤버 이야기";
                if(alerts && a.NextShow!=null && i==(a.HasMoment?1:0))b.name="예약 공연";
                if(row.open==(Action)StorageChoice)b.name="Storage alert";
                Txt(b.transform,row.title,22,Mint,21,4,w-142,(gap-12)/2,true);
                Txt(b.transform,row.note,20,Theme.Ink,21,(gap-12)/2,w-142,(gap-12)/2);
                Txt(b.transform,"›",34,Theme.Muted,w-104,0,51,gap-9,false,true);
            }
        }

        void Profile()
        {
            Header("기획사 프로필");
            float width=Math.Min(900,w-44),left=(w-width)/2;
            float space=Math.Min(86,(h-720)/3);
            float head=154+space/2;
            var tile=Plate(view,"Profile",left,102,width,head,Theme.Surface);
            Portraits.Draw(Ui.Place(Ui.Node(tile,"Founder"),12,8,136,head-16),a.artists[0].name);
            Txt(tile,a.title,30,Theme.Ink,164,head/2-64,width-304,46,true);
            Btn(tile,"설정",width-122,16,102,60,()=>Go(Page.Options));
            Txt(tile,$"{Grades[a.rank]} 랭크    ·    Lv.{a.rank+1}    ·    멤버 {a.artists.Count}명",21,Mint,164,head/2-16,width-300,38,true);
            string stats=a.encoreCount>0?$"팬 {a.fans:N0}명   ·   공연 {a.encoreCount:N0}회":"대표 멤버  "+a.artists[0].name;
            Txt(tile,stats+"   ·   앨범 "+a.music.Count+" / 6",20,Theme.Muted,164,head/2+24,width-184,36);

            float y=102+head+18;
            if(a.rank==3)
            {
                Txt(view,"최고 랭크 달성",26,Mint,left+4,y,width-8,56,true);
                Txt(view,"모든 기획사 등급을 해금했어요.",21,Theme.Muted,left+4,y+58,width-8,40);
                y+=122;
            }
            else
            {
                var panel=Plate(view,"Promotion",left,y,width,228+space,Theme.Surface);
                int peak=a.artists.Max(x=>x.Score),goal=Milestones[a.rank+1];
                int facilities=a.rooms.Count(v=>v>=1);
                bool score=a.artists.Any(x=>x.Rank>a.rank);
                bool funds=a.money>=a.Permit;
                bool ready=score && a.Automated && facilities==a.rooms.Length && (a.rank==0 || a.artists.Count>=4) && funds && !a.Touring;
                Txt(panel,Grades[a.rank+1]+" 랭크 승급",25,Theme.Ink,22,12,width-326,45,true);
                string fee="승급비 "+Cash(a.Permit)+"원"+(funds?"":"  ·  잔액 부족");
                Txt(panel,fee,21,funds?Theme.Muted:Theme.Amber,width-304,12,282,45,true).alignment=TextAnchor.MiddleRight;
                float row=65+space/3;
                Txt(panel,"멤버 최고 종합 점수",21,Theme.Ink,22,row,width-326,38);
                Txt(panel,$"{peak:N0} / {goal:N0}점",22,score?Mint:Theme.Ink,width-304,row,282,38,true).alignment=TextAnchor.MiddleRight;
                Ui.Place(Ui.Bar(panel,Mathf.Clamp01(peak/(float)goal),Mint),22,row+48,width-44,10);
                string hint=score?"멤버 랭크 조건을 충족했어요.":$"{a.artists.First(x=>x.Score==peak).name}의 {Grades[a.rank+1]} 랭크까지 {goal-peak:N0}점 남았어요.";
                Txt(panel,hint,19,score?Mint:Theme.Amber,22,row+64,width-44,38);
                float cell=(width-44)/(a.rank==0?2:3);
                void Check(int i,string label,bool met)
                {
                    float x=22+i*cell,top=175+space;
                    Ui.Icon(panel,met?"check":"info",24,met?Mint:Theme.Amber,x,top+6);
                    Txt(panel,label,20,met?Theme.Ink:Theme.Amber,x+32,top,cell-36,36,true);
                }
                Check(0,a.Automated?"매니저 채용":"매니저 필요",a.Automated);
                Check(1,$"시설  {facilities} / {a.rooms.Length}",facilities==a.rooms.Length);
                if(a.rank>0)Check(2,$"멤버  {a.artists.Count} / 4",a.artists.Count>=4);
                y+=244+space;
                Btn(view,ready?"기획사 승급   ·   "+Cash(a.Permit)+"원":"승급 조건 미달",left,y,width,72,ready?()=>{
                    string reason=a.Promote();if(reason!=""){Notify(reason);return;}
                    Done("기획사 "+Grades[a.rank]+" 달성   ·   빈방 2개 증축",Page.Home);
                }:null,1);
                y+=86;
            }
            float third=(width-24)/3;
            Btn(view,"재무 장부  ›",left,y,third,70,()=>Go(Page.Money));
            Btn(view,"건설 모드  ›",left+third+12,y,third,70,()=>Construction());
            Btn(view,"주간 트렌드",left+2*(third+12),y,third,70,()=>OpenWeekly(Page.Profile),2);
        }
    }
}
