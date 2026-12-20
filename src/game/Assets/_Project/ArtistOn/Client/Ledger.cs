using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool ledgerHistory;
        Text ledgerTimer;

        void Money()
        {
            Header("재무 장부");
            ledgerTimer=null;
            var r=a.Income();
            bool split=w>=1260;
            bool stack=!split && h>=1130;
            bool tabs=!split && !stack;
            const float gap=14, start=100, tabHeight=62;
            float width=Math.Min(w-44,split?1320:912),left=(w-width)/2;
            float bannerHeight=stack?142:114;
            var banner=Plate(view,"Minute balance",left,start,width,bannerHeight,Night);
            float half=width/2, mid=bannerHeight/2;
            Txt(banner,"분당 예상 순수익",21,Theme.Ink,24,mid-44,half-42,36,true);
            var total=Txt(banner,SignedRate(r.Net)+"/분",34,RateColor(r.Net),24,mid-7,half-42,54,true);
            total.name="Ledger net";
            Plate(banner,"Divider",half,18,1,bannerHeight-36,Theme.LineStrong,0);
            RunwayLine(banner,half+22,12,half-34,bannerHeight-24);

            float y=start+bannerHeight+gap;
            float top=y+(tabs?tabHeight+gap:0);
            float columnWidth=split?(width-gap)/2:width;
            float available=h-top-16;
            float height=Math.Min(620,stack?(available-gap)/2:available);
            var rates=Plate(view,"Rate breakdown",left,top,columnWidth,height,Theme.Surface);
            var history=Plate(view,"Ledger",split?left+columnWidth+gap:left,stack?top+height+gap:top,columnWidth,height,Theme.Surface);
            float step=(height-28)/10;
            float Y(float offset)=>14+offset*step;
            void Divider(RectTransform p,float row)=>Plate(p,"Divider",20,Y(row),columnWidth-40,1,Theme.Line,0);
            void Row(RectTransform p,string title,string value,float row,float lines,Color color,string icon=null)
            {
                float lineHeight=step*lines;
                if(icon!=null)Ui.Icon(p,icon,26,Theme.Muted,20,Y(row)+(lineHeight-26)/2);
                float x=icon==null?22:58;
                Txt(p,title,21,Theme.Ink,x,Y(row),columnWidth/2-x,lineHeight,true);
                Txt(p,value,23,color,columnWidth/2,Y(row),columnWidth/2-22,lineHeight,true).alignment=TextAnchor.MiddleRight;
            }

            Txt(rates,"시설별 손익",24,Theme.Ink,22,Y(0),columnWidth-200,step,true);
            Txt(rates,"1분 기준",19,Theme.Muted,columnWidth-158,Y(0),136,step,true).alignment=TextAnchor.MiddleRight;
            Divider(rates,1.12f);
            Row(rates,"작업실 외주",SignedRate(r.work),1.25f,1.2f,RateColor(r.work),"briefcase");
            Row(rates,"연습실 연습비",SignedRate(-r.tuition),2.5f,1.2f,RateColor(-r.tuition),"music");
            Row(rates,"녹음실 평균",SignedRate(r.Studio),3.75f,1.2f,RateColor(r.Studio),"mic");
            if(r.members>0)
            {
                ledgerTimer=Txt(rates,"",19,Theme.Ink,58,Y(5),190,.9f*step);
                ledgerTimer.name="Ledger timer";
                UpdateLedgerTimer();
                Txt(rates,$"순수익 {SignedRate(r.recording)}",19,Theme.Ink,248,Y(5),columnWidth-270,.9f*step,true)
                    .alignment=TextAnchor.MiddleRight;
                bool shortfall=a.money<r.fee;
                string amounts=$"입금 {r.recording+r.fee:N0}원  ·  제작비 {r.fee:N0}원";
                Txt(rates,amounts+(shortfall?"  ·  현재 잔액 부족":""),19,shortfall?Theme.AmberTop:Theme.Muted,
                    58,Y(5.9f),columnWidth-80,.9f*step);
            }
            else
            {
                Txt(rates,"진행 중인 정기 녹음이 없어요.",20,Theme.Muted,58,Y(5),columnWidth-80,1.65f*step);
            }
            Divider(rates,7);
            Row(rates,"고정비",SignedRate(-r.Fixed),7.12f,1.15f,RateColor(-r.Fixed),"home");
            string fixedItems=$"급여 {Cash(r.salaries)}원  ·  임대료 {Cash(r.rent)}원  ·  유지비 {Cash(r.upkeep)}원";
            Txt(rates,fixedItems,19,Theme.Muted,58,Y(8.3f),columnWidth-80,.84f*step);
            string daily="하루 합계 "+Cash(r.salaries+r.rent+r.upkeep)+"원";
            if(r.Fixed<=0)daily="매니저와 네 시설이 모두 있어야 고정비가 나가요.";
            else if(a.PayrollSupported)daily+=$"  ·  급여 지원 하루 9만원  ·  {(a.founderPayTicks+1)/2:N0}분 남음";
            Txt(rates,daily,19,Theme.Muted,58,Y(9.14f),columnWidth-80,.86f*step);

            long net=a.earned-a.spent;
            Row(history,"누적 수지",(net>0?"+":"")+Cash(net)+"원",0,1.05f,RateColor(net));
            Divider(history,1.12f);
            Row(history,"누적 수입",Cash(a.earned)+"원",1.25f,1.05f,Theme.Ink);
            Row(history,"누적 지출",Cash(a.spent)+"원",2.3f,1.05f,Theme.Ink);
            Txt(history,$"정기 녹음 {a.contracts:N0}회   ·   정식 발매 {a.published:N0}회",19,Theme.Muted,22,Y(3.4f),columnWidth-44,.86f*step);
            Txt(history,"초기 지원금과 대출·상환 금액은 누적 수지에서 제외해요.",19,Theme.Muted,22,Y(4.26f),columnWidth-44,.86f*step);
            Divider(history,5.32f);
            bool owing=a.debt>0;
            Row(history,"남은 대출금",Cash(a.debt)+"원",5.45f,1,Theme.Ink);
            Row(history,"대출 가능액",Cash(owing?0:a.LoanLimit)+"원",6.45f,1,Theme.Ink);
            Txt(history,"매일 남은 원금의 2%가 대출 잔액에 더해져요.",19,Theme.Muted,22,Y(7.45f),columnWidth-44,.82f*step);
            float bh=Math.Min(78,step*1.62f);
            Btn(history,owing?"보유액 안에서 상환":"대출 받기",22,height-14-bh,columnWidth-44,bh,()=>{
                if(!owing)Confirm("하루 이자 2%  ·  "+Cash(a.LoanLimit)+"원을 빌릴까요?",()=>{a.Loan();Done("대출금을 받았어요.");});
                else{long pay=a.Repay();Done(Cash(pay)+"원 상환했어요.");}
            },2);

            if(!tabs)return;
            float tabWidth=(width-gap)/2;
            Button operating=null,totals=null;
            void Select(bool showHistory)
            {
                ledgerHistory=showHistory;
                rates.gameObject.SetActive(!showHistory);
                history.gameObject.SetActive(showHistory);
                SetOption(operating,"분당 손익",!showHistory,true);
                SetOption(totals,"누적 · 대출",showHistory,true);
            }
            operating=Btn(view,"분당 손익",left,y,tabWidth,tabHeight,()=>Select(false));
            totals=Btn(view,"누적 · 대출",left+tabWidth+gap,y,tabWidth,tabHeight,()=>Select(true));
            Select(ledgerHistory);
        }

        Text emptyNotice,blockedNotice;
        long emptyAt,blockedAt;
        string missedCost;

        static string TimeUntil(long seconds)
        {
            if(seconds>=3600)return $"{seconds/3600}시간"+(seconds%3600>=60?$" {seconds/60%60}분":"");
            if(seconds>=60)return $"{seconds/60}분"+(seconds%60>0?$" {seconds%60}초":"");
            return Math.Max(0,seconds)+"초";
        }

        void UpdateLedgerTimer(long? at=null)
        {
            long now=at??Now;
            if(ledgerTimer)
            {
                long remaining=(a.Cycle-a.studioTicks)*30L-Math.Clamp(now-a.clock,0L,29L);
                ledgerTimer.text="정산까지 "+RemainingTime(Math.Max(0,remaining));
            }
            if(emptyNotice)
                emptyNotice.text=emptyAt<0?$"{Agency.ForecastHours}시간 내 소진 없음":
                    emptyAt<=now?"잔액 소진":TimeUntil(emptyAt-now)+" 후 소진";
            if(blockedNotice)
                blockedNotice.text=TimeUntil(blockedAt-now)+" 후 "+missedCost+" 부족";
        }

        void RunwayLine(RectTransform parent,float x,float y,float width,float height)
        {
            // Recalculate on settlement or ledger entry. Only update the countdown every second.
            long now=Now;
            var forecast=a.Runway(now);
            emptyAt=forecast.emptySeconds<0?-1:now+forecast.emptySeconds;
            blockedAt=forecast.blockedSeconds<0?-1:now+forecast.blockedSeconds;
            missedCost=forecast.blockedCost;
            float row=height/(blockedAt<0?2:3);
            Txt(parent,"자금 소진 예상  ·  현재 배정 기준",18,Theme.Muted,x,y,width,row,true);
            emptyNotice=Txt(parent,"",22,emptyAt<0?Theme.Ink:RateColor(-1),x,y+row,width,row,true);
            emptyNotice.name="Cash runway";
            blockedNotice=null;
            if(blockedAt>=0)
            {
                blockedNotice=Txt(parent,"",18,Theme.AmberTop,x,y+row*2,width,row,true);
                blockedNotice.name="Payment shortfall";
            }
            UpdateLedgerTimer(now);
        }
    }
}
