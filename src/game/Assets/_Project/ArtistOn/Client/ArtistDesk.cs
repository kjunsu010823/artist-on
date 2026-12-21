using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        // Avoid depending on static field initialisation order between partial files.
        static readonly Color[] Rarity={Theme.Muted,Theme.Teal,Theme.Rnb,Theme.AmberTop};

        // Compact only when the unit divides exactly. 102,400,000 must not look like 102,000,000.
        static string OfferCost(long amount)
        {
            if(amount>=100000000 && amount%100000000==0)return Cash(amount);
            if(amount>=10000 && amount%10000==0)return (amount/10000).ToString("N0")+"만";
            return amount.ToString("N0");
        }

        void Scout()
        {
            Header("아티스트 영입   ·   "+a.artists.Count+"명");
            bool offers=a.offers.Count!=0;
            string lead=offers?"계약할 후보를 골라 주세요":"이력서 5장 중 한 명과 계약해요";
            string hint=offers ? a.premium?"계약금 포함":"계약금 "+OfferCost(a.Signing)+" 원" :
                "같은 멤버도 잠재 등급이 다를 수 있어요.";
            Txt(view,lead,26,Theme.Ink,Pad,91,w-252,42,true);
            Txt(view,hint,21,Theme.Muted,Pad,133,w-252,34);
            Btn(view,"모의 경매  ›",w-Pad-184,92,184,74,()=>Go(Page.Auction));
            if(offers) ScoutOffers();
            else ScoutOptions();
            reveal=false;
        }

        void ScoutOptions()
        {
            bool side=w>=1000;
            const float top=192,gap=16;
            float span=w-2*Pad;
            float width=side?(span-gap)/2:span;
            float height=side?h-top-110:(h-top-110-gap)/2;
            for(int i=0;i<2;i++)
            {
                bool high=i==1,locked=high&&!a.Advanced;
                var tile=Plate(view,high?"Advanced":"Regular",Pad+(side?i*(width+gap):0),
                    top+(side?0:i*(height+gap)),width,height,Theme.Surface,20);
                float x=24,inner=width-2*x,y=(height-174)*.38f;
                Ui.Icon(tile,locked?"lock":high?"star":"users",32,locked?Theme.Muted:Mint,x,y+5);
                Txt(tile,high?"고급 탐색":"일반 탐색",28,Theme.Ink,x+46,y,inner*.50f-46,42,true);
                string cost=OfferCost(a.SearchFee*(high?10:1))+" 원";
                Txt(tile,cost,28,Theme.Ink,x+inner*.50f,y,inner*.5f,42,true).alignment=TextAnchor.MiddleRight;
                string detail=high ? locked?"기획사 S, 스카우터 S, 기획실 Lv.3 필요":"잠재 S까지  ·  계약금 포함" :
                    "잠재 "+Grades[a.RegularLimit]+"까지  ·  계약금 "+OfferCost(a.Signing)+" 원 별도";
                Txt(tile,detail,22,Theme.Muted,x,y+48,inner,44);
                float row=height-y-76;
                if(high && !locked)
                {
                    float half=(inner-12)/2;
                    Btn(tile,"고급 탐색",x,row,half,76,()=>Search(true,false),2);
                    Btn(tile,"S까지 연속 탐색",x+half+12,row,half,76,()=>Search(true,true));
                }
                else Btn(tile,locked?"고급 탐색 잠김":"일반 탐색",x,row,inner,76,locked?null:()=>Search(false,false),1);
            }
            Txt(view,"재계약하면 기존 성장 기록을 유지하고 잠재 등급을 높여요.",21,Theme.Ink,
                Pad,h-98,span,40,false,true);
            ScoutSummary(h-58);
        }

        void ScoutSummary(float y)
        {
            string message=a.Advanced ? $"다음 S 확률 {a.SChance*100:0.####}%   ·   연속 실패 {a.misses}회   ·   운 {a.Luck}" +
                (a.lastSearch>0?$"   ·   최근 {a.lastSearch}묶음":"") : "고급 탐색과 모의 경매에서 잠재 S를 만날 수 있어요.";
            if(a.Max && a.Advanced)message+="   ·   100회 안에 S 확정";
            Txt(view,message,20,Theme.Muted,Pad,y,w-2*Pad,38,false,true);
        }

        void ScoutOffers()
        {
            bool rows=w<920;
            float span=w-2*Pad,gap=12,available=h-334;
            float cw=rows?span:(span-4*gap)/5, ch=rows?(available-4*gap)/5:available;
            for(int i=0;i<a.offers.Count;i++)
            {
                var offer=a.offers[i];
                var existing=a.Find(offer.id);
                float x=Pad+(rows?0:i*(cw+gap)),y=184+(rows?i*(ch+gap):0);
                var tile=Plate(view,"Resume "+i,x,y,cw,ch,Theme.Surface,16);
                string grade=offer.original==offer.grade?"잠재 "+Grades[offer.grade]:"잠재 "+Grades[offer.original]+" → "+Grades[offer.grade];
                float artWidth=rows?Mathf.Min(195,ch*.94f):cw-16;
                var art=Ui.Portrait(tile,Portraits.Find(Names[offer.id]));
                Ui.Place(art,8,8,artWidth,rows?ch-16:ch-168);
                PotentialRim(art,offer.grade);
                float tx=rows?artWidth+30:10,tw=rows?cw-tx-220:cw-20,ty=rows?ch/2-34:ch-156;
                Txt(tile,Names[offer.id],22,Theme.Ink,tx,ty,tw,34,true,!rows);
                var label=Txt(tile,grade,21,Rarity[offer.grade],tx,ty+34,tw,33,true,!rows);
                string action=existing==null?"계약":a.Eligible(offer.id,offer.grade)?"재계약":"보유 중";
                float buttonHeight=Mathf.Min(76,ch-8);
                Btn(tile,action,rows?cw-194:12,rows?(ch-buttonHeight)/2:ch-84,rows?176:cw-24,buttonHeight,a.CanSign(offer)?()=>Confirm(Names[offer.id]+"  잠재 "+Grades[offer.grade]+"  ·  "+(a.premium?"추가 비용 없음":OfferCost(a.Signing)+"원")+"\n이 계약으로 다른 후보는 마감돼요.",()=>{
                    if(!a.Sign(offer)){Notify("계약 조건이 바뀌었어요.");return;}
                    artist=offer.id; focus=a.Find(artist).Room; Done(Names[artist]+" 계약 완료  ·  캐릭터를 눌러 업무를 정하세요.",Page.Home);
                }):null,offer.grade==3?1:2);
                if(reveal)StartCoroutine(Reveal(tile,label,offer,i));
            }
            bool mustSign=a.offers.Any(o=>o.grade==3 && a.Eligible(o.id,3));
            if(mustSign)
                Txt(view,"새 후보를 찾으려면 잠재 S 후보와 먼저 계약하세요.",22,Theme.AmberTop,Pad,h-136,span,72,true,true);
            else
            {
                float width=(span-24)/3;
                Btn(view,"일반  "+OfferCost(a.SearchFee)+" 원",Pad,h-134,width,72,()=>Search(false,false));
                Btn(view,a.Advanced?"고급  "+OfferCost(10*a.SearchFee)+" 원":"고급 탐색 잠김",Pad+width+12,h-134,width,72,()=>Search(true,false));
                Btn(view,"S까지 연속 탐색",Pad+2*(width+12),h-134,width,72,a.Advanced?()=>Search(true,true):null);
            }
            ScoutSummary(h-52);
        }
        bool reveal;
        System.Collections.IEnumerator Reveal(RectTransform card,Text grade,Resume r,int index)
        {
            grade.color=Rarity[r.original];card.localScale=new Vector3(.01f,1,1);
            yield return new WaitForSecondsRealtime(index*.12f);
            float start=Time.unscaledTime;
            while(card&&Time.unscaledTime-start<.32f)
            {
                card.localScale=new Vector3(Mathf.SmoothStep(.01f,1,(Time.unscaledTime-start)/.32f),1,1);
                yield return null;
            }
            if(card){card.localScale=Vector3.one;grade.color=Rarity[r.grade];}
        }
        void Search(bool high,bool batch)
        {
            long fee=a.SearchFee*(high?10:1);
            long count=batch?Math.Min(a.money/fee,a.Max?100-a.misses:100):1;
            if(high&&!a.Advanced){Notify("기획사와 스카우터 S, 기획실 Lv.3에서 열려요.");return;}
            if(count<=0){Notify("탐색 비용이 부족해요.");return;}
            Confirm((a.offers.Count>0?"현재 후보를 마감해요.\n":"")+(batch?"S 발견 시 중단  ·  최대 "+count+"묶음  ":"다섯 장을 탐색할까요?  ")+OfferCost(count*fee)+"원",()=>{
                string reason=a.Search(high,batch);if(reason!=""){Notify(reason);return;}
                reveal=true;Done();
            });
        }
        void Auction()
        {
            Header("모의 경매",auctionOrigin);
            long now=Now;
            const long round=6*3600;
            long close=(now/round+1)*round;
            bool held=a.auctionId>=0,cooling=a.nextBid>now;
            int candidate=held?a.auctionId:Lot(now,lot);
            string gate=cooling?$"{DateTimeOffset.FromUnixTimeSeconds(a.nextBid).ToLocalTime():M월 d일 HH:mm}부터 입찰 가능":
                a.rank!=3?"기획사 S부터 입찰 가능":a.Touring?"시설 안내를 먼저 마쳐 주세요":
                !a.Eligible(candidate,3)?"이미 잠재 S인 멤버예요":"";
            bool locked=!held && gate!="";
            long price=held?a.bid:locked?StartingBid:StartingBid+Increment*bidUnits;
            bool shortfall=!held && !locked && price>a.money;
            string sum=OfferCost(price)+" 원";
            float span=w-2*Pad;
            bool split=w>=900, rows=split?w<1200:h>=1100;
            const float gap=16,top=156;
            float available=h-top-Pad;
            float pw=split?Mathf.Clamp(w*.35f,420,560):span;
            float ph=split?available:Mathf.Clamp(h*.39f,320,548);
            float left=split?span-pw-gap:span, height=split?available:available-ph-gap;
            float cw=rows?left:(left-2*gap)/3,ch=rows?(height-2*gap)/3:height;
            Txt(view,"잠재 S 후보",26,Theme.Ink,Pad,92,174,44,true);
            Txt(view,"비공개 입찰  ·  6시간마다 교체",20,Theme.Muted,Pad+155,92,span-345,44);
            var end=DateTimeOffset.FromUnixTimeSeconds(close).ToLocalTime();
            Ui.Icon(view,"clock",26,Mint,w-Pad-150,101);
            Txt(view,$"{end:HH:mm} 마감",24,Mint,w-Pad-138,92,138,44,true).alignment=TextAnchor.MiddleRight;
            for(int i=0;i<3;i++)
            {
                int id=Lot(now,i),slot=i;
                bool selected=id==candidate;
                float x=Pad+(rows?0:i*(cw+gap)),y=top+(rows?i*(ch+gap):0);
                var card=Plate(view,"Candidate "+slot,x,y,cw,ch,selected?Theme.Raised:Theme.Surface);
                float artWidth=rows?Mathf.Min(ch*.92f,234):Mathf.Min(cw-20,(ch-112)*1.36f);
                PotentialRim(Ui.Place(Ui.Portrait(card,Portraits.Find(Names[id])),rows?10:(cw-artWidth)*.5f,10,artWidth,rows?ch-20:ch-112),3);
                float tx=rows?artWidth+40:8,tw=rows?cw-tx-76:cw-16,ty=rows?ch/2-41:ch-94;
                Txt(card,Names[id],26,Theme.Ink,tx,ty,tw,42,true,!rows);
                var current=a.Find(id);
                string potential=current==null?"신규 영입":current.potential==3?"잠재 S 보유":"잠재 "+Grades[current.potential]+" → S";
                Txt(card,potential,21,selected?Theme.AmberTop:Theme.Muted,tx,ty+42,tw,34,false,!rows);
                if(selected)
                {
                    Ui.Fill(Ui.Shape(card,"Selected",Shapes.Ring(16,3),Theme.Amber).rectTransform);
                    var mark=Plate(card,"Selected mark",cw-60,rows?ch/2-20:20,40,40,Theme.Amber,20);
                    Ui.Icon(mark,"check",26,Theme.AmberInk,7,7);
                }
                if(!held && !selected)
                    Ui.Touch(Ui.Fill(Ui.Node(card,"Select "+slot)),()=>{lot=slot;Go(Page.Auction);});
            }

            var panel=Plate(view,"My bid",split?w-Pad-pw:Pad,h-Pad-ph,pw,ph,Theme.Surface,20);
            bool compact=ph<490;
            const float pad=22;
            float inner=pw-pad*2;
            string heading=Names[candidate]+(held?"  예치 중":locked?"  시작가":"  입찰 금액");
            Txt(panel,heading,26,Theme.Ink,pad,compact?12:26,inner-156,44,true);
            if(!locked)Txt(panel,"시작가 "+OfferCost(StartingBid)+" 원",20,Theme.Muted,pw-pad-156,compact?12:26,156,44)
                .alignment=TextAnchor.MiddleRight;
            float controls=compact?64:ph*.2f;

            if(!held && !locked)
            {
                Btn(panel,"− "+OfferCost(Increment),pad,controls,94,76,bidUnits>0 ? ()=>{bidUnits--;Go(Page.Auction);}:null);
                Btn(panel,"+ "+OfferCost(Increment),pw-pad-94,controls,94,76,bidUnits<1000 ? ()=>{bidUnits++;Go(Page.Auction);}:null);
            }
            Txt(panel,sum,34,held?Mint:Theme.Ink,pad+98,controls,inner-196,76,true,true);
            float line=controls+84;
            string balance=held?"입찰 마감 후 결과를 알려드려요.":locked?gate:shortfall?
                "부족한 금액   "+OfferCost(price-a.money)+" 원":"예치 후 잔액   "+OfferCost(a.money-price)+" 원";
            Txt(panel,balance,locked?23:21,locked?Theme.AmberTop:shortfall?Theme.Coral:Mint,pad,line,inner,36,locked,true);
            string terms=String.IsNullOrEmpty(a.settlement)?"유찰 시 전액 환불  ·  낙찰 후 72시간 대기":a.settlement;
            if(!compact)
            {
                Plate(panel,"Divider",pad,line+58,inner,2,Theme.Line,0);
                Txt(panel,"회차마다 가상 경쟁자와 한 번 입찰해요.",21,Theme.Ink,pad,line+78,inner,40,false,true);
            }
            float button=ph-(compact?94:106);
            Txt(panel,terms,20,Theme.Muted,pad,button-(compact?40:66),inner,36,false,true);
            string caption=held?"입찰 완료":locked?cooling?"낙찰 후 72시간 대기":"입찰 잠김":
                shortfall?"잔액 부족":Names[candidate]+" 입찰하기";
            Btn(panel,caption,pad,button,inner,78,held || locked || shortfall?null:
                ()=>Confirm(Names[candidate]+" 입찰에 "+sum+"을 예치할까요?\n유찰되면 전액 돌려받아요.",()=>{
                    long timestamp=Now;
                    if(timestamp>=close){Go(Page.Auction);Notify("새 경매가 시작됐어요. 후보를 다시 선택하세요.");return;}
                    string result=a.Bid(candidate,price,timestamp);
                    Done(result);
                }),1);
        }
    }
}
