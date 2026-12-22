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
        static readonly string[] ScoutShots={"ScoutSleeves","ScoutRims","ScoutRise","ScoutTurn","ScoutResults","ScoutRegular","ScoutOwned","ScoutUpgrade","ScoutNew"};

        void ScoutPreview(string label)
        {
            a.rank=3;
            a.rooms[0]=a.staff[1]=3;
            a.money=2500000000;
            a.premium=label is not ("ScoutRegular" or "ScoutOwned" or "ScoutNew");
            a.Find(0).potential=1;
            a.Find(1).potential=2;
            a.Find(2).potential=label=="ScoutUpgrade"?1:2;
            if(label!="ScoutOwned")a.artists.Remove(a.Find(3));
            else a.Find(3).potential=2;
            void Offer(int id,int start,int end)=>a.offers.Add(new Resume{id=id,original=start,grade=end});
            if(a.premium)
            {
                a.lastScoutFee=a.SearchFee*10;
                Offer(1,1,1);Offer(0,1,2);Offer(3,2,2);Offer(2,2,3);Offer(1,2,2);
            }
            else if(label=="ScoutOwned")
            {
                a.seed=1;
                a.staff[1]=-1;
                if(a.Search(false,false)!="" || a.lastScoutRefund!=a.SearchFee/2)
                    throw new InvalidOperationException("Scout refund preview requires an empty draw.");
                a.staff[1]=3;
            }
            else
            {
                a.lastScoutFee=a.SearchFee;
                Offer(0,0,0);Offer(2,1,1);Offer(3,1,1);Offer(1,2,2);Offer(0,1,1);
            }
            scoutDraw=new ScoutDraw(a.offers,false);
            Go(Page.Scout);
            var d=scoutDraw;
            if(label=="ScoutSleeves"){TickScout(d.rims-.01f);return;}
            if(label=="ScoutRims"){TickScout(d.rise-.01f);return;}
            if(label=="ScoutRise"){TickScout(d.rise+.38f);return;}
            if(label=="ScoutTurn")
            {
                TickScout(d.ready+.1f);
                TapSeat("Resume 3");TickScout(.4f);
                TapSeat("Resume 1");TickScout(.26f);
                return;
            }
            TapSeat("결과 보기");
            if(label is "ScoutUpgrade" or "ScoutNew")
            {
                TapSeat(label=="ScoutUpgrade"?"Resume 3":"Resume 2");
                TapSeat("확인");
                scoutSigning.Tick(1.22f);
            }
        }

        void CheckScout(string label)
        {
            var d=scoutDraw;
            long balance=a.money;
            void Check(bool ok,string message)
            {
                if(!ok)throw new InvalidOperationException($"Scout {label} {w}x{h}: {message}");
            }
            if(label is "ScoutUpgrade" or "ScoutNew")
            {
                bool fresh=label=="ScoutNew";
                var s=scoutSigning;
                Check(page==Page.ScoutSigned && d==null && s.IsNew==fresh && s.id==(fresh?3:2) &&
                    s.before==(fresh?-1:1) && s.after==(fresh?1:3),"signed snapshot");
                Check(a.money==2500000000L-(fresh?a.Signing:0) && a.offers.Count==0,"fee");
                Check(fresh || a.Find(s.id).pendingPotential==s.after,"puzzle promotion retained");
                float Center(RectTransform card)=>((RectTransform)card.parent).anchoredPosition.x+card.rect.width/2;
                Check(fresh ? Mathf.Approximately(Center(s.hero),w/2) :
                    Center(s.previous)<w/2 && Center(s.hero)>w/2,"portrait order");
                string saved=JsonUtility.ToJson(a);
                float time=s.elapsed;
                (w,h)=(h,w);
                Go(Page.ScoutSigned);
                Check(scoutSigning==s && time==s.elapsed && (s.previous==null)==fresh,"rotation");
                var labels=view.GetComponentsInChildren<Text>().Select(t=>t.text).ToArray();
                Check(labels.Contains("NEW")==fresh && labels.Contains("잠재 B") &&
                    (fresh || labels.Contains("잠재 S") && labels.Contains("BEFORE") && labels.Contains("AFTER")),
                    "signing labels");
                (w,h)=(h,w);
                Go(Page.ScoutSigned);
                TapSeat("확인");
                Check(page==Page.Home && scoutSigning==null && saved==JsonUtility.ToJson(a),"dismissal changed contract");
                Debug.Log($"SCOUT UI PASS {w}x{h} {label} contract / rotation / dismissal");
                return;
            }
            if(label=="ScoutSleeves")
                Check(d.cards.All(c=>!c.badge.gameObject.activeSelf && !c.aura.enabled && !c.front.gameObject.activeSelf),"early reveal");
            if(label=="ScoutRims")
                Check(d.cards[1].grade.text=="B" && d.cards[3].grade.text=="A" && d.cards.All(c=>!c.upgrade.gameObject.activeSelf),"original grade");
            if(label=="ScoutRise")
                Check(d.cards.Count(c=>c.upgrade.gameObject.activeSelf)==2 && d.cards[3].grade.text=="S" &&
                    d.cards[3].aura.enabled && !d.cards[0].aura.enabled && d.cards.All(c=>!c.hit.interactable),"promotion");
            if(label=="ScoutTurn")
            {
                Check(d.turning==1 && d.count==1 && d.cards.All(c=>!c.hit.interactable),"flip input lock");
                (w,h)=(h,w);
                Go(Page.Scout);
                Check(scoutDraw==d && d.count==1 && d.turning==1,"rebind");
                (w,h)=(h,w);
                Go(Page.Scout);
                TickScout(.2f);
                foreach(int i in new[]{4,0,2}){TapSeat("Resume "+i);TickScout(.4f);}
            }
            if(label=="ScoutRims")
            {
                long now=Now;
                a.auctionId=2;
                a.due=now;
                a.bid=Agency.StartingBid+12*Agency.Increment;
                a.clock=now;
                Progress(false);
                Check(a.Find(2).potential==3,"auction fixture failed to win");
                Check(d==scoutDraw && d.Phase==ScoutPhase.Rims && d.cards[3].dim.activeSelf &&
                    a.offers.SequenceEqual(d.offers),"auction settlement refresh");
            }
            if(d.Phase!=ScoutPhase.Result)TapSeat("결과 보기");
            TickScout(5);
            Check(d.cards.All(c=>c.front.gameObject.activeSelf && !c.back.gameObject.activeSelf) &&
                d.cards.Select(c=>c.hit.interactable).SequenceEqual(d.offers.Select(a.CanSign)),"contract gating");
            Check(a.offers.SequenceEqual(d.offers) && a.money==balance && review==null,"reveal affected agency");
            if(label=="ScoutOwned")
            {
                Check(!d.hasChoice && d.cards.All(c=>c.dim.activeSelf && !c.hit.interactable),"lower or equal grade");
                Check(d.cost.text.Contains("탐색비 50% 환급") && d.cost.text.Contains(OfferCost(a.SearchFee/2)),
                    "refund receipt visible");
                TapSeat("영입 포기");
                TapSeat("취소");
                Check(a.offers.Count==5 && a.money==balance,"cancel abandonment");
                TapSeat("다시 뽑기");
                TapSeat("확인");
                long netCost=a.SearchFee-a.lastScoutRefund;
                Check(a.money==balance-netCost && scoutDraw!=d && scoutDraw.Phase==ScoutPhase.Deal,"new search");
                TickScout(scoutDraw.ready+.01f);
                Check(scoutDraw.Phase==ScoutPhase.Flip,"ordinary reveal");
                TapSeat("Resume 2");TickScout(.13f);TapSeat("결과 보기");TickScout(2);
                Check(scoutDraw.count==5 && scoutDraw.turning<0 && a.money==balance-netCost,"skip during flip");
                Go(Page.Home);Go(Page.Scout);
                Check(scoutDraw.Phase==ScoutPhase.Result && a.money==balance-netCost,"return to saved result");
                long abandonRefund=a.ScoutAbandonRefund;
                TapSeat("영입 포기");TapSeat("확인");
                Check(a.offers.Count==0 && a.money==balance-netCost+abandonRefund && !a.AbandonScout(),
                    "abandonment refunds once and returns to search");
                Debug.Log($"SCOUT UI PASS {w}x{h} initial / promotion / rotation / lower / equal / contract / skip");
            }
            if(label is "ScoutResults" or "ScoutRegular")
            {
                if(a.premium)Check(!d.cards[0].hit.interactable && !d.cards[4].hit.interactable &&
                    d.cards[1].hit.interactable && d.cards[3].hit.interactable,"duplicate comparison");
                int slot=a.premium?3:2;
                long due=a.premium?0:a.Signing;
                TapSeat("Resume "+slot);TapSeat("취소");
                Check(a.offers.Count==5 && a.money==balance,"cancel");
                TapSeat("Resume "+slot);TapSeat("확인");
                var offer=d.offers[slot];
                Check(a.Find(offer.id).potential==offer.grade && !a.Sign(offer) && a.money==balance-due &&
                    a.offers.Count==0 && page==Page.ScoutSigned,"sign once");
                TapSeat("확인");
                Check(page==Page.Home && a.money==balance-due,"contract receipt");
            }
        }

        void CaptureScout(string file,Camera camera,RenderTexture target,Texture2D texture)
        {
            const int fps=24;
            int[] order={3,1,2,0,4};
            bool signed=page==Page.ScoutSigned;
            if(signed)scoutSigning.elapsed=0;
            else
            {
                scoutDraw=new ScoutDraw(a.offers,false);
                Go(Page.Scout);
            }
            using var stream=File.Create(Path.ChangeExtension(file,"rgb"));
            for(int frame=0;frame<(signed?3:8)*fps;frame++)
            {
                if(signed)scoutSigning.Tick(1f/fps);
                else
                {
                    int tap=frame-92;
                    if(tap>=0 && tap%16==0 && tap/16<order.Length)TapSeat("Resume "+order[tap/16]);
                    TickScout(1f/fps);
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,target.width,target.height),0,0,false);
                var raw=texture.GetRawTextureData();
                stream.Write(raw,0,raw.Length);
            }
            if(signed)return;
            scoutDraw=new ScoutDraw(a.offers,false);
            Go(Page.Scout);
            TickScout(scoutDraw.rims-.01f);
        }
    }
}
#endif
