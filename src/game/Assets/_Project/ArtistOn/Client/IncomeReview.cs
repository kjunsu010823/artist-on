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
                case "EarnDebt":a.Loan();Go(Page.Money);return;
                case "EarnLow":
                    a.money=3800;
                    a.Assign(a.Find(0),2);
                    Go(Page.Money);return;
            }
            int room=label switch {
                "EarnRecord" or "EarnWarning" or "EarnBook"=>3,
                "EarnBreak"=>4, "EarnStop"=>1, _=>2
            };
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
            Debug.Log("INCOME UI PASS "+label+" width="+w);
        }
    }
}
#endif
