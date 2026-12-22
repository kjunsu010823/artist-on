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
        long enteredBudget;
        bool OwnBudget => a.liveBudgetRound>0 && GameSession.IsLoggedIn &&
            a.liveBudgetOwner==Owner(GameSession.Server,GameSession.UserId);

        void EnterBudget(int candidate=-1)
        {
            if(writingMarket || market==null)return;
            if(!market.budgetRequired || market.budget!=null && !market.budget.closed)
            {
                SetHall(Hall.Live,candidate);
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
        }

        void DrawBudget(long balance)
        {
            CloseBudget();
            budgetModal=true;
            budgetOverlay=Plate(view,"Budget confirmation",0,0,w,h,Theme.Hex(0x050812,.90f),0);
            budgetOverlay.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(600,w-36),x=(w-width)/2;
            var card=Plate(budgetOverlay,"Budget",x,(h-510)/2,width,510,Theme.Surface,20);
            Txt(card,"경매 예산 확정",30,Theme.Ink,16,12,width-32,54,true,true);
            Txt(card,"현재 보유 골드",22,Theme.Muted,20,78,width-40,40,false,true);
            Txt(card,$"{balance:N0}원",36,AuctionGold,20,120,width-40,48,true,true);
            Txt(card,"경매에 사용할 골드",22,Theme.Muted,20,177,width-40,38,true,true);
            Txt(card,$"{enteredBudget:N0}원",36,AuctionGold,92,216,width-184,54,true,true);
            Btn(card,"−",18,216,68,54,enteredBudget>0?()=>{enteredBudget=Math.Max(0,enteredBudget-50_000);DrawBudget(balance);}:null);
            Btn(card,"+",width-86,216,68,54,enteredBudget<balance?()=>{enteredBudget=Math.Min(balance,enteredBudget+50_000);DrawBudget(balance);}:null);
            Btn(card,"절반",20,278,(width-52)/2,55,()=>{enteredBudget=balance/2;DrawBudget(balance);});
            Btn(card,"전액",26+(width-52)/2,278,(width-52)/2,55,()=>{enteredBudget=balance;DrawBudget(balance);});
            Txt(card,$"운영 여유금 {balance-enteredBudget:N0}원",19,Mint,14,339,width-28,26,true,true);
            Txt(card,"경매 종료까지 예산을 묶어요. 새 수익은 기획사에 남아요.",18,Theme.Muted,14,371,width-28,44,false,true);
            Btn(card,"취소",20,426,(width-52)/2,66,CloseBudget);
            Btn(card,"경매 참여",26+(width-52)/2,426,(width-52)/2,66,enteredBudget>0?()=>StartBudget(enteredBudget):null,1);
        }

        void StartBudget(long amount)
        {
            CloseBudget();
            long round=market.roundId;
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
                    if(reply!=null)ApplyStudioBudget(reply.budget);
                    else if(error?.code=="AUCTION_CLOSED" || error?.code=="STUDIO_BUDGET_DISABLED" || error?.code=="BUDGET_LOCKED")
                    {ClearStudioBudget(a.liveBudgetDeposit);Save();}
                }
            }
            finally{budgetReading=false;}
        }
    }
}
