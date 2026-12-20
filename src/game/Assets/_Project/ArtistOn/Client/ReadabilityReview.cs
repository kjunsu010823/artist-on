#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly string[] ReadabilityShots = {
            "Home", "Office", "Work", "Practice", "Recording", "Lounge", "Rookie", "Manage",
            "Choose", "Warning", "Booked", "StartWork", "Release", "People", "Build",
            "Staff", "Finance", "Profile", "Alerts", "Options", "Scout", "Offers", "Local",
            "Locked", "Held", "OnlineOpen", "OnlineLeading", "OnlineBid", "OnlineRaise",
            "OnlinePoor", "OnlineLarge", "OnlineRevised", "OnlineClosed", "OnlinePreview",
            "OnlineStart", "OnlineFirst", "OnlineFull", "CoolDown", "StaffFull", "OfficeFull", "LowCash"
        };

        void ReviewMenu(string label)
        {
            if(label.StartsWith("Online",StringComparison.Ordinal))
            {
                view.gameObject.SetActive(false);
                scene.gameObject.SetActive(false);
                MusicTycoon.Features.Auction.AuctionReview.Draw(safe,w,h,label.Substring(6).ToLowerInvariant());
                return;
            }
            switch(label)
            {
                case "People": Go(Page.People); break;
                case "Build": Construction(); break;
                case "Staff": Go(Page.Office); break;
                case "Finance": Go(Page.Money); break;
                case "Profile": Go(Page.Profile); break;
                case "Alerts": Go(Page.Alerts); break;
                case "Options": Go(Page.Options); break;
                case "Scout": Go(Page.Scout); break;
                case "Offers":
                    a.rank=3; a.rooms[0]=3; a.staff[1]=3;
                    a.money=25000000000L; a.premium=true;
                    a.offers.Clear();
                    for(int i=0;i<5;i++)a.offers.Add(new Resume{id=i%4,grade=i%4,original=i%4});
                    Go(Page.Scout); break;
                case "Locked": Go(Page.Auction); break;
                case "OfficeFull": case "StaffFull":
                    a.rank=2;
                    for(int i=0;i<4;i++)a.staff[i]=i-1;
                    if(label=="OfficeFull")OnRoomTapped(0); else Go(Page.Office);
                    break;
                case "CoolDown": case "LowCash": case "Local": case "Held":
                    a.rank=3; a.money=25000000000L; bidUnits=2;
                    if(label=="CoolDown"){a.nextBid=Now+2980;a.settlement="세이지 잠재 S 계약 완료";}
                    if(label=="LowCash")a.money=100;
                    if(label=="Held" && a.Bid(Agency.Lot(Now,0),Agency.StartingBid+Agency.Increment*bidUnits,Now)!="")
                        throw new InvalidOperationException("Failed to seed local deposit");
                    Go(Page.Auction); break;
            }
        }

        void CheckMenuInteraction(string label)
        {
            void Tap(string key)
            {
                var control=view.GetComponentsInChildren<Button>().Single(t=>t.name==key && t.interactable);
                control.onClick.Invoke();
            }
            long balance=a.money;
            if(label=="Manage")
            {
                Tap("모의 경매");
                if(page!=Page.Auction || auctionOrigin!=Page.Home)throw new InvalidOperationException("Auction route");
                Tap("돌아가기");
                if(page!=Page.Home)throw new InvalidOperationException("Auction return");
            }
            else if(label=="Local")
            {
                int bid=bidUnits;
                Tap("Select 1");
                Tap("+ 5억");
                if(lot!=1 || bidUnits!=bid+1)throw new InvalidOperationException("Auction selection");
                Tap("− 5억");
                if(bidUnits!=bid)throw new InvalidOperationException("Auction step");
                Tap(Agency.Names[Agency.Lot(Now,1)]+" 입찰하기");
                if(review==null || a.auctionId>=0)throw new InvalidOperationException("Auction confirmation");
                Tap("취소");
                if(review!=null || a.auctionId>=0)throw new InvalidOperationException("Auction cancellation");
            }
            else if(label=="Options")
            {
                Tap("30초");Tap("화면 켜 두기");
                if(a.idleDelay!=30 || !a.noSleep) throw new InvalidOperationException("Focus options");
            }
            else return;
            if(balance!=a.money)throw new InvalidOperationException("Unexpected spend in "+label);
            Debug.Log("MENU ROUTE PASS "+label+" width="+w);
        }

        // Inspect final font sizes after best-fit and wrapping.
        void ReviewType(string file,string screen)
        {
            int minimum=screen.StartsWith("Online",StringComparison.Ordinal) || screen is
                "Local" or "Scout" or "Locked" or "Held" or "Offers" or "LowCash" or "CoolDown" ? 20 :
                screen is "Office" or "Work" or "Practice" or "Recording" or "Lounge" or "Rookie" or "OfficeFull" ? 18 : 0;
            using var log=new StreamWriter(Path.Combine(Path.GetDirectoryName(file),"type.tsv"),true);
            foreach(var item in safe.GetComponentsInChildren<Text>())
            {
                if(string.IsNullOrWhiteSpace(item.text) || !item.enabled) continue;
                var gen=item.cachedTextGenerator;
                var rect=item.rectTransform.rect;
                var size=item.resizeTextForBestFit && gen.fontSizeUsedForBestFit>0 ? gen.fontSizeUsedForBestFit : item.fontSize;
                if(size<minimum || (minimum>0 && gen.lineCount*size>rect.height+1))
                    throw new InvalidOperationException($"UI text {screen} / {w} / {item.text} / {size}px / {gen.lineCount} lines");
                log.WriteLine($"{Path.GetFileNameWithoutExtension(file)}\t{item.transform.parent.name}\t{item.fontSize}\t{size}\t{gen.lineCount}\t{rect.width:F0}\t{rect.height:F0}\t{item.text.Replace('\n',' ')}");
            }
        }
    }
}
#endif
