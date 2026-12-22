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
        RectTransform awardStamp;
        CanvasGroup impactGroup;
        Image[] flecks;
        const float Contact=.32f;

        void DrawGavel(float centerY,float centerX=-1,float scale=1)
        {
            float x=16,y=0;
            var amber=Theme.AmberTop;
            var impact=Ui.Place(Ui.Node(view,"Gavel strike"),centerX<0?w/2:centerX,centerY,0,0);
            impact.localScale=Vector3.one*scale;
            impactGroup=impact.gameObject.AddComponent<CanvasGroup>();
            impactGroup.blocksRaycasts=false;
            Plate(impact,"Sound block",x-87,y+40,146,15,Theme.Hex(0x804625),7);
            Plate(impact,"Lip",x-87,y+40,146,5,amber,2);
            hammer=Ui.Place(Ui.Node(impact,"Gavel"),x+99,y,1,1);
            Plate(hammer,"Handle",-120,-9,142,18,Theme.Hex(0xCB8B47),8);
            Plate(hammer,"Inlay",-120,-7,138,4,amber,2);
            Plate(hammer,"Head",-154,-37,72,74,Theme.Hex(0x823F25),7);
            Plate(hammer,"Light",-147,-34,12,65,Theme.Hex(0xB96A3D),5);
            foreach(int offset in new[]{-40,28})
                LoungeGold(Plate(hammer,"Brass",-163,offset,90,12,amber,5).GetComponent<Image>(),true);
            Plate(hammer,"Band",-154,-10,72,20,amber,3);
            Plate(hammer,"Shadow",-154,19,72,9,Theme.Hex(0x572918),2);
            Plate(hammer,"Handle cap",12,-11,13,22,amber,5);
            Plate(hammer,"Band shine",-151,-9,66,3,Theme.Hex(0xFFF1C2),1);
            flash=Plate(impact,"Impact",x-16,y+38,16,4,amber,2);
            flash.pivot=new Vector2(.5f,.5f);
            flecks=new Image[20];
            for(int i=0;i<flecks.Length;i++)
            {
                float size=3+i%4;
                var fleck=Plate(impact,"Spark",0,0,size*(i%3==0?3:1),size,amber,1);
                fleck.pivot=new Vector2(.5f,.5f);
                flecks[i]=fleck.GetComponent<Image>();
            }
            Strike(0);
        }

        void Strike(float age)
        {
            float t=Mathf.Clamp01(age/Contact);
            float after=Mathf.Max(0,age-Contact);
            float rebound=16*Mathf.Sin(Mathf.PI*Mathf.Clamp01(after/.22f));
            hammer.localRotation=Quaternion.Euler(0,0,-62*(1-t*t)-rebound);
            impactGroup.alpha=1-Mathf.Clamp01((after-.14f)/.34f);
            flash.localScale=new Vector3(1+28*Mathf.Clamp01(after/.21f),1,1);
            flash.GetComponent<Image>().color=Theme.Alpha(Theme.AmberTop,age<Contact?0:1-Mathf.Clamp01(after/.23f));
            for(int i=0;i<flecks.Length;i++)
            {
                float angle=(i*137.5f+12)*Mathf.Deg2Rad;
                float distance=(95+13*(i%8))*(1-Mathf.Exp(-6*after));
                var spark=flecks[i];
                spark.rectTransform.anchoredPosition=flash.anchoredPosition+
                    new Vector2(Mathf.Cos(angle)*distance,Mathf.Abs(Mathf.Sin(angle))*distance*.79f-145*after*after);
                spark.rectTransform.localRotation=Quaternion.Euler(0,0,angle*Mathf.Rad2Deg+after*110);
                spark.color=Theme.Alpha(i%2==0?AuctionGold:Color.white,age<Contact?0:1);
            }
            if(awardStamp!=null)
            {
                float pop=Mathf.Clamp01(after/.14f);
                awardStamp.localScale=Vector3.one*(pop+.19f*Mathf.Sin(Mathf.PI*pop));
                awardStamp.localRotation=Quaternion.Euler(0,0,6*(1-pop));
            }
            if(age<Contact || struck)return;
            struck=true;
            PlayHallCue(hall==Hall.Result && market.lots[selectedLot].mine?HallCue.Won:HallCue.Gavel);
        }

        void DrawAward(Lot item,float center,float y,float width)
        {
            float span=Mathf.Min(width,396);
            awardStamp=Ui.Place(Ui.Node(view,"Award"),center,y,0,0);
            var stamp=Plate(awardStamp,"Seal",-span/2,-34,span,68,Theme.Hex(0x201B19,.97f),14);
            AuctionGlow(stamp,14,Theme.Alpha(AuctionGold,.5f));
            AuctionRing(stamp,0,14,2,AuctionGold);
            AuctionRing(stamp,5,9,1,Theme.Alpha(AuctionGold,.5f));
            var label=Plate(stamp,"Sold",9,9,78,50,AuctionGold,8);
            Txt(label,"낙찰",25,Theme.Hex(0x342111),0,0,78,50,true,true);
            string winner=item.mine?"내 기획사":string.IsNullOrEmpty(item.winnerName)?"경매 완료":item.winnerName;
            Txt(stamp,winner,26,AuctionWhite,91,5,span-105,58,true,true);
        }

        // Artwork and controls share the same 16:9 reference grid. On a phone in
        // portrait orientation the bidders move below the artwork in two rows.
        static readonly Color AuctionGold=Theme.Hex(0xEFC66E);
        static readonly Color AuctionSub=Theme.Hex(0xA9AAB6);
        static readonly Color AuctionWhite=Theme.Hex(0xF6F2E9);
        static Texture2D hallLight, captionShade, shield, brass, winningLight;

        static Texture2D AuctionTexture(int width,int height,Func<float,float,Color> pixel)
        {
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
            var colors=new Color32[width*height];
            for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)
                    colors[y*width+x]=pixel(x/(width-1f),y/(height-1f));
            texture.SetPixels32(colors);
            texture.Apply(false,true);
            return texture;
        }

        static void PrepareAuctionArt()
        {
            if(hallLight)return;
            hallLight=AuctionTexture(256,144,(x,y)=>{
                float glow=Mathf.Clamp01(1-Vector2.Distance(new Vector2(x,y),new Vector2(.5f,.55f))/.61f);
                float light=Mathf.Clamp01(1-new Vector2((x-.5f)*1.9f,(1-y)*1.25f).magnitude);
                Color ground=Color.Lerp(Theme.Hex(0x121723),Theme.Hex(0x36232D),glow);
                return Color.Lerp(ground,Theme.Hex(0x8B6236),light*.32f);
            });
            captionShade=AuctionTexture(2,96,(_,y)=>Theme.Hex(0x090D16,Mathf.Pow(1-y,1.45f)));
            shield=AuctionTexture(144,158,(x,y)=>{
                float edge=Mathf.Min(y-.32f*Mathf.Abs(x-.5f),1.47f-y-1.24f*Mathf.Abs(x-.5f));
                float value=y*.7f+(1-x)*.3f;
                Color tint=value<.5f ? Color.Lerp(Theme.Hex(0x885A1D),Theme.Hex(0xD2A143),value*2) :
                    Color.Lerp(Theme.Hex(0xD2A143),Theme.Hex(0xFFF0B2),value*2-1);
                return Theme.Alpha(tint,Mathf.Clamp01(edge*118));
            });
            brass=AuctionTexture(128,12,(x,y)=>Color.Lerp(Theme.Hex(0xF5D790),Theme.Hex(0xD3A04A),x*.89f+(1-y)*.11f));
            winningLight=AuctionTexture(128,12,(x,y)=>Color.Lerp(Theme.Hex(0x4C3923),Theme.Hex(0x23202A),x));
        }

        static RectTransform AuctionImage(Transform owner,string title,Texture2D texture,float x,float y,float width,float height)
        {
            var node=Ui.Place(Ui.Node(owner,title),x,y,width,height);
            var graphic=node.gameObject.AddComponent<RawImage>();
            graphic.texture=texture;
            graphic.raycastTarget=false;
            return node;
        }

        static void AuctionRing(RectTransform owner,float inset,int radius,float stroke,Color tint)
        {
            var rim=Ui.Shape(owner,"Edge",Shapes.Ring(radius,stroke),tint);
            rim.raycastTarget=false;
            Ui.Fill(rim.rectTransform);
            rim.rectTransform.offsetMin=Vector2.one*inset;
            rim.rectTransform.offsetMax=-Vector2.one*inset;
        }

        static void AuctionGlow(RectTransform owner,int radius,Color tint)
        {
            var shadow=Ui.Shape(owner.parent,"Light",Shapes.Shadow(radius),tint);
            shadow.raycastTarget=false;
            var rect=owner.rect;
            Ui.Place(shadow,owner.anchoredPosition.x-18,
                -owner.anchoredPosition.y-18,rect.width+36,rect.height+36);
            shadow.transform.SetSiblingIndex(owner.GetSiblingIndex());
        }

        void DrawBidding(Lot item)
        {
            PrepareAuctionArt();
            bool result=hall==Hall.Result;
            bool wide=w>=h;
            float unit=Mathf.Min(w/1280f,h/720f);
            float header=wide?Mathf.Max(76,90*unit):90;
            float footer=wide?Mathf.Max(99,106*unit):186;
            float bottom=h-footer-(wide?21*unit:22);
            float margin=w*.03f;
            float top=header+(wide?Mathf.Max(68,72*unit):96);
            float available=bottom-top-(wide?16*unit:22);
            AuctionImage(view,"Stage",hallLight,0,0,w,h);
            Plate(view,"Header",0,0,w,header,Theme.Hex(0x131823),0);
            Plate(view,"Rule",0,header-1,w,1,Theme.Hex(0x292C35),0);
            float backSize=Mathf.Max(58,header*.6f);
            var back=Btn(view,"‹",margin,(header-backSize)/2,backSize,backSize,ExchangeBack);
            back.name="돌아가기";
            back.GetComponent<Image>().color=Theme.Hex(0x131823);
            back.GetComponentInChildren<Text>().fontSize=36;
            AuctionRing((RectTransform)back.transform,0,14,2,Theme.Hex(0x3B3E48));
            float titleX=margin+backSize+20;
            float titleWidth=wide?Mathf.Max(184,222*unit):194;
            Txt(view,"라이브 영입 경매",wide?30:25,AuctionWhite,titleX,0,titleWidth,header,true);
            if(!result)
            {
                float mark=titleX+titleWidth+4;
                Ui.Place(Ui.Shape(view,"Live",Shapes.Circle,Theme.Hex(0xFF9466),Image.Type.Simple),mark,header/2-5,10,10);
                Txt(view,"LIVE",17,Theme.Hex(0xFFAD83),mark+17,0,58,header,true);
                Txt(view,$"참여 {market.participantCount:N0}명",20,Mint,margin,header,150,top-header,true);
            }
            Txt(view,$"{(market.budgetRequired && market.Open?"경매 가능":"보유")} {market.currency:N0}원",wide?23:20,Theme.Hex(0xF4CE81),w*.61f,0,w*.36f,header,true)
                .alignment=TextAnchor.MiddleRight;
            if(result)
                Txt(view,item.mine?(market.budgetRequired?"낙찰  ·  우편함에서 수령":"낙찰  ·  온라인 영입 완료"):item.hasBid?"낙찰 완료":"유찰",32,AuctionGold,0,header,w,top-header,true,true);
            else DrawPriceClock(header,top);

            float seatH=wide?Mathf.Clamp(118*unit,108,available*.30f):97;
            float gap=wide?16*unit:12;
            float artH=wide?available:Mathf.Min(available-2*seatH-36,w*.99f);
            float artW=wide?Mathf.Min(w*.36f,artH*1.16f):Mathf.Min(w*.78f,artH*.92f);
            float artY=wide?top:top+(available-artH-2*seatH-gap-22)*.5f;
            DrawSpotlight(item,artW,artH,artY);
            float seatW=wide?w*.226f:(w-2*margin-gap)/2;
            float seatY=wide?top+(available-2*seatH-gap)/2:artY+artH+22;
            var rivals=(item.bidders??Array.Empty<Bidder>()).Where(b=>!b.mine).Take(3).ToArray();
            var myself=item.bidders?.FirstOrDefault(b=>b.mine);
            if(!result)
            {
                for(int i=0;i<4;i++)
                {
                    var entry=i==3?myself:i<rivals.Length?rivals[i]:null;
                    float x=i<2?margin:w-margin-seatW;
                    DrawAgencySeat(item,entry,i,x,seatY+(i%2)*(seatH+gap),seatW,seatH);
                }
                DrawOfferBar(item,rivals.FirstOrDefault(),margin,bottom,footer,wide);
            }
            else
            {
                float awardY=wide?top+available*.50f:seatY+88;
                float textY=item.hasBid?awardY+38:awardY-32;
                float sideY=wide?top+available/2-54:seatY+61;
                Txt(view,item.hasBid?"최종 낙찰가":"입찰 없음",23,AuctionSub,margin,textY,seatW,44,true,true);
                Txt(view,item.hasBid?$"{item.currentPrice:N0}원":"—",36,AuctionGold,margin,textY+44,seatW,60,true,true);
                if(market.Open)
                    Txt(view,"다음 순서\n"+market.lots[market.ActiveIndex].name,29,AuctionWhite,w-margin-seatW,sideY,seatW,106,true,true);
                else if(item.mine && market.budgetRequired)Btn(view,"우편함",w-margin-seatW,sideY+17,seatW,74,OpenAuctionMail,1);
                else Btn(view,"로비로",w-margin-seatW,sideY+17,seatW,74,ExchangeBack,1);
                if(market.Open)
                    Txt(view,"잠시 후 다음 경매가 시작돼요",25,AuctionGold,0,bottom,w,footer,true,true);
                else
                {
                    float tab=(w-2*margin-12*(market.lots.Length-1))/market.lots.Length;
                    for(int i=0;i<market.lots.Length;i++)
                    {
                        int index=i;
                        Btn(view,market.lots[i].name,margin+i*(tab+12),bottom+(footer-74)/2,tab,74,
                            ()=>{liveAward=false;selectedLot=index;showingSkills=false;Go(Page.Exchange);},i==selectedLot?2:0);
                    }
                }
                if(item.status=="SOLD")
                {
                    float center=margin+seatW/2;
                    DrawAward(item,center,awardY,seatW);
                    if(liveAward && !struck)
                    {
                        float scale=wide?Mathf.Min(.95f,seatW/264,available/460):.68f;
                        DrawGavel(awardY-34-40*scale,center,scale);
                    }
                }
            }
        }
        void DrawPriceClock(float header,float top)
        {
            float y=(header+top)/2;
            trackWidth=Mathf.Min(w*.18f,245);
            float start=(w-trackWidth-188)/2;
            clockHalo=Plate(view,"Urgent clock",start-21,y-25,206,50,Color.clear,15).GetComponent<Image>();
            clockCaption=Txt(view,"마감까지",18,AuctionSub,start-14,y-21,80,42,true,true);
            countdown=Txt(view,"",36,AuctionGold,start+74,y-27,104,54,true,true);
            countdown.rectTransform.pivot=new Vector2(.5f,.5f);
            countdown.rectTransform.anchoredPosition=new Vector2(start+126,-y);
            Plate(view,"Time track",start+188,y-5,trackWidth,10,Theme.Hex(0x39313A),5);
            timeFill=AuctionImage(view,"Remaining",brass,start+188,y-5,trackWidth,10);
            string round=$"{selectedLot+1} / {market.lots.Length}";
            Txt(view,round,20,AuctionSub,w*.79f,header,w*.18f,top-header,true).alignment=TextAnchor.MiddleRight;
            if(Time.realtimeSinceStartup<extensionUntil)
                extensionLabel=Txt(view,market.rollingMode?"20초 초기화":"+30초",18,Mint,start+188,y+5,trackWidth,28,true,true);
        }

        void DrawSpotlight(Lot item,float width,float height,float y)
        {
            float left=(w-width)/2;
            bool golden=item.potentialGrade=="S";
            var rim=golden?Theme.Hex(0xE8BA59):Theme.Hex(0xB1BBD1);
            var frame=Plate(view,"Portrait",left,y,width,height,Theme.Hex(0x151825),16);
            AuctionGlow(frame,16,Theme.Alpha(rim,.46f));
            AuctionRing(frame,-5,21,6,Theme.Alpha(rim,.24f));
            string resource=item.name switch {"반박"=>"banbak","강다온"=>"daon",_=>null};
            if(resource!=null)
            {
                var face=Ui.Fill(Ui.Node(frame,item.name)).gameObject.AddComponent<Picture>();
                face.Texture=Resources.Load<Texture2D>("Portraits/"+resource);
                face.FocusY=item.name=="반박"?.775f:.855f;
                face.Radius=16;
                face.raycastTarget=false;
            }
            else Ui.Icon(frame,"user",110,AuctionSub,width/2-55,height/2-84);
            AuctionImage(frame,"Shade",captionShade,3,height*.53f,width-6,height*.47f-3);
            AuctionRing(frame,0,16,4,rim);
            AuctionRing(frame,9,9,1.6f,Theme.Hex(0xF8DB99,.63f));
            float emblem=Mathf.Min(78,width*.16f);
            var badge=AuctionImage(frame,"Grade",shield,13,13,emblem,emblem*1.08f);
            Txt(badge,item.potentialGrade,(int)(emblem*.7f),Theme.Hex(0x30200F),0,0,emblem,emblem,true,true);
            float title=Mathf.Min(56,width*.126f);
            Txt(frame,item.name,(int)title,AuctionWhite,22,height-title*1.45f-45,width-44,title*1.55f,true);
            string role=item.name switch {"반박"=>"BANBAK   ·   HIP-HOP","강다온"=>"DAON   ·   BASS",_=>item.session};
            Txt(frame,role,19,Theme.Hex(0xF6D198),23,height-48,width-46,33,true);
            if(showingSkills)
            {
                var info=Plate(frame,"Sessions",6,6,width-12,height-12,Theme.Hex(0x111622,.96f),12);
                float row=(height-40)/7;
                Txt(info,item.name+"   ·   "+item.session,24,AuctionGold,16,9,width-44,row,true,true);
                for(int i=0;i<6;i++)
                {
                    string session=Agency.Sessions[i];
                    int rank=item.skills?.FirstOrDefault(value=>value.name==session)?.rank??(item.session==session?item.rank:-1);
                    float at=9+(i+1)*row;
                    Txt(info,session,21,AuctionWhite,22,at,width*.5f,row,true);
                    Txt(info,rank>=0 && rank<4?Agency.Skills[rank]:"—",21,item.session==session?AuctionGold:AuctionSub,
                        width*.5f,at,width*.5f-35,row,true).alignment=TextAnchor.MiddleRight;
                }
            }
            Ui.Touch(Ui.Fill(Ui.Node(frame,"Session details")),()=>{showingSkills=!showingSkills;Go(Page.Exchange);});
        }

        void DrawAgencySeat(Lot item,Bidder bidder,int index,float x,float y,float width,float height)
        {
            bool mine=index==3;
            bool leading=bidder!=null && item.hasBid && bidder.amount==item.currentPrice;
            var seat=Plate(view,"Agency "+index,x,y,width,height,Theme.Hex(0x1A2030),13);
            if(leading)
            {
                AuctionGlow(seat,13,Theme.Hex(0xD2A04C,.26f));
                seat.gameObject.AddComponent<Mask>().showMaskGraphic=true;
                AuctionImage(seat,"Leader",winningLight,0,0,width,height);
            }
            AuctionRing(seat,0,13,leading?2:1.5f,leading?Theme.Hex(0xF5C773):Theme.Hex(0x363C4B));
            float diameter=Mathf.Min(height*.52f,width*.21f);
            var tint=mine?Theme.Hex(0x273951):leading?Theme.Hex(0xC49548):
                index==2?Theme.Hex(0x57394E):Theme.Hex(0x305851);
            var circle=Ui.Place(Ui.Shape(seat,"Agency mark",Shapes.Circle,tint,Image.Type.Simple),12,(height-diameter)/2,diameter,diameter);
            if(mine)AuctionRing(circle,0,(int)(diameter/2),1,Theme.Hex(0x7594B9));
            string agency=mine?"내 기획사":bidder?.name??"입찰 대기";
            string mark=agency switch {"루나 엔터"=>"L","모노 레코드"=>"M","바이브 뮤직"=>"V","내 기획사"=>"A",
                "입찰 대기"=>"·",_=>agency.Length>0?agency.Substring(0,1):"·"};
            var ink=mine?Theme.Hex(0xB8D9F9):leading?Theme.Hex(0x251A11):
                index==2?Theme.Hex(0xEDBFE4):Theme.Hex(0xB4EFE1);
            Txt(circle,mark,(int)(diameter*.52f),ink,0,0,diameter,diameter,true,true);
            float at=diameter+26,span=width-at-10;
            var name=Txt(seat,agency,22,AuctionWhite,at,height*.08f,span,height*.31f,true);
            name.horizontalOverflow=HorizontalWrapMode.Wrap;
            name.verticalOverflow=VerticalWrapMode.Truncate;
            Txt(seat,leading?"최고 입찰":mine?"나의 제안":bidder==null?"":"입찰",17,AuctionSub,at,height*.39f,span,height*.23f);
            Txt(seat,bidder==null?(mine?"대기":""):$"{bidder.amount:N0}원",24,AuctionWhite,at,height*.61f,span,height*.32f,true);
        }

        void DrawOfferBar(Lot item,Bidder rival,float x,float y,float height,bool wide)
        {
            float width=w-2*x;
            var bar=Plate(view,"Offer",x,y,width,height,Theme.Hex(0x151B27),15);
            AuctionRing(bar,0,15,1.5f,Theme.Hex(0x42444E));
            float left=wide?width*.31f:width*.43f;
            float line=wide?height:94;
            Txt(bar,item.hasBid?"현재 최고 입찰가":"시작가",18,AuctionSub,21,9,left-22,line*.33f);
            Txt(bar,$"{item.currentPrice:N0}원",wide && w>1050?42:34,AuctionGold,20,line*.36f,left-20,line*.55f,true);
            float right=wide?Mathf.Min(width*.675f,width-269):width-12;
            bool spectator=market.rollingMode && market.lots.Any(l=>l.status=="SOLD" && l.mine);
            string leader=item.mine?"내 기획사":rival?.name;
            string status=marketError!=null?"재연결 중":writingMarket?"입찰 확인 중":
                spectator?"이번 회차 영입 완료":passed?"이번 입찰 포기":item.hasBid && !string.IsNullOrEmpty(leader)?leader+" 최고 입찰 중":"첫 입찰을 기다려요";
            offerStatus=Txt(bar,status,20,AuctionGold,left,10,right-left,line*.44f,true,true);
            string note=spectator?"남은 경매는 관전할 수 있어요.":passed?(selectedLot+1<market.lots.Length?"다음 후보가 자동으로 이어져요":"복귀하면 다시 입찰할 수 있어요"):showingSkills?"카드를 눌러 돌아가기":
                item.mine?(market.rollingMode?"새 입찰 대기 · 최고가":$"연장 {market.extendCount}/5  ·  마감 대기"):
                !item.CanBid?item.blockedReason:
                item.hasBid?$"{(market.rollingMode?"다음 호가":"추천 인상액")}  +{item.minimumBid-item.currentPrice:N0}원":"시작가로 첫 입찰";
            Txt(bar,note,17,AuctionSub,left,line*.52f,right-left,line*.32f,false,true);
            bool ready=!spectator && item.CanBid && !item.mine && !writingMarket && marketError==null && SecondsLeft>0 && !passed && !showingSkills;
            float start=wide?right+10:14;
            float buttonH=wide?Mathf.Max(62,height*.62f):75;
            float by=wide?(height-buttonH)/2:height-buttonH-13;
            float passW=wide?Mathf.Max(76,width*.063f):width*.26f;
            if(!spectator)
            {
                var skip=Btn(bar,passed?"복귀":"포기",start,by,passW,buttonH,
                    item.mine || writingMarket?null:()=>{passed=!passed;Go(Page.Exchange);});
                AuctionRing((RectTransform)skip.transform,0,14,2,Theme.Hex(0x3C4454));
                start+=passW+12;
            }
            float bidW=width-start-17;
            offerButton=Btn(bar,spectator?"관전 중":item.mine?"최고 입찰 중":$"{item.minimumBid:N0}원 입찰",start,by,bidW,buttonH,
                ready?()=>SubmitOffer(item):null,1);
            offerButton.name="Submit offer";
            if(ready)
            {
                var button=(RectTransform)offerButton.transform;
                button.gameObject.AddComponent<Mask>().showMaskGraphic=true;
                var fill=AuctionImage(button,"Brass",brass,0,0,bidW,buttonH);
                fill.SetAsFirstSibling();
                AuctionRing(button,0,15,2,Theme.Hex(0xFFE3A0));
                offerButton.GetComponentInChildren<Text>().fontSize=24;
            }
        }
    }
}
