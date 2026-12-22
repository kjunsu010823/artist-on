using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Auction;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class Agency
    {
        public long liveBudgetRound, liveBudgetDeposit, liveBudgetSnapshot;
        public string liveBudgetKey, liveBudgetOwner, liveBudgetServer;
        public bool liveBudgetConfirmed;
    }

    public sealed partial class ArtistOnApp
    {
        bool budgetModal, enterAfterBudget, budgetReading;
        float budgetNextRead;
        RectTransform budgetOverlay;
        long enteredBudget, budgetBalance;
        float nextBudgetRefresh;
        const int BudgetSliderSteps=10_000;
        Slider budgetSlider;
        Button budgetJoin;
        Text budgetHoldings,budgetAmount,budgetPercent,budgetReserve,budgetRate,budgetWarning,budgetDuration;
        bool OwnBudget => a.liveBudgetRound>0 && GameSession.IsLoggedIn &&
            a.liveBudgetOwner==Owner(GameSession.Server,GameSession.UserId);

        void EnterBudget(int candidate=-1)
        {
            if(writingMarket || market==null)return;
            if(market.Open && (!market.budgetRequired || market.budget!=null && !market.budget.closed))
            {
                SetHall(Hall.Live,candidate);
                return;
            }
            if(!market.Open && (!market.preEntryOpen || market.upcomingBudget!=null))
            {
                if(market.upcomingBudget!=null)enterAfterBudget=true;
                return;
            }
            if(a.liveBudgetRound>0)
            {
                Notify("이전 경매 예산을 확인하고 있어요.");
                return;
            }
            if(readingMarket){StopCoroutine(marketCall);readingMarket=false;}
            long balance=market.studioBudgetEnabled?a.money:market.walletBalance;
            enteredBudget=Math.Max(0,balance);
            DrawBudget(balance);
        }

        void CloseBudget()
        {
            budgetModal=false;
            if(budgetOverlay!=null)
            {
                budgetOverlay.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(budgetOverlay.gameObject);
                else DestroyImmediate(budgetOverlay.gameObject);
            }
            budgetOverlay=null;
            budgetSlider=null;
            budgetJoin=null;
        }

        void DrawBudget(long balance)
        {
            CloseBudget();
            budgetBalance=Math.Max(0,balance);
            budgetModal=true;
            nextBudgetRefresh=0;
            budgetOverlay=Plate(view,"Budget confirmation",0,0,w,h,Theme.Hex(0x050812,.90f),0);
            budgetOverlay.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(600,w-36),x=(w-width)/2;
            const float height=610;
            var card=Plate(budgetOverlay,"Budget",x,(h-height)/2,width,height,Theme.Surface,20);
            Txt(card,"경매 예산 확정",30,Theme.Ink,16,12,width-32,49,true,true);
            Txt(card,"현재 보유 골드",21,Theme.Muted,20,65,width-40,32,false,true);
            budgetHoldings=Txt(card,"",36,AuctionGold,20,99,width-40,49,true,true);
            Txt(card,"경매에 사용할 골드",21,Theme.Muted,20,154,width-40,33,true,true);
            budgetAmount=Txt(card,"",38,AuctionGold,20,187,width-40,54,true,true);
            budgetSlider=Ui.Slider(card,"Budget slider",0,position=>{
                long amount=(long)Math.Round(budgetBalance*(position/(decimal)BudgetSliderSteps),MidpointRounding.AwayFromZero);
                SetBudgetAmount(amount,false);
            });
            budgetSlider.maxValue=BudgetSliderSteps;
            budgetSlider.fillRect.GetComponent<Image>().color=AuctionGold;
            budgetSlider.handleRect.GetComponent<Image>().color=Theme.Hex(0xFFE6AB);
            Ui.Place(budgetSlider,20,244,width-40,62);
            Txt(card,"0%",17,Theme.Muted,24,302,92,25);
            budgetPercent=Txt(card,"",18,AuctionGold,116,302,width-232,25,true,true);
            Txt(card,"100%",17,Theme.Muted,width-112,302,88,25).alignment=TextAnchor.MiddleRight;
            Btn(card,"절반",20,336,(width-52)/2,56,()=>SetBudgetAmount(budgetBalance/2));
            Btn(card,"전액",26+(width-52)/2,336,(width-52)/2,56,()=>SetBudgetAmount(budgetBalance));
            budgetReserve=Txt(card,"",20,Mint,20,401,width-40,31,true,true);
            budgetRate=Txt(card,"",20,Theme.Muted,20,432,width-40,30,true,true);
            var note=Plate(card,"Budget guidance",16,469,width-32,58,Theme.Hex(0x1B2330),10);
            budgetWarning=Txt(note,"",18,Theme.Muted,10,1,width-52,31,false,true);
            budgetDuration=Txt(note,"",18,Theme.Muted,10,30,width-52,26,false,true);
            Btn(card,"취소",20,539,(width-52)/2,62,CloseBudget);
            budgetJoin=Btn(card,"경매 참여",26+(width-52)/2,539,(width-52)/2,62,()=>StartBudget(enteredBudget),1);
            SetBudgetAmount(enteredBudget);
        }

        void SetBudgetAmount(long amount,bool updateSlider=true)
        {
            enteredBudget=Math.Max(0,Math.Min(amount,budgetBalance));
            if(updateSlider && budgetSlider!=null)
            {
                float position=budgetBalance==0?0:(float)(enteredBudget*(decimal)BudgetSliderSteps/budgetBalance);
                budgetSlider.SetValueWithoutNotify(Mathf.Round(position));
            }
            RefreshBudgetLabels();
        }

        void RefreshBudget()
        {
            if(budgetSlider==null || budgetOverlay==null)return;
            float now=Time.realtimeSinceStartup;
            if(now<nextBudgetRefresh)return;
            nextBudgetRefresh=now+.5f;
            long balance=Math.Max(0,market.studioBudgetEnabled?a.money:market.walletBalance);
            if(balance!=budgetBalance)
            {
                bool all=budgetBalance>0 && enteredBudget==budgetBalance;
                budgetBalance=balance;
                SetBudgetAmount(all?balance:enteredBudget);
            }
            else RefreshBudgetLabels();
        }

        void RefreshBudgetLabels()
        {
            long reserve=budgetBalance-enteredBudget;
            budgetHoldings.text=$"{budgetBalance:N0}원";
            budgetAmount.text=$"{enteredBudget:N0}원";
            double percent=budgetBalance==0?0:enteredBudget*100d/budgetBalance;
            budgetPercent.text=$"{percent:0.##}%";
            budgetSlider.interactable=budgetBalance>0;
            budgetReserve.text=$"운영 여유금 {reserve:N0}원";
            bool linked=market.studioBudgetEnabled;
            var rate=linked?a.Income():default;
            bool incomeReady=!linked || RoundRate(rate.Net)>0;
            bool ready=incomeReady && enteredBudget>0;
            budgetJoin.interactable=ready;
            budgetJoin.GetComponent<Image>().color=ready?Theme.Amber:Theme.Track;
            var buttonText=budgetJoin.GetComponentInChildren<Text>();
            buttonText.text=incomeReady?"경매 참여":"참여 불가";
            buttonText.color=ready?Theme.AmberInk:Theme.Disabled;
            budgetRate.text=linked?"예상 순수익 "+SignedRate(rate.Net)+"/분":"온라인 지갑의 골드를 사용해요.";
            budgetRate.color=incomeReady?(linked?RateColor(rate.Net):Theme.Muted):Theme.Coral;
            if(!incomeReady)
            {
                budgetWarning.text=rate.tuition>0?"훈련실에 배치된 아티스트들을 비워 주세요.":"외주 등 수익 업무를 배정해 주세요.";
                budgetWarning.color=Theme.Coral;
                budgetDuration.text="분당 순수익이 양수가 되면 참여할 수 있어요.";
                budgetDuration.color=Theme.Coral;
                budgetReserve.color=reserve==0 && rate.Net<0?Theme.Coral:Mint;
            }
            else
            {
                budgetWarning.text="경매 종료까지 선택한 예산이 묶여요.";
                budgetWarning.color=Theme.Muted;
                budgetDuration.text="새 수익은 기획사에 쌓여요.";
                budgetDuration.color=Theme.Muted;
                budgetReserve.color=Mint;
            }
        }

        void StartBudget(long amount)
        {
            if(!budgetModal || writingMarket || market==null || (!market.Open && !market.preEntryOpen) || amount<=0)return;
            if(market.studioBudgetEnabled && RoundRate(a.Income().Net)<=0)
            {
                RefreshBudgetLabels();
                return;
            }
            CloseBudget();
            long round=market.Open?market.roundId:market.nextRoundId;
            if(market.studioBudgetEnabled)
            {
                if(amount>a.money || a.liveBudgetRound>0){Notify("잔액을 다시 확인해 주세요.");return;}
                a.liveBudgetRound=round;
                a.liveBudgetSnapshot=a.money;
                a.liveBudgetDeposit=amount;
                a.liveBudgetKey=Guid.NewGuid().ToString("N");
                a.liveBudgetOwner=Owner(GameSession.Server,GameSession.UserId);
                a.liveBudgetServer=Owner(GameSession.Server,0);
                a.liveBudgetConfirmed=false;
                a.money-=amount;
                if(!TrySave()){ClearStudioBudget(amount);return;}
                enterAfterBudget=true;
                RequestMarket(JoinStudio(round,amount,a.liveBudgetSnapshot,a.liveBudgetKey,ReceiveMarket,BudgetFailed));
            }
            else
            {
                enterAfterBudget=true;
                RequestMarket(Join(round,amount,ReceiveMarket,MarketFailed));
            }
        }

        void ClearStudioBudget(long returned)
        {
            a.money+=returned;
            a.liveBudgetRound=a.liveBudgetDeposit=a.liveBudgetSnapshot=0;
            a.liveBudgetKey=a.liveBudgetOwner=a.liveBudgetServer=null;
            a.liveBudgetConfirmed=false;
        }

        void ApplyStudioBudget(Budget entry)
        {
            if(!OwnBudget || entry==null || entry.roundId!=a.liveBudgetRound)return;
            if(entry.studioOwner!=a.liveBudgetKey)
            {
                if(!a.liveBudgetConfirmed){ClearStudioBudget(a.liveBudgetDeposit);Save();}
                return;
            }
            if(entry.closed)
            {
                a.spent+=a.liveBudgetDeposit-entry.returnedAmount;
                ClearStudioBudget(entry.returnedAmount);
                Save();
            }
            else if(!a.liveBudgetConfirmed)
            {
                a.liveBudgetConfirmed=true;
                Save();
            }
        }

        void BudgetFailed(ApiError error)
        {
            if(OwnBudget && !a.liveBudgetConfirmed && (error?.code=="AUCTION_CLOSED" || error?.code=="BUDGET_LOCKED" || error?.code=="STUDIO_BUDGET_DISABLED"))
            {
                ClearStudioBudget(a.liveBudgetDeposit);
                Save();
            }
            if(page==Page.Exchange)MarketFailed(error);
            else {writingMarket=false;enterAfterBudget=false;}
        }

        void TickStudioBudget(float now)
        {
            if(a.liveBudgetRound<=0 || writingMarket || budgetReading || now<budgetNextRead)return;
            budgetNextRead=now+3;
            if(OwnBudget)StartCoroutine(ReconcileStudioBudget());
            else if(!GameSession.IsLoggedIn && !loginOpen && !syncing && !GameSession.RemembersGoogle &&
                !string.IsNullOrEmpty(GameSession.StoredGuestKey) && a.liveBudgetServer==Owner(GameSession.Server,0))
                StartCoroutine(RestoreBudgetGuest());
        }

        IEnumerator RestoreBudgetGuest()
        {
            budgetReading=true;
            int version=GameSession.Version;
            var server=GameSession.Server;
            try
            {
                AuthApi.SessionResponse session=null;
                yield return AuthApi.LoginGuest(GameSession.StoredGuestKey,x=>session=x,e=>{});
                if(session!=null && session.hasAgency && version==GameSession.Version && server==GameSession.Server &&
                    a.liveBudgetOwner==Owner(server,session.userId))
                    GameSession.Begin(session,true);
            }
            finally{budgetReading=false;}
        }

        IEnumerator ReconcileStudioBudget()
        {
            budgetReading=true;
            var round=a.liveBudgetRound;
            var owner=a.liveBudgetOwner;
            int version=GameSession.Version;
            try
            {
                Budget entry=null;
                ApiError error=null;
                yield return GetBudget(round,x=>entry=x,e=>error=e);
                if(GameSession.Version!=version || a.liveBudgetOwner!=owner || a.liveBudgetRound!=round)yield break;
                if(entry!=null)ApplyStudioBudget(entry);
                else if(error?.status==404 && !a.liveBudgetConfirmed)
                {
                    Board reply=null;
                    yield return JoinStudio(round,a.liveBudgetDeposit,a.liveBudgetSnapshot,a.liveBudgetKey,x=>reply=x,e=>error=e);
                    if(GameSession.Version!=version || a.liveBudgetOwner!=owner || a.liveBudgetRound!=round)yield break;
                    if(reply!=null)ApplyStudioBudget(reply.budget?.roundId==round?reply.budget:reply.upcomingBudget);
                    else if(error?.code=="AUCTION_CLOSED" || error?.code=="STUDIO_BUDGET_DISABLED" || error?.code=="BUDGET_LOCKED")
                    {ClearStudioBudget(a.liveBudgetDeposit);Save();}
                }
            }
            finally{budgetReading=false;}
        }
    }
}
