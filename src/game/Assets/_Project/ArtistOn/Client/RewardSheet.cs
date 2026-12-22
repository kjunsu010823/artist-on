using System;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        RectTransform rewardShield;
        readonly TickGains liveGains=new();
        bool rewardDetails, rewardPieces;
        bool RewardsOpen => a != null && a.rewards.pending;

        int RewardProgress(long now, bool returning, out bool settled)
        {
            // A process killed while focused reopens at Home. Keep the saved
            // portion and append only the ticks since the last save.
            if (returning && page != Page.Idle) a.EndFocus();
            int steps=a.Accrue(now,returning,out settled,liveGains);
            if(returning)world?.ClearGains();
            else if(steps>0 && !RewardsOpen && !review && (page==Page.Home || page==Page.Room || page==Page.Idle))
                world?.ShowGains(liveGains,Time.unscaledTime);
            return steps;
        }

        void RewardTransition(Page destination)
        {
            if (page == destination) return; // e.g. changing orientation
            if (destination == Page.Idle)
            {
                a.BeginFocus();
                Save();
            }
            else if (page == Page.Idle)
            {
                Progress(false);
                a.EndFocus();
                Save();
            }
        }

        bool DismissRewards()
        {
            if(RewardsOpen && (rewardDetails || rewardPieces)){DrawRewards();return true;}
            if (!a.AcknowledgeRewards()) return false;
            RemoveRewardSheet();
            touched = Time.unscaledTime;
            world.Interactive = CanExplore;
            RefreshAfterSettlement();
            Save();
            return true;
        }

        static string ReportTime(long ticks)
        {
            if (ticks == 0) return "첫 정산 전";
            long minutes = ticks / 2;
            string days = minutes >= 1440 ? (minutes / 1440) + "일 " : "";
            string hours = minutes % 1440 >= 60 ? (minutes / 60 % 24) + "시간 " : "";
            string mins = minutes % 60 > 0 ? (minutes % 60) + "분 " : "";
            return (days + hours + mins + (ticks % 2 == 1 ? "30초" : "")).TrimEnd() + " 정산";
        }

        void RemoveRewardSheet()
        {
            if(!rewardShield)return;
            rewardShield.gameObject.SetActive(false);
            if(Application.isPlaying)Destroy(rewardShield.gameObject);
            else DestroyImmediate(rewardShield.gameObject);
            rewardShield=null;
        }

        static string Received(double amount)=>amount.ToString("+#,0.##;-#,0.##;0");
        static string Won(long amount)=>amount.ToString("+#,0;-#,0;0")+"원";

        void DrawRewards(bool details=false,bool inventory=false)
        {
            if(!RewardsOpen || !view)return;
            var r=a.rewards;
            rewardDetails=details;
            rewardPieces=inventory;
            world.Interactive=false;
            world.ClearGains();
            if(EventSystem.current)EventSystem.current.SetSelectedGameObject(null);
            RemoveRewardSheet();
            rewardShield=Plate(safe,"Reward shield",0,0,w,h,Theme.Hex(0x060C18,.84f),0);
            rewardShield.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(w-40,1024), height=Mathf.Min(h-36,width<790?811:698);
            var card=Plate(rewardShield,"Reward sheet",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x151E30),26);
            float inner=width-48;
            var panel=Ui.Place(Ui.Node(card,"Results"),24,0,inner,height);
            Ui.Icon(panel,details?"briefcase":"music",28,Theme.AmberTop,0,23);
            Txt(panel,inventory?"획득 퍼즐 조각":details?"멤버별 정산":r.focus?"집중 모드 결과":"자리를 비운 동안",29,Theme.Ink,42,10,inner-314,54,true);
            Txt(panel,ReportTime(r.ticks),19,Theme.Muted,inner-266,10,266,54,true).alignment=TextAnchor.MiddleRight;
            if(inventory)RewardInventory(panel,inner,height-94,r);
            else if(details)RewardBreakdown(panel,inner,height-94,r);
            else RewardOverview(panel,inner,height-94,r);
            bool mail=r.mailedBlocks>0;
            bool full=!mail && r.ticks>0 && Puzzles.IsFull(a);
            bool shortcut=mail||full;
            float split=shortcut?(inner-28)*.30f:(inner-14)*.42f;
            Btn(panel,details||inventory?"요약으로":"자세히 보기",0,height-82,split,62,()=>DrawRewards(!details&&!inventory)).name="Toggle reward detail";
            float confirm=split+14;
            if(shortcut)
            {
                Btn(panel,mail?"우편함  "+r.mailedBlocks:"보관함 정리",confirm,height-82,split,62,()=>{
                    rewardDetails=rewardPieces=false;
                    if(!DismissRewards())return;
                    if(mail)Go(Page.Mail);
                    else{Go(Page.Home);StorageChoice();}
                },2);
                confirm+=split+14;
            }
            Btn(panel,shortcut?"확인":"확인   ·   자동 정산 완료",confirm,height-82,inner-confirm,62,()=>{
                rewardDetails=rewardPieces=false;DismissRewards();
            },1).name="Acknowledge rewards";
        }

        void RewardOverview(RectTransform panel,float width,float bottom,RewardLedger r)
        {
            bool narrow=width<760;
            float box=(width-20)/3;
            void Metric(int index,string title,string value,Color color)
            {
                var tile=Plate(panel,title,index*(box+10),75,box,102,Theme.Hex(0x233149),16);
                Txt(tile,title,19,Theme.Muted,14,7,box-28,34,true);
                Txt(tile,value,narrow?24:30,color,14,39,box-28,52,true);
            }
            Metric(0,"획득 경험치",Received(r.xp.Sum())+" EXP",Lilac);
            Metric(1,"총수익",Won(r.Gross),Theme.AmberTop);
            Metric(2,"잔액 변화",Won(r.Net),r.Net>=0?Mint:Theme.Coral);
            Txt(panel,"멤버 성장",22,Theme.Ink,1,185,width-1,40,true);
            float cardHeight=bottom-225-154;
            RewardArtists(panel,width,228,cardHeight,r,false);
            var pieces=r.pieces;
            float header=bottom-145;
            Txt(panel,"획득 퍼즐 조각",22,Theme.Ink,0,header,220,40,true);
            bool mixed=r.blocks.Any(n=>n<0)||r.blocks.Sum()!=pieces.Count;
            var tip=r.firstBlockId<0?"보유 수량 변화":pieces.Count>0?
                (mixed?"자동 조합 후  ·  ":"")+pieces.Count+"개  전체 보기  ›":r.ticks==0?"첫 정산은 30초 후예요.":"새로 보관한 조각이 없어요.";
            if(r.mailedBlocks>0)tip=$"보관함 {pieces.Count:N0}개  ·  우편 {r.mailedBlocks:N0}개";
            else if(r.ticks>0 && Puzzles.IsFull(a))tip=$"새 조각 {pieces.Count:N0}개  ·  보급 일시정지";
            Txt(panel,tip,19,pieces.Count>0||r.mailedBlocks>0?Mint:Theme.Muted,185,header,width-185,40,true).alignment=TextAnchor.MiddleRight;
            float slot=(width-30)/4;
            for(int i=0;i<4;i++)
            {
                int count=pieces.Count(b=>b.grade==i);
                var sample=pieces.FirstOrDefault(b=>b.grade==i);
                var tile=Plate(panel,"Block tier "+i,i*(slot+10),bottom-98,slot,92,Theme.Hex(0x1F2B41),13);
                var color=sample==null?Theme.Muted:Theme.AmberTop;
                float art=narrow?54:72;
                if(sample!=null)Puzzles.RewardPiece(tile,sample,9,46-art/2,art);
                else Ui.Icon(tile,"gift",30,Theme.Muted,art/2-6,31);
                float left=art+14;
                Txt(tile,new string('★',i+1),18,color,left,11,slot-left-5,30,true);
                string amount=r.firstBlockId>0?count.ToString("N0"):Received(r.blocks[i]);
                Txt(tile,amount+"개",23,count>0?Theme.Ink:Theme.Muted,left,42,slot-left-5,38,true);
            }
            if(pieces.Count>0)Ui.Touch(Ui.Place(Ui.Node(panel,"Inspect pieces"),0,header,width,139),()=>DrawRewards(false,true));
        }

        void RewardInventory(RectTransform panel,float width,float bottom,RewardLedger r)
        {
            int columns=width>=870?4:3;
            const int step=142;
            var blocks=r.pieces.OrderByDescending(b=>b.grade).ThenBy(b=>b.session).ToArray();
            int rows=(blocks.Length+columns-1)/columns;
            string delivery=$"보관함에 추가된 조각  ·  {blocks.Length}개";
            if(r.mailedBlocks>0)delivery+=$"    우편 보관 {r.mailedBlocks}개";
            Txt(panel,delivery,21,Mint,0,66,width,40,true);
            var grid=MemberScroll(null,panel,116,width,bottom-124,rows*step-10);
            float cell=(width-14-(columns-1)*10)/columns;
            for(int i=0;i<blocks.Length;i++)
            {
                var b=blocks[i];
                var tile=Plate(grid,"Award "+b.uid,(i%columns)*(cell+10),i/columns*step,cell,step-10,Theme.Hex(0x233149),14);
                Puzzles.RewardPiece(tile,b,6,22,86);
                Txt(tile,new string('★',b.grade+1),18,Theme.AmberTop,95,13,cell-103,30,true);
                Txt(tile,Agency.Sessions[b.session],22,Theme.Ink,95,46,cell-103,36,true);
                Txt(tile,Puzzles.PieceEffect(b),19,Mint,95,86,cell-103,30);
            }
        }

        void RewardArtists(RectTransform parent,float width,float y,float height,RewardLedger r,bool details)
        {
            int n=Mathf.Min(4,a.artists.Count);
            if(n==0)return;
            float gap=10, cardWidth=Mathf.Min((width-gap*(n-1))/n,266);
            float left=(width-cardWidth*n-gap*(n-1))/2;
            for(int i=0;i<n;i++)
            {
                var x=a.artists[i];
                int id=x.id;
                float art=height-(details?112:78);
                var frame=Plate(parent,"Reward artist "+id,left+i*(cardWidth+gap),y,cardWidth,height,Theme.Hex(0x233149),15);
                LoungePortrait(frame,x,3,3,cardWidth-6,art-3);
                int start=r.startLevel[id];
                string lv=start>0 && start<x.Level?$"{start}→{x.Level}":x.Level.ToString();
                string summary=cardWidth<180 && start>0 && start<x.Level?$"{x.name}  {lv}":$"{x.name}  Lv.{lv}";
                var line=Txt(frame,summary,20,Theme.Ink,4,art+3,cardWidth-8,33,true,true);
                line.resizeTextForBestFit=true;
                line.resizeTextMinSize=13;
                line.resizeTextMaxSize=20;
                Txt(frame,Received(r.xp[id])+" EXP",20,r.xp[id]>0?Lilac:Theme.Muted,4,art+36,cardWidth-8,33,true,true);
                if(!details)continue;
                long amount=r.workByArtist[id]+r.studioByArtist[id];
                string paid=cardWidth<190 && amount>=10000000?"+"+Cash(amount)+"원":Won(amount);
                Txt(frame,paid,21,amount>0?Theme.AmberTop:Theme.Muted,4,art+68,cardWidth-8,34,true,true);
            }
        }

        void RewardBreakdown(RectTransform panel,float width,float bottom,RewardLedger r)
        {
            float cardHeight=bottom-330;
            RewardArtists(panel,width,76,cardHeight,r,true);
            float y=76+cardHeight;
            bool legacy=r.workByArtist.Sum()+r.studioByArtist.Sum()!=r.Gross;
            string help=legacy?"이전 기록에 없는 개인별 수익은 합계에만 포함돼요.":r.studio>0?
                "개인 수익은 외주비와 참여자 수로 나눈 녹음 매출을 합한 금액이에요.":"개인 수익은 실제 외주로 받은 금액이에요.";
            Txt(panel,help,18,Theme.Muted,0,y+1,width,43);
            float col=(width-14)*.5f;
            void Line(int i,string title,long amount)
            {
                var line=Plate(panel,title,(i%2)*(col+14),y+47+i/2*42,col,39,Theme.Hex(0x1D283C),9);
                Txt(line,title,18,Theme.Muted,10,2,col*.49f-10,34);
                Txt(line,Won(amount),19,amount==0?Theme.Muted:amount<0||i==6?Theme.Coral:Mint,col*.49f,2,col*.51f-10,34,true).alignment=TextAnchor.MiddleRight;
            }
            Line(0,"외주 수익",r.work);
            Line(1,"녹음 "+r.recordings.ToString("N0")+"회",r.studio);
            Line(2,"연습비",-r.tuition);
            Line(3,"녹음 제작비",-r.production);
            Line(4,"급여 · 임대료 등",-r.fixedCosts);
            Line(5,"경매 반환금",r.refund);
            Line(6,"대출 이자 누적",r.interest);
            Line(7,"잔액 변화",r.Net);
            Txt(panel,string.IsNullOrEmpty(r.auction)?"이자는 대출 잔액에 더해져요.":r.auction,18,Theme.Muted,0,y+216,width,36);
        }
    }
}
