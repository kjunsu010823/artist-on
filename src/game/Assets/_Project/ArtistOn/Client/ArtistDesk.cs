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
        static readonly Color[] Rarity={Theme.Muted,Mint,Lilac,Theme.Amber};
        void Scout()
        {
            Header("영입   /   "+a.artists.Count+"명");
            float feeW=(w-44)/3;
            Btn(view,"일반   "+Cash(a.SearchFee),22,92,feeW-8,68,()=>Search(false,false),2);
            Btn(view,"고급   "+Cash(10*a.SearchFee),22+feeW,92,feeW-8,68,()=>Search(true,false),3);
            Btn(view,"S 발견까지",22+2*feeW,92,feeW-8,68,()=>Search(true,true),1);
            Txt(view,$"일반 계약금 {Cash(a.Signing)}원  ·  고급 계약금 포함  ·  연속 실패 {a.misses}회  ·  운 {a.Luck}",19,Theme.Muted,23,163,w-46,40);
            bool wide=Wide;
            float cw=(w-38)/(wide?5:3),ch=(h-347)/(wide?1:2);
            for(int i=0;i<a.offers.Count;i++)
            {
                var offer=a.offers[i];
                var existing=a.Find(offer.id);
                float x=22+cw*(wide?i:i%3),y=210+(wide?0:i/3)*ch;
                var tile=Plate(view,"Resume "+i,x,y,cw-9,ch-9,Theme.Surface);
                var rim=Ui.Shape(tile,"Potential",Shapes.Ring(16,2.5f),Rarity[offer.grade]);
                Ui.Fill(rim.rectTransform);
                string grade=offer.original==offer.grade?"잠재 "+Grades[offer.grade]:Grades[offer.original]+" → "+Grades[offer.grade]+"  진화";
                Txt(tile,grade,24,Rarity[offer.grade],9,5,cw-27,45,true,true);
                Portraits.Draw(Ui.Place(Ui.Node(tile,"Portrait"),8,55,cw-25,ch-187),Names[offer.id]);
                Txt(tile,Names[offer.id]+"   /   ?",20,Theme.Ink,5,ch-130,cw-19,39,true,true);
                string action=existing==null?"계약":a.Eligible(offer.id,offer.grade)?"재계약":"보유 중";
                Btn(tile,action,12,ch-83,cw-33,60,a.CanSign(offer)?()=>Confirm(Names[offer.id]+"  잠재 "+Grades[offer.grade]+"  ·  "+(a.premium?"추가 비용 없음":Cash(a.Signing)+"원")+"\n이 계약으로 다른 후보는 마감돼요.",()=>{
                    if(!a.Sign(offer)){Notify("계약 조건이 바뀌었어요.");return;}
                    artist=offer.id; focus=a.Find(artist).Room; Done(Names[artist]+" 계약 완료  ·  캐릭터를 눌러 업무를 정하세요.",Page.Home);
                }):null,offer.grade==3?1:2);
                if(reveal)StartCoroutine(Reveal(tile,rim,offer,i));
            }
            reveal=false;
            if(a.offers.Count==0)
            {
                var info=Plate(view,"Scouting",22,216,w-44,h-376,Theme.Surface);
                Txt(info,"다섯 장의 이력서, 한 명의 계약",29,Theme.Ink,14,20,w-72,64,true,true);
                Txt(info,"같은 멤버의 다른 제안이 포함될 수 있어요.\n재계약하면 성장 기록을 유지하고 잠재 한계가 올라가요.\n일반은 최고 "+Grades[a.RegularLimit]+" · 고급은 기획사 S, 스카우터 S와 기획실 Lv.3부터 열려요.",21,Theme.Muted,18,91,w-80,info.rect.height-105,false,true);
            }
            Txt(view,(a.Advanced?$"다음 특별 심사  {a.SChance*100:0.####}%":"고급 탐색 미해금")+(a.lastSearch>0?"    최근 "+a.lastSearch+"묶음":""),19,Mint,22,h-130,w-240,45);
            Btn(view,"로컬 경매",w-199,h-130,172,60,()=>Go(Page.Auction),3);
            Txt(view,"S잠재는 고급과 경매에서 획득해요. 모든 시설 Lv.3에서는 100묶음 안에 확정돼요.",18,Theme.Muted,22,h-63,w-44,46);
        }
        bool reveal;
        System.Collections.IEnumerator Reveal(RectTransform card,Image rim,Resume r,int index)
        {
            rim.color=Rarity[r.original];card.localScale=new Vector3(.01f,1,1);
            yield return new WaitForSecondsRealtime(index*.12f);
            float start=Time.unscaledTime;
            while(card&&Time.unscaledTime-start<.32f)
            {
                card.localScale=new Vector3(Mathf.SmoothStep(.01f,1,(Time.unscaledTime-start)/.32f),1,1);
                yield return null;
            }
            if(card){card.localScale=Vector3.one;rim.color=Rarity[r.grade];}
        }
        void Search(bool high,bool batch)
        {
            long fee=a.SearchFee*(high?10:1);
            long count=batch?Math.Min(a.money/fee,a.Max?100-a.misses:100):1;
            if(high&&!a.Advanced){Notify("기획사와 스카우터 S, 기획실 Lv.3에서 열려요.");return;}
            Confirm((a.offers.Count>0?"현재 후보를 마감해요.\n":"")+(batch?"S 발견 시 중단  ·  최대 "+count+"묶음  ":"다섯 장을 탐색할까요?  ")+Cash(count*fee)+"원",()=>{
                string reason=a.Search(high,batch);if(reason!=""){Notify(reason);return;}
                reveal=true;Done();
            });
        }
        void Auction()
        {
            Header("로컬 경매",Page.Scout);
            long now=Now;
            Txt(view,"가상 경쟁자와 6시간마다 입찰해요. 낙찰 후 72시간 대기해요.",21,Theme.Muted,22,93,w-44,52);
            float width=(w-44)/3, height=h-395;
            for(int i=0;i<3;i++)
            {
                int id=Lot(now,i),slot=i;
                var card=Btn(view,"",22+i*width,162,width-10,height,()=>{lot=slot;Go(Page.Auction);},i==lot?2:0);
                Portraits.Draw(Ui.Place(Ui.Node(card.transform,"Portrait"),8,4,width-26,height-62),Names[id]);
                Txt(card.transform,Names[id]+"    S",23,Theme.Amber,0,height-55,width-10,50,true,true);
            }
            long price=StartingBid+Increment*bidUnits;
            int candidate=Lot(now,lot);
            string status=a.auctionId>=0?Names[a.auctionId]+"  "+Cash(a.bid)+"원 예치 중":a.nextBid>now?"다음 입찰까지 "+Math.Ceiling((a.nextBid-now)/3600d)+"시간":
                a.rank<3?"기획사 S부터 입찰할 수 있어요.":!a.Eligible(candidate,3)?"이미 잠재 S인 멤버예요.":"마감까지 "+Math.Ceiling((21600-now%21600)/60d)+"분";
            Txt(view,status,22,Mint,22,h-222,w-44,53,true);
            Btn(view,"− 5억",22,h-157,136,68,()=>{bidUnits=Math.Max(0,bidUnits-1);Go(Page.Auction);});
            Btn(view,"+ 5억",172,h-157,136,68,()=>{bidUnits=Math.Min(1000,bidUnits+1);Go(Page.Auction);});
            Btn(view,Cash(price)+"원 예치",323,h-157,w-345,68,a.auctionId<0&&a.nextBid<=now&&a.rank==3&&a.Eligible(candidate,3)?
                ()=>Confirm(Names[candidate]+"   "+Cash(price)+"원 입찰할까요?",()=>{string result=a.Bid(candidate,price,Now);Done(result);}):null,1);
            Txt(view,a.settlement==""?"유찰 시 전액 반환해요.":a.settlement,20,Theme.Muted,22,h-75,w-44,52);
        }
    }
}
