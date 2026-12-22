#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static Board MarketSample(bool open, int stage)
        {
            bool mine=stage>0;
            long amount=mine?1_170_000:1_110_000;
            var offers=new[] {
                new Bidder{name="루나 엔터",amount=1_110_000},
                new Bidder{name="모노 레코드",amount=1_050_000},
                new Bidder{name="바이브 뮤직",amount=1_000_000},
                new Bidder{name="내 기획사",amount=1_170_000,mine=true}
            };
            var entries=Enumerable.Range(0,2).Select(i=>new Lot {
                id=i+1,name=new[]{"반박","강다온"}[i],session=Agency.Sessions[i==0?0:5],
                potentialGrade="S",startPrice=1_000_000,
                currentPrice=i==0?amount:1_000_000,minimumBid=i==0?(mine?1_230_000:1_170_000):0,
                bidStep=i==0?60_000:0,
                version=i==0?(mine?4:3):0,rank=2,hasBid=i==0,mine=i==0 && mine,
                status=open?(i==0?"OPEN":"WAITING"):i==0?"SOLD":"UNSOLD",
                skills=Agency.Sessions.Select((name,j)=>new Skill{name=name,rank=j==(i==0?0:5)?2:0}).ToArray(),
                bidders=i==0?offers.Take(mine?4:3).ToArray():Array.Empty<Bidder>()
            }).ToArray();
            return new Board {roundId=8,status=open?"OPEN":"CLOSED",currency=mine?830_000:2_000_000,rollingMode=true,budgetRequired=true,walletBalance=2_000_000,
                budget=open?new Budget{roundId=8,initialAmount=2_000_000,availableAmount=mine?830_000:2_000_000}:null,
                participantCount=open?5:0,ownedCount=1,capacity=4,remainingSeconds=open?mine?20:8:1820,extendCount=mine?4:3,
                nextOpen="12.22  19:00",lots=entries,preview=open?Array.Empty<Lot>():entries,refunds=Array.Empty<Refund>()};
        }

        static Board RollingStart()
        {
            var start=MarketSample(true,0);
            start.remainingSeconds=20;
            start.extendCount=0;
            var first=start.lots[0];
            first.currentPrice=first.minimumBid=1_000_000;
            first.bidStep=0;
            first.version=0;
            first.hasBid=false;
            first.bidders=Array.Empty<Bidder>();
            return start;
        }

        static Board RollingOffer(int count)
        {
            var board=MarketSample(true,0);
            board.remainingSeconds=20;
            board.extendCount=count;
            var first=board.lots[0];
            first.version=count;
            first.bidders=count switch {
                1=>new[]{new Bidder{name="바이브 뮤직",amount=1_000_000}},
                2=>new[]{new Bidder{name="모노 레코드",amount=1_050_000},new Bidder{name="바이브 뮤직",amount=1_000_000}},
                _=>first.bidders
            };
            first.currentPrice=first.bidders[0].amount;
            first.minimumBid=count switch {1=>1_050_000,2=>1_110_000,_=>1_170_000};
            first.bidStep=first.minimumBid-first.currentPrice;
            return board;
        }

        static Board SecondArtist()
        {
            var next=MarketSample(true,1);
            next.lots[0].status="SOLD";
            next.lots[0].version++;
            next.lots[0].minimumBid=0;
            next.lots[1].status="OPEN";
            next.lots[1].minimumBid=1_000_000;
            next.lots[1].blockedReason="이번 회차 영입 완료 · 관전 가능";
            next.budgetRequired=true;
            next.ownedCount=2;
            next.remainingSeconds=20;
            return next;
        }

        void ReviewBid(Lot item)
        {
            if(item.minimumBid!=1_170_000 || !item.CanBid)throw new Exception("Wrong offer");
            ReceiveMarket(MarketSample(true,1));
            if(!market.lots[0].mine || SecondsLeft<20 || view.GetComponentsInChildren<Button>()
                .Any(b=>b.name=="Submit offer" && b.interactable))throw new Exception("Bid state");
        }

        void ReviewExchange(string label)
        {
            if(label=="HallRace"){PrepareAuctionRace();return;}
            Go(Page.Exchange);
            rehearsal=true;
            hall=Hall.Lobby;
            if(label=="HallIntro"){hall=Hall.Intro;Strike(.32f);return;}
            ReceiveMarket(MarketSample(label!="HallWait",0));
            if(label=="HallPreEntry")
            {
                var waiting=MarketSample(false,0);
                waiting.preEntryOpen=true;
                waiting.nextRoundId=9;
                waiting.walletBalance=3_200_000;
                waiting.remainingSeconds=120;
                ReceiveMarket(waiting);
                TapSeat("경매 예산 확정");
                if(!budgetModal || enteredBudget!=3_200_000)throw new Exception("Pre-entry budget");
                CloseBudget();
                return;
            }
            if(label=="HallOpen" || label=="HallWait")return;
            if(label=="HallBudget" || label=="HallBudgetDeficit" || label=="HallBudgetZero" || label=="HallBudgetReentry")
            {
                bool training=label=="HallBudgetDeficit" || label=="HallBudgetReentry";
                bool zero=label=="HallBudgetZero";
                if(zero)a.staff[0]=-1;
                foreach(var artist in a.artists)
                {
                    artist.rest=0;
                    artist.energy=100;
                    artist.job=training?2:zero?0:1;
                    if(training)artist.xp=new double[6];
                }
                var fixture=MarketSample(true,0);
                fixture.budgetRequired=true;
                fixture.budget=null;
                fixture.studioBudgetEnabled=true;
                a.money=3_200_000;
                fixture.walletBalance=3_200_000;
                fixture.currency=0;
                if(label=="HallBudgetReentry")
                {
                    fixture.budget=new Budget{roundId=fixture.roundId,initialAmount=3_200_000,availableAmount=3_200_000};
                    fixture.currency=3_200_000;
                    ReceiveMarket(fixture);
                    TapSeat("진입하기");
                    if(a.Income().Net>=0 || hall!=Hall.Live || budgetModal || !offerButton.interactable)
                        throw new Exception("Existing auction entry blocked after income change");
                    return;
                }
                ReceiveMarket(fixture);
                TapSeat("진입하기");
                if(!budgetModal || enteredBudget!=3_200_000)throw new Exception("Budget confirmation");
                TapSeat("절반");
                if(enteredBudget!=1_600_000)throw new Exception("Budget choice");
                Canvas.ForceUpdateCanvases();
                var track=(RectTransform)budgetSlider.handleRect.parent;
                Vector2 ScreenPoint(float fraction)=>RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,
                    track.TransformPoint(new Vector3(Mathf.Lerp(track.rect.xMin,track.rect.xMax,fraction),track.rect.center.y)));
                var pointer=new PointerEventData(EventSystem.current)
                {
                    button=PointerEventData.InputButton.Left,
                    pointerPressRaycast=new RaycastResult{module=canvas.GetComponent<GraphicRaycaster>()},
                    position=ScreenPoint(.375f)
                };
                budgetSlider.OnDrag(pointer);
                if(Math.Abs(enteredBudget-1_200_000)>640 || Math.Abs(budgetSlider.value-3750)>2)
                    throw new Exception("Budget drag gesture "+enteredBudget);
                budgetSlider.value=3750;
                if(enteredBudget!=1_200_000 || budgetReserve.text!="운영 여유금 2,000,000원")
                    throw new Exception("Budget slider");
                budgetSlider.value=0;
                if(enteredBudget!=0 || budgetJoin.interactable)throw new Exception("Zero budget");
                TapSeat("전액");
                if(enteredBudget!=3_200_000 || budgetJoin.interactable!=(label=="HallBudget"))
                    throw new Exception("Full budget eligibility");
                if(training || zero)
                {
                    if(training && (a.Income().Net>=0 || a.Income().tuition<=0 ||
                       budgetWarning.text!="훈련실에 배치된 아티스트들을 비워 주세요."))
                        throw new Exception("Training deficit warning");
                    if(zero && (a.Income().Net!=0 || !budgetWarning.text.Contains("외주")))
                        throw new Exception("Zero income warning");
                    budgetSlider.value=8750;
                    if(enteredBudget!=2_800_000 || budgetJoin.interactable ||
                       !budgetDuration.text.Contains("양수"))
                        throw new Exception("Reserve cannot bypass income requirement");
                    long before=a.money;
                    StartBudget(enteredBudget);
                    if(!budgetModal || a.money!=before || a.liveBudgetRound!=0 || writingMarket)
                        throw new Exception("Non-positive income join not blocked");
                    TapSeat("전액");
                    // A change of assignments must unlock the same modal immediately.
                    var jobs=a.artists.Select(artist=>artist.job).ToArray();
                    foreach(var artist in a.artists)artist.job=1;
                    RefreshBudgetLabels();
                    if(a.Income().Net<=0 || !budgetJoin.interactable)throw new Exception("Positive income did not unlock");
                    for(int i=0;i<a.artists.Count;i++)a.artists[i].job=jobs[i];
                    RefreshBudgetLabels();
                }
                else
                {
                    if(a.Income().Net<=0 || !budgetJoin.interactable || budgetWarning.text.Contains("훈련실"))throw new Exception("False deficit");
                    budgetSlider.value=6250;
                }
                return;
            }
            if(label=="HallMail")
            {
                auctionInbox=true;
                auctionLetters=new MusicTycoon.Features.Mail.MailApi.Board{mails=new[]{
                    new MusicTycoon.Features.Mail.MailApi.Letter{mailId=1,type="AUCTION_WON",title="아티스트 낙찰 · 반박",remainingSeconds=-1},
                    new MusicTycoon.Features.Mail.MailApi.Letter{mailId=2,type="AUCTION_WON",title="아티스트 낙찰 · 강다온",remainingSeconds=-1}
                }};
                Go(Page.Mail);
                return;
            }
            TapSeat("진입하기");
            if(label=="HallStart")
            {
                ReceiveMarket(RollingStart());
                if(SecondsLeft!=20 || offerButton.GetComponentInChildren<Text>().text!="1,000,000원 입찰")
                    throw new Exception("Opening quote");
                return;
            }
            if(label=="HallSecondBid")
            {
                var next=SecondArtist();
                next.lots[0].mine=false;
                next.lots[0].winnerName="루나 엔터";
                next.lots[1].blockedReason="";
                next.currency=2_000_000;
                ReceiveMarket(next);
                strikeAt-=3;
                TickExchange();
                if(hall!=Hall.Live || selectedLot!=1 || !offerButton.interactable)
                    throw new Exception("Second bid should remain available to a losing agency");
                return;
            }
            if(label=="HallBid")
            {
                if(offerButton.GetComponentInChildren<Text>().text!="1,170,000원 입찰")throw new Exception("Incorrect raise");
                return;
            }
            if(label=="HallFinal")
            {
                UpdateClock(3,.075f);
                if(clockCaption.text!="마감 임박" || lastBeat!=3)throw new Exception("Final countdown");
                return;
            }
            if(label=="HallPoor")
            {
                var low=MarketSample(true,0);
                low.currency=600;
                low.lots[0].blockedReason="1,169,400원 부족";
                ReceiveMarket(low);
                if(offerButton.interactable || !view.GetComponentsInChildren<Text>().Any(t=>t.text=="1,169,400원 부족"))
                    throw new Exception("Unfunded offer");
                return;
            }
            if(label=="HallUnsold")
            {
                var unsold=SecondArtist();
                var first=unsold.lots[0];
                first.hasBid=first.mine=false;
                first.status="UNSOLD";
                first.bidders=Array.Empty<Bidder>();
                ReceiveMarket(unsold);
                if(hall!=Hall.Result || hammer!=null || awardStamp!=null)throw new Exception("False award");
                return;
            }
            if(market.lots[1].CanBid || selectedLot!=0)throw new Exception("Early second bid");
            if(label=="HallSkills"){TapSeat("Session details");return;}
            TapSeat("포기");
            if(offerButton.interactable)throw new Exception("Offer enabled after passing");
            TapSeat("복귀");
            if(!offerButton.interactable)throw new Exception("Offer unavailable after rejoining");
            UpdateClock(0);
            if(offerButton.interactable)throw new Exception("Expired offer still active");
            ReceiveMarket(MarketSample(true,0));
            ReceiveMarket(MarketSample(true,0)); // timer poll before tapping the existing button
            TapSeat("Submit offer");
            if(lastBeat!=11 || clockCaption.text!="마감까지")throw new Exception("Extension reset");
            if(label=="HallImpact")
            {
                ReceiveMarket(SecondArtist());
                Strike(.46f);
                if(!struck || awardStamp==null)throw new Exception("Missing hammer");
                return;
            }
            if(label=="HallNext")
            {
                ReceiveMarket(SecondArtist());
                if(hall!=Hall.Result || selectedLot!=0)throw new Exception("Missing first result");
                strikeAt-=3;
                TickExchange();
                if(hall!=Hall.Live || selectedLot!=1 || offerButton.interactable || offerButton.GetComponentInChildren<Text>().text!="관전 중")throw new Exception("Winner cannot bid on second candidate");
                return;
            }
            if(label=="HallWon")
            {
                ReceiveMarket(MarketSample(false,1));
                if(hall!=Hall.Result)throw new Exception("Missing outcome");
                strikeAt-=2;
                Go(Page.Exchange);
            }
        }

        float[] reviewMix;
        int reviewFrame;
        void CaptureExchange(string file,Camera camera,RenderTexture target,Texture2D tex)
        {
            const int frames=464;
            string folder=Path.Combine(Path.GetDirectoryName(file),"auction");
            Directory.CreateDirectory(folder);
            reviewMix=new float[frames*HallRate/16];
            struck=false;
            for(int frame=0;frame<frames;frame++)
            {
                reviewFrame=frame;
                if(frame<14)Strike(frame/16f);
                if(frame==14)
                {
                    hall=Hall.Lobby;
                    ReceiveMarket(RollingStart());
                }
                if(frame==32)TapSeat("진입하기");
                if(frame>=32 && frame<48)UpdateClock(20,frame%16/16f);
                if(frame==48)ReceiveMarket(RollingOffer(1));
                if(frame==64)ReceiveMarket(RollingOffer(2));
                if(frame==80)ReceiveMarket(RollingOffer(3));
                if(frame>=80 && frame<88)UpdateClock(20,frame%16/16f);
                if(frame>=88 && frame<96)
                {
                    if(frame==88)extensionUntil=0;
                    UpdateClock(5,frame%16/16f);
                }
                if(frame==96)TapSeat("Submit offer");
                if(frame>=96 && frame<128)UpdateClock(20-(frame-96)/16);
                // Shorten the inactive part of the 20 second window. Retain the last ten seconds.
                if(frame>=128 && frame<288)
                {
                    if(frame==128)extensionUntil=0;
                    UpdateClock(10-(frame-128)/16,frame%16/16f);
                }
                if(frame==288)ReceiveMarket(SecondArtist());
                if(frame>=288 && frame<330)Strike((frame-288)/16f);
                if(frame==330){strikeAt-=3;TickExchange();}
                if(frame>=330 && frame<352)UpdateClock(17-(frame-330)/16);
                if(frame==352 || frame==368)
                {
                    var rival=SecondArtist();
                    rival.remainingSeconds=20;
                    rival.extendCount=frame==352?5:6;
                    var item=rival.lots[1];
                    item.version=frame==352?1:2;
                    item.currentPrice=frame==352?1_000_000:1_050_000;
                    item.minimumBid=frame==352?1_050_000:1_110_000;
                    item.hasBid=true;
                    item.bidders=frame==352?new[]{new Bidder{name="루나 엔터",amount=1_000_000}}:
                        new[]{new Bidder{name="모노 레코드",amount=1_050_000},new Bidder{name="루나 엔터",amount=1_000_000}};
                    ReceiveMarket(rival);
                }
                if(frame>=384 && frame<432)
                {
                    if(frame==384)extensionUntil=0;
                    UpdateClock(3-(frame-384)/16,frame%16/16f);
                }
                if(frame==432)
                {
                    var closed=MarketSample(false,1);
                    closed.budgetRequired=true;
                    closed.extendCount=6;
                    closed.lots[1].status="SOLD";
                    closed.lots[1].winnerName="모노 레코드";
                    closed.lots[1].hasBid=true;
                    closed.lots[1].currentPrice=1_050_000;
                    closed.lots[1].version=3;
                    ReceiveMarket(closed);
                }
                if(frame>=432)Strike((frame-432)/16f);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,$"{frame:000}.png"),tex.EncodeToPNG());
            }
            float peak=reviewMix.Max(x=>Math.Abs(x));
            if(peak<.4f || peak>=1)throw new Exception("Invalid auction audio peak "+peak);
            using var audio=new BinaryWriter(File.Create(Path.Combine(folder,"auction.pcm")));
            foreach(float sample in reviewMix)audio.Write((short)(sample*32767));
            reviewMix=null;
        }
    }
}
#endif
