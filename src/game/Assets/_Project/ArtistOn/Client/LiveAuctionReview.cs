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
                currentPrice=i==0?amount:1500,minimumBid=i==0?(mine?1875:1785):1500,
                version=stage,rank=2,hasBid=i==0,mine=i==0 && mine,
                status=open?"OPEN":i==0?"SOLD":"UNSOLD",
                skills=Agency.Sessions.Select((name,j)=>new Skill{name=name,rank=j==(i==0?0:5)?2:0}).ToArray(),
                bidders=i==0?offers.Take(mine?4:3).ToArray():Array.Empty<Bidder>()
            }).ToArray();
            return new Board {roundId=8,status=open?"OPEN":"CLOSED",currency=mine?1415:3200,
                participantCount=open?5:0,ownedCount=1,capacity=4,remainingSeconds=open?mine?36:8:1820,extendCount=mine?1:0,
                nextOpen="12.22  19:00",lots=entries,preview=open?Array.Empty<Lot>():entries,refunds=Array.Empty<Refund>()};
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
            UpdateClock(0);
            if(offerButton.interactable)throw new Exception("Expired offer still active");
            ReceiveMarket(MarketSample(true,0));
            ReceiveMarket(MarketSample(true,0)); // timer poll before tapping the existing button
            TapSeat("Submit offer");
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
            for(int frame=0;frame<108;frame++)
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
                if(frame==80)ReceiveMarket(MarketSample(false,1));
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
