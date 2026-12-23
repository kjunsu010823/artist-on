using System;
using System.Collections;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Auction;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        enum Hall { Intro, Lobby, Live, Result, Recruit }
        Hall hall;
        Page exchangeOrigin;
        Board market;
        int selectedLot, marketSession, rollChoice;
        float nextRead, deadline, strikeAt;
        bool readingMarket, writingMarket, struck, rehearsal;
        string marketError;
        Coroutine marketCall;
        FirstRecruitApi.Result starter;
        RectTransform hammer, flash;
        Text countdown;
        RectTransform timeFill;
        float trackWidth;
        bool showingSkills, passed;
        Button offerButton;
        Text offerStatus, extensionLabel;
        float extensionUntil;
        Text clockCaption;
        Image clockHalo;
        int lastBeat, displayedSeconds;
        float beatAt;
        bool liveAward;
        AudioSource hallAudio;
        int SecondsLeft => Mathf.Max(0, Mathf.CeilToInt(deadline-Time.realtimeSinceStartup));
        bool ConnectedMarket => GameSession.IsLoggedIn && GameSession.HasAgency;

        void BeginExchange()
        {
            exchangeOrigin=page==Page.Scout || page==Page.Artists ? page : Page.Home;
            marketSession=GameSession.Version;
            hall=Hall.Intro;
            struck=false;
            strikeAt=Time.realtimeSinceStartup;
            selectedLot=0;
            enterAfterBudget=false;
            extensionUntil=0;
            nextRead=0;
        }

        void LeaveExchange()
        {
            if(marketCall!=null)StopCoroutine(marketCall);
            marketCall=null;
            if(hallAudio!=null)hallAudio.Stop();
            readingMarket=writingMarket=rehearsal=false;
            market=null;
            starter=null;
            marketError=null;
        }

        void SetHall(Hall state,int requestedLot=-1)
        {
            liveAward=state==Hall.Result && hall==Hall.Live && market.lots[selectedLot].status=="SOLD";
            hall=state;
            showingSkills=false;
            passed=false;
            if(state==Hall.Live)
            {
                lastBeat=11;
                // Honor the chosen tile for older, already-open simultaneous auctions.
                selectedLot=requestedLot>=0 && requestedLot<market.lots.Length &&
                    market.lots[requestedLot].status=="OPEN" ? requestedLot : market.ActiveIndex;
                extensionUntil=0;
                nextRead=0;
            }
            if(state==Hall.Result){strikeAt=Time.realtimeSinceStartup;struck=false;}
            Go(Page.Exchange);
        }

        void ExchangeBack()
        {
            if(budgetModal){CloseBudget();return;}
            if(loginOpen || writingMarket)return;
            if(showingSkills){showingSkills=false;Go(Page.Exchange);return;}
            if(hall==Hall.Live || hall==Hall.Result || hall==Hall.Recruit)
            {
                if(rehearsal)LeaveExchange();
                starter=null;
                nextRead=0;
                SetHall(Hall.Lobby);
            }
            else Go(exchangeOrigin);
        }

        void TickExchange()
        {
            if(loginOpen)return;
            if(budgetModal)
            {
                if(marketSession!=GameSession.Version)CloseBudget();
                else {RefreshBudget();return;}
            }
            if(marketSession!=GameSession.Version)
            {
                LeaveExchange();
                marketSession=GameSession.Version;
                nextRead=0;
                SetHall(Hall.Lobby);
            }
            float now=Time.realtimeSinceStartup;
            if(hall==Hall.Intro || hall==Hall.Result)
            {
                float age=now-strikeAt;
                if(hammer!=null && hammer.gameObject.activeInHierarchy)Strike(age);
                if(hall==Hall.Result)
                {
                    if(market.Open && age>=2.6f)SetHall(Hall.Live);
                    else if(hammer!=null && age>=1.25f)
                    {
                        hammer.parent.gameObject.SetActive(false);
                        hammer=null;
                    }
                    return;
                }
                if(age<.85f)return;
                SetHall(Hall.Lobby);
            }
            if(hall==Hall.Recruit)return;
            UpdateClock(SecondsLeft);
            if(!rehearsal && ConnectedMarket && !readingMarket && !writingMarket && now>=nextRead)
            {
                readingMarket=true;
                marketCall=StartCoroutine(hall==Hall.Live ? AuctionApi.Presence(ReceiveMarket,MarketFailed) : AuctionApi.Get(ReceiveMarket,MarketFailed));
            }
        }

        void UpdateClock(int seconds,float samplePhase=-1)
        {
            if(extensionLabel && Time.realtimeSinceStartup>=extensionUntil)extensionLabel.gameObject.SetActive(false);
            if(!countdown)return;
            bool urgent=hall==Hall.Live && seconds>0 && seconds<=10;
            if(seconds>10)lastBeat=11;
            if(urgent && seconds<lastBeat)
            {
                lastBeat=seconds;
                beatAt=Time.realtimeSinceStartup;
                PlayHallCue(seconds<=3?HallCue.Double:HallCue.Tick);
            }
            float phase=samplePhase>=0?samplePhase:Mathf.Clamp01(Time.realtimeSinceStartup-beatAt);
            float pulse=urgent?Mathf.Exp(-6*phase):0;
            if(urgent && seconds<=3 && phase>.32f)pulse+=.62f*Mathf.Exp(-9*(phase-.32f));
            if(displayedSeconds!=seconds)
            {
                displayedSeconds=seconds;
                countdown.text=TimeSpan.FromSeconds(seconds).ToString(seconds>=3600 ? @"hh\:mm\:ss" : @"mm\:ss");
            }
            if(timeFill!=null)
            {
                Color accent=urgent?Theme.Hex(seconds<=3?0xFF6556:0xFFA263):AuctionGold;
                clockCaption.text=urgent?"마감 임박":"마감까지";
                clockCaption.color=urgent?accent:AuctionSub;
                countdown.color=Color.Lerp(accent,Color.white,pulse*.38f);
                countdown.rectTransform.localScale=Vector3.one*(1+.084f*pulse);
                clockHalo.color=Theme.Alpha(accent,urgent?.10f+.15f*pulse:0);
                float fraction=Mathf.Clamp01((seconds-(urgent?phase:0))/(market?.rollingMode==true?20f:10f));
                timeFill.sizeDelta=new Vector2(trackWidth*fraction,timeFill.sizeDelta.y);
                timeFill.GetComponent<RawImage>().color=urgent?Theme.Hex(seconds<=3?0xFF665D:0xFFAD77):Color.white;
            }
            if(offerButton && seconds==0)
            {
                offerButton.interactable=false;
                offerStatus.text="결과 확인 중";
            }
        }

        void MarketFailed(ApiError error)
        {
            readingMarket=writingMarket=false;
            enterAfterBudget=false;
            marketError=error?.message ?? "경매 정보를 다시 확인해 주세요.";
            nextRead=Time.realtimeSinceStartup+3;
            Go(Page.Exchange);
        }

        void ReceiveMarket(Board data)
        {
            if(data==null || !data.Valid){MarketFailed(null);return;}
            var old=market;
            bool redraw=writingMarket || marketError!=null || !data.SameContent(old);
            writingMarket=readingMarket=false;
            marketError=null;
            // Keep the lot captured by the visible button on clock-only polls.
            if(redraw)market=data;
            else market.remainingSeconds=data.remainingSeconds;
            float now=Time.realtimeSinceStartup;
            deadline=now+data.remainingSeconds;
            nextRead=now+(data.Open ? 1 : Mathf.Clamp(data.remainingSeconds,1,15));
            ApplyStudioBudget(data.budget);
            ApplyStudioBudget(data.upcomingBudget);
            if(!data.Open && data.upcomingBudget!=null && !data.upcomingBudget.closed && hall==Hall.Lobby)
                enterAfterBudget=true;
            if(old?.roundId!=data.roundId)selectedLot=0;
            if(enterAfterBudget && data.Open && data.budget!=null && !data.budget.closed)
            {
                enterAfterBudget=false;
                SetHall(Hall.Live);
                return;
            }
            if(hall==Hall.Live && old?.roundId!=data.roundId){SetHall(Hall.Lobby);return;}
            if(hall==Hall.Live && (!data.Open || data.lots[selectedLot].status!="OPEN")){SetHall(Hall.Result);return;}
            if(old?.roundId==data.roundId && data.extendCount>old.extendCount)
            {
                extensionUntil=now+2;
                if(hall==Hall.Live)PlayHallCue(HallCue.Extend);
            }
            if(redraw || (offerButton && data.remainingSeconds>0 && offerStatus.text=="결과 확인 중"))Go(Page.Exchange);
            UpdateClock(data.remainingSeconds);
        }

        void SubmitOffer(Lot item)
        {
            if(hall!=Hall.Live || passed || showingSkills || writingMarket || marketError!=null || !item.CanBid || item.mine || !market.Open ||
               SecondsLeft==0 || marketSession!=GameSession.Version || market.lots[selectedLot]!=item)return;
            #if UNITY_EDITOR
            if(rehearsal){ReviewBid(item);return;}
#endif
            if(readingMarket){StopCoroutine(marketCall);readingMarket=false;}
            writingMarket=true;
            Go(Page.Exchange);
            marketCall=StartCoroutine(AuctionApi.Bid(market.roundId,item,item.minimumBid,ReceiveMarket,MarketFailed));
        }

        void RequestMarket(IEnumerator call)
        {
            if(writingMarket || marketSession!=GameSession.Version)return;
            if(readingMarket){StopCoroutine(marketCall);readingMarket=false;}
            writingMarket=true;
            Go(Page.Exchange);
            marketCall=StartCoroutine(call);
        }

        void StarterReady(FirstRecruitApi.Result data)
        {
            writingMarket=false;
            if(data?.Recruited==true || data?.status=="INELIGIBLE")
            {
                market=null;
                nextRead=0;
                SetHall(Hall.Lobby);
                return;
            }
            if(data?.rolls==null || data.rolls.Length==0){MarketFailed(null);return;}
            starter=data;
            rollChoice=data.rolls.Last().rollNumber;
            SetHall(Hall.Recruit);
        }

        void DrawExchange()
        {
            displayedSeconds=-1;
            budgetModal=false;
            countdown=null;
            timeFill=null;
            offerButton=null;
            offerStatus=extensionLabel=null;
            hammer=flash=awardStamp=null;
            if(hall==Hall.Live || hall==Hall.Result)
            {
                DrawBidding(market.lots[selectedLot]);
                if(hall==Hall.Live)UpdateClock(SecondsLeft);
                if(marketError!=null)Notify(marketError);
                return;
            }
            Plate(view,"Hall",0,0,w,h,Theme.Hex(0x10131F),0);
            Btn(view,"‹  이전",18,10,116,62,ExchangeBack).name="돌아가기";
            Txt(view,"경매장",28,Theme.Ink,152,10,w-416,62,true);
            if(market!=null)Txt(view,$"보유  {(market.studioBudgetEnabled?a.money:market.budgetRequired?market.walletBalance:market.currency):N0} 원",22,Theme.AmberTop,w-264,10,246,62,true).alignment=TextAnchor.MiddleRight;
            if(hall==Hall.Intro){DrawGavel(h/2);return;}
            if(hall==Hall.Recruit)
            {
                var body=Ui.Place(Ui.Node(view,"First signing"),0,84,w,h-84);
                var first=new FirstRecruitView(body,new Vector2(w,h-84));
                first.Draw(starter,rollChoice,writingMarket,0,i=>{rollChoice=i;Go(Page.Exchange);});
                first.Actions(starter.remainingRerolls,rollChoice,writingMarket,false,false,
                    ()=>RequestMarket(FirstRecruitApi.Reroll(starter.rolls.Length,StarterReady,MarketFailed)),
                    ()=>RequestMarket(FirstRecruitApi.Confirm(rollChoice,StarterReady,MarketFailed)));
            }
            else if(hall==Hall.Lobby)DrawLobby();

            UpdateClock(SecondsLeft);
            if(marketError!=null)Notify(marketError);
        }

        void DrawLobby()
        {
            float width=Math.Min(960,w-40), x=(w-width)/2, y=(h-530)/2+38;
            var box=Plate(view,"Upcoming",x,y,width,440,Theme.Hex(0x1A2030),22);
            bool open=market?.Open==true;
            string title=market==null ? ConnectedMarket?"경매 일정 조회 중":"온라인 영입 경매" :
                open?"경매 진행 중":"다음 경매  ·  "+market.nextOpen+" KST";
            Txt(box,title,34,open?Mint:Theme.AmberTop,16,16,width-32,58,true,true);
            if(market==null)
            {
                bool configured=!GameSession.Server.Host.EndsWith(".invalid",StringComparison.OrdinalIgnoreCase);
                string message=ConnectedMarket ? marketError??"기획사 정보를 확인하고 있어요." :
                    configured?"온라인 기획사로 로그인하면 경매 일정과 후보를 볼 수 있어요.":"서버 연결이 필요한 경매예요. 아래에서 모의 경매를 이용할 수 있어요.";
                Txt(box,message,22,Theme.Ink,20,142,width-40,94,false,true);
                if(!ConnectedMarket && configured)
                    Btn(box,"로그인",width/2-150,324,300,74,()=>{
                        loginOpen=true;
                        LoginOverlay.OpenForStudio(()=>{loginOpen=false;if(this && page==Page.Exchange)TickExchange();},AdoptInitialLoginName);
                    },1);
            }
            else
            {
                countdown=Txt(box,"",34,Theme.Ink,10,72,width-20,52,true,true);
                string rule=open?(market.rollingMode?"호가 5% · 새 입찰마다 20초 초기화 · 회차당 1명 영입":"현재 후보 마감까지 · 마지막 30초 입찰 시 30초 연장 (회차당 5회)"):
                    market.preEntryOpen?"개장까지 · 지금 예산을 미리 확정할 수 있어요.":"개장까지  ·  예정 후보";
                Txt(box,rule,20,Theme.Muted,12,124,width-24,36,false,true);
                var lineup=open?market.lots:market.preview;
                float cell=(width-32-10*((lineup?.Length??1)-1))/Math.Max(1,lineup?.Length??1);
                for(int i=0;i<(lineup?.Length??0);i++)
                {
                    int index=i;
                    Lot candidate=lineup[i];
                    bool active=open && candidate.status=="OPEN";
                    string label=!open ? "예정" : active ? "진행 중" : candidate.status=="WAITING" ? "다음" :
                        candidate.status=="SOLD" ? "낙찰" : "유찰";
                    var tile=Btn(box,"",16+i*(cell+10),176,cell,124,active?()=>EnterBudget(index):null,active?2:0);
                    Txt(tile.transform,label+"   ·   "+candidate.potentialGrade+"   "+candidate.name,24,candidate.potentialGrade=="S"?Theme.AmberTop:Theme.Ink,6,12,cell-12,48,true,true);
                    Txt(tile.transform,$"{candidate.session}  ·  {(open?candidate.currentPrice:candidate.startPrice):N0} 원",19,Theme.Ink,4,62,cell-8,42,false,true);
                }
                if(market.ownedCount==0)
                    Btn(box,"온라인 하람 무료 영입",width/2-174,328,348,74,writingMarket?null:()=>RequestMarket(FirstRecruitApi.Open(StarterReady,MarketFailed)),1);
                else if(open)Btn(box,"진입하기",width/2-150,328,300,74,()=>EnterBudget(),1);
                else if(market.upcomingBudget!=null)Txt(box,"예산 확정 완료 · 개장 대기",22,Mint,0,325,width,74,true,true);
                else if(market.preEntryOpen)Btn(box,"경매 예산 확정",width/2-150,328,300,74,()=>EnterBudget(),1);
                else if(market.lots.Length>0)
                    Btn(box,"지난 경매 결과",width/2-150,328,300,74,()=>{selectedLot=Math.Max(0,Array.FindIndex(market.lots,l=>l.mine||l.outbid));SetHall(Hall.Result);});
                else Txt(box,"개장하면 자동으로 갱신돼요",22,Theme.Muted,0,336,width,60,false,true);
            }
            Btn(view,"모의 경매",x,y+458,180,68,writingMarket?null:()=>Go(Page.Auction));
            if(market?.refunds.Length>0)
            {
                var refund=market.refunds[0];
                Btn(view,$"환급 받기  ·  {refund.amount:N0} 원",x+width-320,y+458,320,68,
                    writingMarket?null:()=>RequestMarket(AuctionApi.Claim(refund.mailId,ReceiveMarket,MarketFailed)),2);
            }
        }
    }
}
