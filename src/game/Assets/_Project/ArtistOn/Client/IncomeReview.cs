#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] IncomeShots={
            "EarnHome","EarnDeficit","EarnPlan","EarnSwap","EarnRecord",
            "EarnWarning","EarnBook","EarnMove","EarnBreak","EarnStop",
            "EarnLedger","EarnLow","EarnDebt","EarnLarge","EarnPractice"
        };

        void IncomeMenu(string label)
        {
            switch(label)
            {
                case "EarnHome": return;
                case "EarnDeficit": a.Assign(a.Find(0),2);RefreshHud();return;
                case "EarnLedger": TapSeat("Wallet");return;
                case "EarnLarge":
                    a.money=25000000000L;
                    a.rank=3;
                    for(int i=0;i<4;i++)a.staff[i]=3;
                    Go(Page.Money);return;
                case "EarnDebt":
                    a.Loan();Go(Page.Money);
                    if(view.GetComponentsInChildren<Button>().Any(b=>b.name=="누적 · 대출"))TapSeat("누적 · 대출");
                    return;
                case "EarnLow":
                    a.money=3800;
                    a.Assign(a.Find(0),2);
                    Go(Page.Money);return;
            }
            int room=label switch {
                "EarnRecord" or "EarnWarning" or "EarnBook"=>3,
                "EarnBreak"=>4, "EarnStop"=>1, _=>2
            };
            if(label=="EarnPractice" && practiceFixture!=null)SeedPracticePlan();
            OnRoomTapped(room);
            bool stop=label=="EarnStop";
            int seat=SeatOf(stop?a.Find(0):label=="EarnSwap"?a.Find(1):null);
            TapSeat("Room slot "+seat);
            if(!stop)TapSeat("Candidate 0");
            if(label is "EarnPlan" or "EarnSwap" or "EarnRecord")return;
            TapSeat("Apply seat");
            if(label=="EarnMove")TapSeat("Apply practice");
            if(label=="EarnBook")TapSeat("다음 녹음에 합류 예약");
        }

        void CheckIncomeView(string label)
        {
            void Check(bool ok)
            {
                if(!ok)throw new InvalidOperationException("Income view "+label+" / "+w);
            }
            if(label is "EarnPlan" or "EarnSwap" or "EarnPractice" or "EarnRecord" or "EarnWarning")
                Check(a.Find(0).Room==1 && a.studioTicks==6);
            if(label=="EarnBook")Check(a.Find(0).Room==1 && a.Find(0).joinNextRecording && a.studioTicks==6);
            if(label=="EarnMove")Check(a.Find(0).Room==2);
            if(label=="EarnBreak")Check(a.Find(0).Room==4);
            if(label=="EarnStop")Check(a.Find(0).Room==0);
            if(label=="EarnLedger")Check(page==Page.Money);
            if(page==Page.Room || page==Page.Home)
            {
                var rate=view.GetComponentsInChildren<Text>().Single(t=>t.name=="Net per minute");
                Check(rate.text.Contains(SignedRate(a.Income().Net)+"/분"));
            }
            var labels=view.GetComponentsInChildren<Text>();
            if(label is "EarnPlan" or "EarnSwap" or "EarnRecord")
            {
                double expected=label=="EarnPlan"?-958:label=="EarnSwap"?-558:317;
                Check(labels.Single(t=>t.name=="Rate change").text.Contains(SignedRate(expected)+"/분"));
            }
            if(label=="EarnWarning")
            {
                Check(labels.Single(t=>t.name=="Immediate income").text.Contains("+317원/분"));
                Check(labels.Single(t=>t.name=="Booking income").text.Contains("지금은 변동 없음"));
            }
            if(label=="EarnPractice")Check(labels.Single(t=>t.name=="Practice income").text.Contains("−958원/분"));
            if(label is "EarnBook" or "EarnMove" or "EarnBreak" or "EarnStop")
            {
                Check(toast!=null && toast.name=="Transfer notice");
                var message=toast.GetComponentsInChildren<Text>().Single(t=>t.name=="Actual rate change");
                Check(message.text==(label=="EarnBook"?"순수익 변동 없음":RateChange(558-400+625-100000/1440d,a.Income().Net)));
                Check(!toast.GetComponentsInChildren<Graphic>().Any(g=>g.raycastTarget));
                var corners=new Vector3[4];
                toast.GetWorldCorners(corners);
                foreach(var card in view.GetComponentsInChildren<Button>().Where(b=>b.name.StartsWith("Room slot ")))
                {
                    var seat=new Vector3[4];
                    ((RectTransform)card.transform).GetWorldCorners(seat);
                    Check(corners[1].y<seat[0].y);
                }
                ClearToast();
                Check(toast==null);
            }
            if(label=="EarnWarning")Check(toast==null);
            if(page==Page.Money)
            {
                var r=a.Income();
                Check(labels.Single(t=>t.name=="Ledger net").text==SignedRate(r.Net)+"/분");
                var runway=labels.Single(t=>t.name=="Cash runway").text;
                if(label is "EarnLow" or "EarnLedger")
                {
                    // Verify both the first unpaid lesson and the end-of-tick cash
                    // against ordinary play, including drops and changing ranks.
                    var live=JsonUtility.FromJson<Agency>(JsonUtility.ToJson(a));
                    long start=live.clock,stopped=-1,balanceOnStop=-1;
                    while(live.money>0 && live.clock<start+Agency.ForecastHours*3600)
                    {
                        int studying=0;
                        foreach(var student in live.artists)if(student.job==2)studying|=1<<student.id;
                        live.Advance(live.clock+30);
                        if(stopped<0 && studying!=0 && live.artists.Any(x=>(studying & (1<<x.id))!=0 && x.job==0 && x.energy>0 && x.rest==0))
                        {stopped=live.clock-start;balanceOnStop=live.money;}
                    }
                    string expected=live.money>0?Agency.ForecastHours+"시간 내 소진 없음":TimeUntil(live.clock-start)+" 후 소진";
                    Check(runway==expected);
                    Check(stopped>0 && labels.Single(t=>t.name=="Payment shortfall").text==TimeUntil(stopped)+" 후 연습비 부족");
                    Debug.Log("CASH UI PASS "+label+" "+runway+" / "+blockedNotice.text+" balance="+balanceOnStop);
                }
                else Check(runway==Agency.ForecastHours+"시간 내 소진 없음");
                if(label=="EarnDebt")
                {
                    long balance=a.money-a.debt;
                    Check(a.debt>0);
                    TapSeat("보유액 안에서 상환");
                    Check(a.debt==0 && a.money==balance && a.Income().Net==r.Net);
                }
                else
                {
                    Check(labels.Any(t=>t.text.Contains($"입금 {r.recording+r.fee:N0}원  ·  제작비 {r.fee:N0}원")));
                    Check(labels.Any(t=>t.text=="순수익 "+SignedRate(r.recording)));
                    Check(labels.Any(t=>t.text==SignedRate(-r.Fixed)));
                    a.clock=Now-12;
                    UpdateLedgerTimer();
                    Check(ledgerTimer.text=="정산까지 06:48" || ledgerTimer.text=="정산까지 06:47");
                }
            }
            if(label=="EarnPractice")
            {
                if(w==1460)Agency.VerifyPracticeForecast();
                a.Find(1).job=0;
                RefreshAfterSettlement();
                Check(labels.Single(t=>t.name=="Practice income").text.Contains("+1,114원"));
                Check(labels.Single(t=>t.name=="Practice goal").text.Contains("C → B") &&
                    labels.Single(t=>t.name=="Practice tuition").text.Contains("원") &&
                    labels.Single(t=>t.name=="Practice stamina").text.Contains("휴식"));
            }
            Debug.Log("INCOME UI PASS "+label+" width="+w);
        }
    }
}
#endif
