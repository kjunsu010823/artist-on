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
            "OnlineRevised", "OnlineClosed", "OnlinePreview"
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
                case "Local": case "Held":
                    a.rank=3; a.money=25000000000L; bidUnits=2;
                    if(label=="Held" && a.Bid(Agency.Lot(Now,0),Agency.StartingBid+Agency.Increment*bidUnits,Now)!="")
                        throw new InvalidOperationException("Failed to seed local deposit");
                    Go(Page.Auction); break;
            }
        }

        // Keep the rendered font sizes and line counts so that best-fit does not hide clipping.
        void ReviewType(string file)
        {
            using var log=new StreamWriter(Path.Combine(Path.GetDirectoryName(file),"type.tsv"),true);
            foreach(var item in safe.GetComponentsInChildren<Text>())
            {
                if(string.IsNullOrWhiteSpace(item.text) || !item.enabled) continue;
                var gen=item.cachedTextGenerator;
                var rect=item.rectTransform.rect;
                var size=item.resizeTextForBestFit && gen.fontSizeUsedForBestFit>0 ? gen.fontSizeUsedForBestFit : item.fontSize;
                log.WriteLine($"{Path.GetFileNameWithoutExtension(file)}\t{item.transform.parent.name}\t{item.fontSize}\t{size}\t{gen.lineCount}\t{rect.width:F0}\t{rect.height:F0}\t{item.text.Replace('\n',' ')}");
            }
        }
    }
}
#endif
