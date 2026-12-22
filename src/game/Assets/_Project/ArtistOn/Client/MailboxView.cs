using System;
using System.Collections.Generic;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Mail;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        const int MailPageSize=20;
        int mailPage;
        int shownMailStock,shownMailCapacity,shownMailPending;

        void RefreshMailboxStock()
        {
            var (stock,capacity)=Puzzles.Storage(a);
            if(stock==shownMailStock && capacity==shownMailCapacity && a.PendingPuzzleMail==shownMailPending)return;
            var scroll=view.GetComponentInChildren<ScrollRect>();
            float position=scroll?scroll.verticalNormalizedPosition:1f;
            Go(Page.Mail);
            Canvas.ForceUpdateCanvases();
            var refreshed=view.GetComponentInChildren<ScrollRect>();
            if(refreshed)refreshed.verticalNormalizedPosition=position;
        }

        RectTransform MailFrame(out float width)
        {
            Header("우편함");
            wallet.gameObject.SetActive(false);
            Btn(view,$"알림 {UnreadAlerts}",w-184,12,164,62,()=>Go(Page.Alerts),2);
            width=Mathf.Min(1120,w-40);
            var body=Ui.Place(Ui.Node(view,"Mailbox"),(w-width)/2,84,width,h-84);
            float tab=172;
            void Tab(string title,float x,bool selected,Action open)
            {
                if(!selected){Btn(body,title,x,10,tab,54,open);return;}
                var active=Plate(body,title,x,10,tab,54,Theme.Hex(0x21403E),12);
                Txt(active,title,22,Mint,0,0,tab,50,true,true);
                Plate(active,"Selected",12,50,tab-24,4,Mint,2);
            }
            Tab("게임 우편",0,!auctionInbox,()=>{auctionInbox=false;mailPage=0;Go(Page.Mail);});
            if(ConnectedMarket || auctionInbox)
                Tab("온라인 우편",tab+10,auctionInbox,()=>{mailPage=0;OpenAuctionMail();});
            if(auctionInbox)Btn(body,"새로고침",width-146,10,146,54,mailBusy?null:()=>FetchAuctionLetters());
            return body;
        }

        RectTransform MailList(RectTransform body,float width,int total,out int start,out int count)
        {
            int pages=Math.Max(1,(total+MailPageSize-1)/MailPageSize);
            mailPage=Mathf.Clamp(mailPage,0,pages-1);
            start=mailPage*MailPageSize;
            count=Mathf.Min(MailPageSize,total-start);
            Txt(body,$"우편 {total:N0}건",22,Theme.Ink,2,160,width-260,44,true);
            if(pages>1)
            {
                Btn(body,"‹",width-226,160,52,44,mailPage>0?()=>{mailPage--;Go(Page.Mail);}:null);
                Txt(body,$"{mailPage+1} / {pages}",19,Theme.Muted,width-169,160,110,44,true,true);
                Btn(body,"›",width-54,160,52,44,mailPage+1<pages?()=>{mailPage++;Go(Page.Mail);}:null);
            }
            float height=h-84-210-90;
            return MemberScroll(null,body,210,width,height,count*112);
        }

        void MailActions(RectTransform body,float width,Action claim,Action remove,int count=0)
        {
            float foot=h-84-74;
            float half=(width-12)*.5f;
            Btn(body,"읽은 우편 삭제",0,foot,half,60,remove);
            Btn(body,count>0?$"전체 수령  ·  {count:N0}개":"전체 수령",half+12,foot,half,60,claim,1).name="전체 수령";
        }

        void UpdateLocalMail(string message)
        {
            bool saved=TrySave();
            world.Refresh();
            Go(Page.Mail);
            Notify(saved?message:"저장에 실패했어요. 기기의 여유 공간을 확인해 주세요.");
        }

        void CollectPuzzleMail(int uid)
        {
            int count=a.ClaimPuzzleMail(uid);
            int left=a.PendingPuzzleMail;
            string message=count==0?"보관함에 빈칸을 만들어 주세요.":
                left==0?$"퍼즐 조각 {count}개 수령 완료":$"{count}개 수령 · {left:N0}개는 우편함에 보관 중";
            UpdateLocalMail(message);
        }

        void DrawLocalInbox()
        {
            var body=MailFrame(out float width);
            var (stock,capacity)=Puzzles.Storage(a);
            int pending=a.PendingPuzzleMail;
            shownMailStock=stock;shownMailCapacity=capacity;shownMailPending=pending;
            int free=Math.Max(0,capacity-stock);
            int read=a.openedLetters&LetterMask&~a.deletedLetters;
            var panel=Plate(body,"Storage summary",0,76,width,80,Theme.Surface);
            Txt(panel,$"수령 대기  {pending:N0}개",24,Theme.AmberTop,16,5,width*.52f-22,36,true);
            Txt(panel,$"보관함  {stock:N0}/{capacity:N0}칸  ·  "+(free>0?$"빈칸 {free}":"가득 참"),20,
                stock>=capacity?Theme.Coral:Theme.Muted,16,40,width*.52f-22,32,true);
            float right=width*.5f;
            Ui.Place(Ui.Bar(panel,Mathf.Clamp01(stock/(float)capacity),stock>=capacity?Theme.Coral:Mint),right,52,width-right-164,10);
            Btn(panel,"보관함 정리",width-148,10,136,59,StorageChoice,2);

            var notices=new List<(int mask,string title,string note,Action open)>();
            void Notice(int mask,string title,string note,Action open)
            {
                if((LetterMask&mask)!=0 && (a.deletedLetters&mask)==0)notices.Add((mask,title,note,open));
            }
            Notice(8,"전곡 수집 축하 편지","여섯 장을 다 모았어요. 오늘의 재생 목록을 골라 볼까요?",()=>Go(Page.Music));
            Notice(4,"녹음실에서 보낸 편지","해금한 음원을 음악 보관함에 넣어 두었어요.",()=>Go(Page.Music));
            Notice(2,"매니저의 첫 보고","외주는 제가 가져올게요. 퍼즐에 놓을 자리를 골라 주세요.",()=>Go(Page.PuzzleRoster));
            Notice(1,a.title+"에 오신 걸 환영해요","시설별 설명은 설정에서 다시 볼 수 있어요.",()=>Go(Page.Options));
            var pieces=a.puzzleMail.OrderBy(m=>m.claimed).ThenBy(m=>m.block.uid).ToArray();
            var list=MailList(body,width,pieces.Length+notices.Count,out int first,out int rows);
            float rowWidth=width-12;
            for(int i=0;i<rows;i++)
            {
                int index=first+i;
                if(index<pieces.Length)
                {
                    var mail=pieces[index];
                    var block=mail.block;
                    var tile=MailTile(list,i,rowWidth,mail.claimed);
                    var art=Plate(tile,"Puzzle attachment",10,12,86,80,Theme.Track,12);
                    Puzzles.RewardPiece(art,block,4,1,78);
                    Txt(tile,$"{new string('★',block.grade+1)}  {Agency.Sessions[block.session]} 퍼즐",22,Theme.Ink,108,6,rowWidth-270,34,true);
                    Txt(tile,$"{Puzzles.PieceEffect(block)}  ·  1개",20,Theme.AmberTop,108,38,rowWidth-270,30);
                    Txt(tile,"오프라인 외주 보상  ·  "+MailDate(mail.receivedAt),18,Theme.Muted,108,69,rowWidth-270,29);
                    Btn(tile,mail.claimed?"수령 완료":stock>=capacity?"빈칸 필요":"받기",rowWidth-144,24,132,58,
                        mail.claimed||stock>=capacity?null:()=>CollectPuzzleMail(block.uid),1);
                }
                else
                {
                    var notice=notices[index-pieces.Length];
                    bool opened=(a.openedLetters&notice.mask)!=0;
                    var tile=MailTile(list,i,rowWidth,opened);
                    Ui.Icon(tile,opened?"check":"info",34,opened?Theme.Muted:Mint,36,35);
                    Txt(tile,notice.title,22,Theme.Ink,100,8,rowWidth-260,40,true);
                    Txt(tile,notice.note,18,Theme.Muted,100,50,rowWidth-260,45);
                    Btn(tile,opened?"다시 보기":"읽기",rowWidth-144,24,132,58,()=>{
                        a.openedLetters|=notice.mask;
                        Save();
                        notice.open();
                    },2);
                }
            }
            if(rows==0)Txt(list,"받은 우편이 없어요.",24,Theme.Muted,0,28,width,80,false,true);
            MailActions(body,width,pending>0 && stock<capacity?()=>CollectPuzzleMail(0):null,
                read!=0||pieces.Any(m=>m.claimed)?()=>{
                    int removed=a.DeleteReadMail(LetterMask);
                    UpdateLocalMail($"읽은 우편 {removed}건 삭제");
                }:null,Math.Min(pending,free));
        }

        static string MailDate(long receivedAt)=>receivedAt>0?
            DateTimeOffset.FromUnixTimeSeconds(receivedAt).ToLocalTime().ToString("MM.dd HH:mm"):"";

        RectTransform MailTile(RectTransform list,int index,float width,bool read)
        {
            var tile=Plate(list,"Mail row",0,index*112,width,104,read?Theme.Surface:Theme.Hex(0x233149),15);
            if(!read)Plate(tile,"Unread",0,12,4,80,Mint,2);
            return tile;
        }

        void DrawAuctionInbox()
        {
            var body=MailFrame(out float width);
            var letters=auctionLetters?.mails??Array.Empty<MailApi.Letter>();
            int pending=letters.Count(m=>!m.claimed);
            var panel=Plate(body,"Online mail summary",0,76,width,80,Theme.Surface);
            Txt(panel,$"수령 대기  {pending:N0}건",24,Theme.AmberTop,16,6,width-32,36,true);
            Txt(panel,"경매 · 주간 보상 · 아이템",20,Theme.Muted,16,42,width-32,32);
            var list=MailList(body,width,letters.Length,out int first,out int rows);
            float rowWidth=width-12;
            for(int i=0;i<rows;i++)
            {
                var mail=letters[first+i];
                var tile=MailTile(list,i,rowWidth,mail.claimed);
                var art=Plate(tile,"Online attachment",10,12,86,80,Theme.Track,12);
                string resource=mail.type=="AUCTION_WON"?(mail.title.EndsWith("반박",StringComparison.Ordinal)?"banbak":
                    mail.title.EndsWith("강다온",StringComparison.Ordinal)?"daon":null):null;
                if(resource!=null)
                {
                    var avatar=Ui.Fill(Ui.Node(art,"Artist portrait")).gameObject.AddComponent<Picture>();
                    avatar.Texture=Resources.Load<Texture2D>("Portraits/"+resource);
                    avatar.FocusY=.78f;
                    avatar.Radius=9;
                    avatar.raycastTarget=false;
                }
                else if(mail.itemQty>0 && mail.itemName=="바이닐")
                    Ui.Place(Ui.Record(art,56,Theme.Amber),15,12,56,56);
                else Ui.Icon(art,mail.itemQty>0?"gift":mail.type=="AUCTION_WON"?"gavel":"coin",40,Theme.AmberTop,23,20);
                Txt(tile,mail.title,22,Theme.Ink,108,6,rowWidth-270,34,true);
                var attachments=new List<string>();
                if(mail.currencyAmount>0)attachments.Add($"{mail.currencyAmount:N0}원");
                if(mail.itemQty>0)attachments.Add($"{mail.itemName} ×{mail.itemQty:N0}");
                if(mail.type=="AUCTION_WON")attachments.Add("아티스트 영입");
                Txt(tile,string.Join("  ·  ",attachments),20,Theme.AmberTop,108,38,rowWidth-270,30);
                string deadline=mail.remainingSeconds<0?"기한 없음":mail.expiresAt+"까지";
                Txt(tile,mail.createdAt+"  ·  "+deadline,18,Theme.Muted,108,69,rowWidth-270,29);
                Btn(tile,mail.claimed?"수령 완료":"받기",rowWidth-144,24,132,58,
                    mail.claimed||mailBusy?null:()=>FetchAuctionLetters(mail.mailId),1);
            }
            if(rows==0)Txt(list,auctionMailError??(auctionLetters==null?"온라인 우편 확인 중":"받은 우편이 없어요."),
                24,Theme.Muted,0,28,width,80,false,true);
            MailActions(body,width,pending>0&&!mailBusy?()=>FetchAuctionLetters(all:true):null,
                letters.Any(m=>m.claimed)&&!mailBusy?()=>FetchAuctionLetters(remove:true):null);
            if(auctionMailError!=null && rows>0)Notify(auctionMailError);
        }
    }
}
