#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] IncomeShots={
            "EarnHome","EarnDeficit","EarnPlan","EarnSwap","EarnRecord",
            "EarnWarning","EarnBook","EarnMove","EarnBreak","EarnStop",
            "EarnLedger","EarnLow","EarnDebt","EarnLarge","EarnPractice"
        };

        void SeedRegularRecordingReview(string label)
        {
            a.studioTicks=0;
            foreach(var x in a.artists)
            {
                x.energy=120;
                x.rest=x.job=0;
                x.joinNextRecording=false;
                x.potential=3;
                Array.Clear(x.xp,0,x.xp.Length);
                if(x.id==0)x.xp[4]=Artist.SessionSteps[2];
                if(x.id==1)x.xp[1]=Artist.SessionSteps[1];
                if(x.id==2)x.xp[3]=Artist.SessionSteps[3];
            }
            if(label is not ("HQRegularRecordingEmpty" or "HQRegularRecordingFirst"))a.Find(0).job=3;
            if(label is "HQRegularRecordingTeam" or "HQRegularRecordingSwap")a.Find(1).job=3;
            if(label=="HQRegularRecordingTeam")a.Find(2).job=3;
            if(label is "HQRegularRecordingBooked" or "HQRegularRecordingMemberBooked")
            {
                a.studioTicks=6;
                a.Find(1).joinNextRecording=true;
            }
            if(label=="HQRegularRecordingRollover")a.studioTicks=a.Cycle-1;
            if(label=="HQRegularRecordingLarge")
            {
                a.rank=3;
                a.money=25000000000L;
                a.staff=new[]{3,3,3,3};
                a.rooms[3]=3;
            }
        }

        void VerifyVisibleAmount(Text label,string expected)
        {
            Canvas.ForceUpdateCanvases();
            if(!label || !label.gameObject.activeInHierarchy || !label.enabled || !label.text.Contains(expected) ||
                label.preferredWidth>label.rectTransform.rect.width+1)
                throw new InvalidOperationException("Missing or clipped amount: "+(label?label.text:expected));
            using(var generator=new TextGenerator())
            {
                if(!generator.Populate(label.text,label.GetGenerationSettings(label.rectTransform.rect.size)) ||
                    generator.lines.Count!=1 || generator.characterCountVisible<label.text.Length)
                    throw new InvalidOperationException("Amount is not fully rendered: "+label.text);
            }
        }

        void VerifyHomeIncome()
        {
            var rate=view.GetComponentsInChildren<Text>().Single(t=>t.name=="Net per minute");
            VerifyVisibleAmount(rate,SignedRate(a.Income().Net)+"/분");
        }

        void ReviewRegularRecording(string label)
        {
            void Require(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException(label+": "+message);
            }
            if(label is "HQRegularRecordingMember" or "HQRegularRecordingMemberBooked")
            {
                OpenMember(a.Find(1),Page.Home);
                details.tabs[2].onClick.Invoke();
                details.jobs[3].onClick.Invoke();
                VerifyVisibleAmount(details.tip,SignedRate(a.Income(a.Find(1),3).Net)+"/분");
                details.assign.onClick.Invoke();
                Require(recordingWarning && a.Find(1).Room!=3,"member assignment warning");
                if(label=="HQRegularRecordingMemberBooked")
                    Require(recordingWarning.GetComponentsInChildren<Button>().Any(b=>b.name=="예약 유지" && b.interactable),
                        "booked member assignment did not offer keeping the reservation");
                VerifyVisibleAmount(recordingWarning.GetComponentsInChildren<Text>().Single(t=>t.name=="Immediate income"),
                    SignedRate(a.Income(a.Find(1),3).Net)+"/분");
                return;
            }
            OnRoomTapped(3);
            Canvas.ForceUpdateCanvases();
            world.RenderFrame(12);
            var before=a.Income();
            float expected=label switch
            {
                "HQRegularRecordingEmpty" or "HQRegularRecordingFirst"=>0,
                "HQRegularRecordingTeam"=>256f/3,
                "HQRegularRecordingSwap"=>78,
                _=>84
            };
            Require(Mathf.Abs(before.recordingQuality-expected)<.001f,"actual team average");
            string expectedText=before.members==0?"—":expected.ToString("0.#")+" / 100";
            var score=seatPanel.body.Find("Recording quality summary/Team quality/Rating score").GetComponent<Text>();
            Require(score.text==expectedText,"team gauge value");
            if(before.members>0)
            {
                var card=seatPanel.body.Find("Room slot "+SeatOf(a.Find(0)));
                Require(card.GetComponentsInChildren<Text>().Any(t=>t.text==Sessions[4]) &&
                    card.Find("Session score").GetComponent<Text>().text=="숙련 21점","highest session, including non-main");
            }
            if(label is "HQRegularRecordingPick" or "HQRegularRecordingSwap" or "HQRegularRecordingBooked" or
                "HQRegularRecordingWarning" or "HQRegularRecordingApplied" or "HQRegularRecordingFirst" or
                "HQRegularRecordingRollover" or "HQRegularRecordingLarge")
            {
                bool booked=label=="HQRegularRecordingBooked";
                Artist previous=label=="HQRegularRecordingSwap"?a.Find(0):booked?a.Find(1):null;
                int slot=SeatOf(previous);
                TapSeat("Room slot "+slot);
                Artist chosen=label=="HQRegularRecordingSwap"?a.Find(2):a.Find(1);
                if(!booked)TapSeat("Candidate "+chosen.id);
                var after=booked?before:a.Income(chosen,3,previous);
                float previewExpected=label=="HQRegularRecordingFirst"?72:label=="HQRegularRecordingSwap"?86:booked?84:78;
                Require(Mathf.Abs(after.recordingQuality-previewExpected)<.001f,"projected average");
                string preview=expected==previewExpected?expected.ToString("0.#")+"/100":
                    (before.members==0?"—":expected.ToString("0.#"))+"→"+previewExpected.ToString("0.#")+"점";
                Require(seatPanel.body.Find("Team quality preview/Rating score").GetComponent<Text>().text==preview,"preview gauge");
                Require(seatPanel.body.GetComponentsInChildren<Text>().Any(t=>t.name=="Rate change" &&
                    t.text.Contains(SignedRate(after.Net-before.Net)+"/분")),"actual income delta");
                VerifyVisibleAmount(seatPanel.body.GetComponentsInChildren<Text>().Single(t=>t.name=="Expected net after placement"),
                    SignedRate(after.Net)+"/분");
                Require(Mathf.Abs(a.Income().recordingQuality-before.recordingQuality)<.001f,"selection mutated the actual team");
                if(label is "HQRegularRecordingWarning" or "HQRegularRecordingApplied" or "HQRegularRecordingFirst" or
                    "HQRegularRecordingRollover" or "HQRegularRecordingLarge")
                {
                    TapSeat("Apply seat");
                    Require(recordingWarning && a.Find(1).Room!=3,"recording warning");
                    VerifyVisibleAmount(recordingWarning.GetComponentsInChildren<Text>().Single(t=>t.name=="Immediate income"),
                        SignedRate(after.Net)+"/분");
                    if(label is "HQRegularRecordingApplied" or "HQRegularRecordingLarge")
                    {
                        TapSeat("초기화하고 변경");
                        Require(a.Find(1).Room==3 && a.Income().recordingQuality==78,"new team");
                        VerifyRecordingIncomeAfterChange();
                    }
                }
            }
            Debug.Log($"REGULAR RECORDING PASS {label} {w}x{h} quality={before.recordingQuality:F2}");
        }

        void CheckRegularRecordingControl(string label)
        {
            if(label is "HQRegularRecordingMember" or "HQRegularRecordingMemberBooked")
            {
                if(label=="HQRegularRecordingMemberBooked")
                {
                    TapSeat("예약 유지");
                    if(!a.Find(1).joinNextRecording || a.Find(1).Room==3)
                        throw new InvalidOperationException("Member reservation was changed");
                    details.assign.onClick.Invoke();
                }
                TapSeat("초기화하고 변경");
                if(page!=Page.Home || a.Find(1).Room!=3)throw new InvalidOperationException("Member did not join recording");
                VerifyHomeIncome();
                return;
            }
            if(label=="HQRegularRecordingFirst")
            {
                TapSeat("녹음 시작");
                if(a.Find(1).Room!=3)throw new InvalidOperationException("First assignment was not applied");
                VerifyRecordingIncomeAfterChange();
                return;
            }
            if(label=="HQRegularRecordingRollover")
            {
                long completed=a.contracts;
                a.Advance(a.clock+30);
                refreshRoom();
                if(a.contracts!=completed+1 || a.studioTicks!=0 || !a.RegularRecordingActive)
                    throw new InvalidOperationException("Regular settlement scenario did not roll over");
                TapSeat("다음 녹음에 합류 예약");
                if(!recordingWarning || a.Find(1).Room==3 || a.Find(1).joinNextRecording)
                    throw new InvalidOperationException("Rollover did not refresh the join confirmation");
                TapSeat("다음 녹음에 합류 예약");
                if(!a.Find(1).joinNextRecording || a.Find(1).Room==3)
                    throw new InvalidOperationException("Next recording reservation lost after settlement");
                VerifyRecordingIncomeAfterChange();
                return;
            }
            if(label is "HQRegularRecordingApplied" or "HQRegularRecordingLarge")
            {
                // Returning to headquarters must keep the current expected income in its wallet.
                TapSeat("Close room");
                VerifyHomeIncome();
                return;
            }
            if(label is not ("HQRegularRecordingPick" or "HQRegularRecordingSwap" or "HQRegularRecordingBooked"))return;
            bool swap=label=="HQRegularRecordingSwap", booked=label=="HQRegularRecordingBooked";
            TapSeat("Apply seat");
            if(!booked)
            {
                if(!recordingWarning || a.studioTicks!=0)
                    throw new InvalidOperationException("Missing warning as recording begins");
                if(!swap)
                {
                    TapSeat("다음 녹음에 합류 예약");
                    if(!a.Find(1).joinNextRecording || a.Find(1).Room==3 || a.studioTicks!=0)
                        throw new InvalidOperationException("Cannot reserve at the start of a recording");
                    TapSeat("Room slot "+SeatOf(a.Find(1)));
                    TapSeat("Apply seat");
                    TapSeat("Room slot "+SeatOf(null));
                    TapSeat("Candidate 1");
                    TapSeat("Apply seat");
                }
                TapSeat("초기화하고 변경");
            }
            var member=a.Find(swap?2:1);
            float expected=swap?86:booked?84:78;
            if(seatPanel.pos>=0 || Mathf.Abs(a.Income().recordingQuality-expected)>.001f ||
                (booked?member.joinNextRecording || member.Room==3 || a.studioTicks!=6:member.Room!=3) ||
                (swap && a.Find(0).Room!=0))
                throw new InvalidOperationException("Recording preview did not match confirmed assignment "+label);
            VerifyRecordingIncomeAfterChange();
        }

        void VerifyRecordingIncomeAfterChange()
        {
            var rate=view.GetComponentsInChildren<Text>().Single(t=>t.name=="Net per minute");
            var revenue=seatPanel.body.Find("Recording quality summary/Recording return").GetComponent<Text>();
            VerifyVisibleAmount(rate,SignedRate(a.Income().Net)+"/분");
            VerifyVisibleAmount(revenue,SignedRate(a.Income().recording));
            if(toast)
            {
                Rect Bounds(RectTransform node)
                {
                    var corners=new Vector3[4];
                    node.GetWorldCorners(corners);
                    return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
                }
                if(Bounds(toast).Overlaps(Bounds(rate.rectTransform)) ||
                    Bounds(toast).Overlaps(Bounds(revenue.rectTransform)))
                    throw new InvalidOperationException("Assignment notice covers expected recording income");
            }
            Debug.Log($"RECORDING INCOME PASS {w}x{h} expected={a.Income().Net:F2} noticeOutside={seatPanel.noticeOutside}");
        }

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
