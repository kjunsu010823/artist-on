#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static Board MarketSample(bool open, int stage)
        {
            bool mine=stage>0;
            long amount=mine?1785:1700;
            var offers=new[] {
                new Bidder{name="루나 엔터",amount=1700},
                new Bidder{name="모노 레코드",amount=1600},
                new Bidder{name="바이브 뮤직",amount=1500},
                new Bidder{name="내 기획사",amount=1785,mine=true}
            };
            var entries=Enumerable.Range(0,2).Select(i=>new Lot {
                id=i+1,name=new[]{"반박","강다온"}[i],session=Agency.Sessions[i==0?0:5],
                potentialGrade="S",startPrice=1500,
                currentPrice=i==0?amount:1500,minimumBid=i==0?(mine?1875:1785):0,
                version=stage,rank=2,hasBid=i==0,mine=i==0 && mine,
                status=open?(i==0?"OPEN":"WAITING"):i==0?"SOLD":"UNSOLD",
                skills=Agency.Sessions.Select((name,j)=>new Skill{name=name,rank=j==(i==0?0:5)?2:0}).ToArray(),
                bidders=i==0?offers.Take(mine?4:3).ToArray():Array.Empty<Bidder>()
            }).ToArray();
            return new Board {roundId=8,status=open?"OPEN":"CLOSED",currency=mine?1415:3200,
                participantCount=open?5:0,ownedCount=1,capacity=4,remainingSeconds=open?mine?36:8:1820,extendCount=mine?1:0,
                nextOpen="12.22  19:00",lots=entries,preview=open?Array.Empty<Lot>():entries,refunds=Array.Empty<Refund>()};
        }

        static Board SecondArtist()
        {
            var next=MarketSample(true,1);
            next.lots[0].status="SOLD";
            next.lots[0].minimumBid=0;
            next.lots[1].status="OPEN";
            next.lots[1].minimumBid=1500;
            next.lots[1].blockedReason="재화가 부족해요.";
            next.ownedCount=2;
            next.remainingSeconds=300;
            return next;
        }

        void ReviewBid(Lot item)
        {
            if(item.minimumBid!=1785 || !item.CanBid)throw new Exception("Wrong offer");
            ReceiveMarket(MarketSample(true,1));
            if(!market.lots[0].mine || SecondsLeft<36 || view.GetComponentsInChildren<Button>()
                .Any(b=>b.name=="Submit offer" && b.interactable))throw new Exception("Bid state");
        }

        void ReviewExchange(string label)
        {
            Go(Page.Exchange);
            rehearsal=true;
            hall=Hall.Lobby;
            if(label=="HallIntro"){hall=Hall.Intro;Strike(.32f);return;}
            ReceiveMarket(MarketSample(label!="HallWait",0));
            if(label=="HallOpen" || label=="HallWait")return;
            TapSeat("진입하기");
            if(label=="HallBid")return;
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
            if(label=="HallNext")
            {
                ReceiveMarket(SecondArtist());
                if(hall!=Hall.Result || selectedLot!=0)throw new Exception("Missing first result");
                strikeAt-=3;
                TickExchange();
                if(hall!=Hall.Live || selectedLot!=1)throw new Exception("Missing second candidate");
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

        void CaptureExchange(string file,Camera camera,RenderTexture target,Texture2D tex)
        {
            string folder=Path.Combine(Path.GetDirectoryName(file),"auction");
            Directory.CreateDirectory(folder);
            for(int frame=0;frame<220;frame++)
            {
                if(frame<14)Strike(frame/16f);
                if(frame==14){hall=Hall.Lobby;ReceiveMarket(MarketSample(true,0));}
                if(frame==36)TapSeat("진입하기");
                if(frame==56)
                {
                    var refresh=MarketSample(true,0);
                    refresh.remainingSeconds=6;
                    ReceiveMarket(refresh);
                    TapSeat("Submit offer");
                }
                if(frame==80)ReceiveMarket(SecondArtist());
                if(frame==122){strikeAt-=3;TickExchange();}
                if(frame>=122 && frame<146)UpdateClock(300-(frame-122)/16);
                if(frame==146)
                {
                    var rival=SecondArtist();
                    rival.remainingSeconds=2;
                    var item=rival.lots[1];
                    item.version++;
                    item.currentPrice=1575;
                    item.minimumBid=1654;
                    item.hasBid=true;
                    item.bidders=new[]{new Bidder{name="모노 레코드",amount=1575},new Bidder{name="루나 엔터",amount=1500}};
                    ReceiveMarket(rival);
                }
                if(frame>=146 && frame<170)UpdateClock(2-(frame-146)/16);
                if(frame==170)
                {
                    var closed=MarketSample(false,1);
                    closed.lots[1].status="SOLD";
                    closed.lots[1].hasBid=true;
                    closed.lots[1].currentPrice=1575;
                    ReceiveMarket(closed);
                }
                if(frame>=170 && frame<184)Strike((frame-170)/16f);
                if(frame==184){strikeAt-=2;Go(Page.Exchange);}
                if(frame>=80 && frame<94)Strike((frame-80)/16f);
                if(frame==94){strikeAt-=2;Go(Page.Exchange);}
                if(frame>=14 && frame<80)UpdateClock(frame<56?8-(frame-14)/16:36-(frame-56)/16);
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                File.WriteAllBytes(Path.Combine(folder,$"{frame:000}.png"),tex.EncodeToPNG());
            }
        }
    }
}
#endif
