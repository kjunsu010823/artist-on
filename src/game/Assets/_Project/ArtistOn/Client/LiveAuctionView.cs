using System;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        void DrawGavel(float y)
        {
            float x=w/2;
            var amber=Theme.AmberTop;
            Plate(view,"Sound block",x-87,y+40,146,15,amber,7);
            hammer=Ui.Place(Ui.Node(view,"Gavel"),x+99,y,1,1);
            Plate(hammer,"Handle",-120,-9,142,18,Theme.Hex(0xCB8B47),8);
            Plate(hammer,"Head",-154,-37,72,74,Theme.Hex(0xAC683C),7);
            foreach(int offset in new[]{-40,28})
                LoungeGold(Plate(hammer,"Brass",-163,offset,90,12,amber,5).GetComponent<Image>(),true);
            Plate(hammer,"Band",-154,-10,72,20,amber,3);
            flash=Plate(view,"Impact",x-22,y+38,16,4,amber,2);
            Strike(0);
        }

        void Strike(float age)
        {
            float t=Mathf.Clamp01(age/.32f);
            float after=Mathf.Max(0,age-.32f);
            float rebound=14*Mathf.Sin(Mathf.PI*Mathf.Clamp01(after/.21f));
            hammer.localRotation=Quaternion.Euler(0,0,-62*(1-t*t)-rebound);
            flash.localScale=new Vector3(1+16*Mathf.Clamp01(after/.32f),1,1);
            flash.GetComponent<Image>().color=Theme.Alpha(Theme.AmberTop,age<.32f?0:1-Mathf.Clamp01(after/.32f));
            if(age<.32f || struck)return;
            struck=true;
            if(!Application.isPlaying)return;
            if(!knock)
            {
                const int rate=24000;
                var samples=new float[6000];
                for(int i=0;i<samples.Length;i++)
                {
                    float s=i/(float)rate;
                    samples[i]=Mathf.Exp(-32*s)*(.52f*Mathf.Sin(1440*s)+.28f*Mathf.Sin(3120*s))
                        +.18f*Mathf.Exp(-130*s)*Mathf.Sin(11520*s);
                }
                knock=AudioClip.Create("Gavel",samples.Length,1,rate,false);
                knock.SetData(samples,0);
            }
            var audio=view.gameObject.AddComponent<AudioSource>();
            audio.PlayOneShot(knock,.5f);
        }

        void DrawBidding(Lot item)
        {
            bool result=hall==Hall.Result;
            float center=w/2;
            float height=Math.Min(h-332,610);
            float width=Math.Min(height*.88f,w*.38f);
            float top=143+(h-332-height)*.5f;
            if(!result)
            {
                Txt(view,$"참여 {market.participantCount:N0}명",22,Mint,20,83,Math.Max(122,center-250),52,true);
                countdown=Txt(view,"",34,Theme.AmberTop,center-220,81,148,54,true,true);
                Plate(view,"Minute",center-60,104,162,10,Theme.Raised,4);
                timeFill=Plate(view,"Countdown",center-60,104,162,10,Theme.AmberTop,0).GetComponent<Image>();
                timeFill.rectTransform.pivot=new Vector2(0,.5f);
                Txt(view,$"연장 {market.extendCount}/5",20,Theme.Muted,center+112,81,134,54,true,true);
            }
            else Txt(view,item.mine?"낙찰  ·  온라인 영입 완료":item.hasBid?"낙찰 완료":"유찰",32,
                Theme.AmberTop,0,80,w,54,true,true);

            var card=Plate(view,"Spotlight",center-width/2,top,width,height,Theme.Raised);
            bool banbak=item.name=="반박" && item.potentialGrade=="S";
            if(banbak || item.name=="강다온")
            {
                var art=Ui.Fill(Ui.Node(card,"Banbak")).gameObject.AddComponent<Picture>();
                art.Texture=Resources.Load<Texture2D>(banbak?"Portraits/banbak":"Portraits/daon");
                art.raycastTarget=false;
            }
            else Ui.Icon(card,"user",110,Theme.Muted,width/2-55,height/2-84);
            Plate(card,"Caption",6,height-88,width-12,82,Theme.Hex(0x0C101B,.89f),8);
            Txt(card,item.name,29,Theme.Ink,10,height-87,width-20,43,true,true);
            Txt(card,banbak?"힙합 래퍼  ·  보컬":item.session,20,Theme.AmberTop,8,height-47,width-16,34,true,true);
            PotentialRim(card,item.potentialGrade=="S"?3:item.potentialGrade=="A"?2:1);
            var badge=Plate(card,"Grade",13,13,54,54,banbak||item.potentialGrade=="S"?Theme.AmberTop:Theme.Ink,12);
            Txt(badge,item.potentialGrade,36,Theme.AmberInk,0,0,54,54,true,true);

            float side=Math.Min(350,(w-width-70)/2);
            float left=center-width/2-side-16, right=center+width/2+16;
            var others=(item.bidders??Array.Empty<Bidder>()).Where(b=>!b.mine).Take(3).ToArray();
            var myself=item.bidders?.FirstOrDefault(b=>b.mine);
            if(!result)
            {
                for(int i=0;i<4;i++)
                {
                    float x=i<2?left:right;
                    float y=top+height/2+(i%2==0?-133:9);
                    var entry=i==3?myself:i<others.Length?others[i]:null;
                    bool leading=entry!=null && entry.amount==item.currentPrice && item.hasBid;
                    var seat=Plate(view,"Agency "+i,x,y,side,124,leading?Theme.Hex(0x423125):Theme.Hex(0x1C2434));
                    if(leading)Ui.Fill(Ui.Shape(seat,"Lead",Shapes.Ring(16,3),Theme.AmberTop).rectTransform);
                    Txt(seat,i==3?"내 기획사":entry?.name??"입찰 대기",22,i==3?Mint:Theme.Ink,12,9,side-24,34,true,true);
                    Txt(seat,entry==null?"—":$"{entry.amount:N0} 원",25,leading?Theme.AmberTop:Theme.Ink,8,43,side-16,40,true,true);
                    Txt(seat,leading?"최고 입찰":entry==null?"": "이전 입찰",18,leading?Theme.AmberTop:Theme.Muted,6,82,side-12,32,false,true);
                }
            }
            else
            {
                Txt(view,item.name,32,Theme.Ink,left,top+height/2-56,side,52,true,true);
                Txt(view,item.hasBid?$"{item.currentPrice:N0} 원":"입찰 없음",26,Theme.AmberTop,left,top+height/2,side,48,true,true);
                Btn(view,"로비로",right,top+height/2-36,side,72,ExchangeBack,1);
            }
            float cell=(w-40)/6;
            for(int i=0;i<6;i++)
            {
                string session=Agency.Sessions[i];
                var stat=item.skills?.FirstOrDefault(value=>value.name==session);
                int rank=stat?.rank??(item.session==session?item.rank:-1);
                var color=session==item.session?Theme.AmberTop:Theme.Ink;
                Txt(view,session,19,Theme.Muted,20+i*cell,h-177,cell,32,false,true);
                Txt(view,rank>=0 && rank<4?Agency.Skills[rank]:"—",22,color,20+i*cell,h-145,cell,32,true,true);
            }
            if(result)
            {
                for(int i=0;i<market.lots.Length;i++)
                {
                    int index=i;
                    float tab=(w-40-12*(market.lots.Length-1))/market.lots.Length;
                    Btn(view,market.lots[i].name,20+i*(tab+12),h-92,tab,70,()=>{
                        selectedLot=index;
                        Go(Page.Exchange);
                    },i==selectedLot?2:0);
                }
                if(Time.realtimeSinceStartup-strikeAt<.85f)DrawGavel(top+height*.55f);
                return;
            }
            for(int i=0;i<market.lots.Length;i++)
            {
                int index=i;
                float tabWidth=(side-12*(market.lots.Length-1))/market.lots.Length;
                Btn(view,market.lots[i].name,left+i*(tabWidth+12),top-4,tabWidth,48,
                    ()=>{selectedLot=index;Go(Page.Exchange);},i==selectedLot?2:0);
            }
            var tray=Plate(view,"Offer",16,h-106,w-32,94,Theme.Hex(0x202939));
            float span=w-32,button=Math.Min(374,span*.38f);
            Txt(tray,item.hasBid?"현재 최고가":"시작가",19,Theme.Muted,18,5,span*.29f,32);
            Txt(tray,$"{item.currentPrice:N0} 원",27,Theme.AmberTop,18,36,span*.29f,48,true);
            string status=marketError!=null?"재연결 중":writingMarket?"입찰 확인 중":item.mine?"내가 최고 입찰 중":
                SecondsLeft==0?"결과 확인 중":!item.CanBid?item.blockedReason:item.outbid?"상위 입찰 발생":"입찰 가능";
            offerStatus=Txt(tray,status,20,item.mine?Mint:Theme.Ink,span*.3f,5,span*.69f-button-14,82,true,true);
            bool ready=item.CanBid && !item.mine && !writingMarket && marketError==null && SecondsLeft>0;
            offerButton=Btn(tray,$"{item.minimumBid:N0} 원 입찰",span-button-12,11,button,72,ready?()=>SubmitOffer(item):null,1);
            offerButton.name="Submit offer";
            if(Time.realtimeSinceStartup<extensionUntil)
                extensionLabel=Txt(view,"+30초",22,Mint,center-60,112,162,30,true,true);
        }
    }
}
