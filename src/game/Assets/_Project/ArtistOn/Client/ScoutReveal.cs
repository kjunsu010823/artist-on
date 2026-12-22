using System;
using System.Collections.Generic;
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
        ScoutDraw scoutDraw;
        enum ScoutPhase { Deal, Wait, Rims, Rise, Flip, Result }

        // 抽取和保存由 Search 完成。重建画面只重绑控件，不能重抽或重复扣款。
        sealed class ScoutDraw
        {
            internal const float Stagger=.135f, Entry=.285f, FlipTime=.35f, Pulse=.53f;
            internal readonly Resume[] offers;
            internal readonly bool[] opened;
            internal readonly float dealt,rims,rise,ready;
            internal float time,flipStart;
            internal int turning=-1,count;
            internal ScoutCard[] cards;
            internal RectTransform actions;
            internal Button skip;
            internal Text title,progress,cost;
            internal ScoutPhase shown=(ScoutPhase)(-1);
            internal bool hasChoice,affordable;

            internal ScoutDraw(List<Resume> source,bool saved)
            {
                offers=source.ToArray();
                opened=new bool[offers.Length];
                dealt=Entry+(offers.Length-1)*Stagger;
                rims=dealt+1;
                rise=rims+1;
                ready=(offers.Any(o=>o.grade>o.original)?rise:rims)+Pulse;
                if(saved)Complete();
            }
            internal ScoutPhase Phase=>count==offers.Length?ScoutPhase.Result:
                time>=ready?ScoutPhase.Flip:time>=rise?ScoutPhase.Rise:
                time>=rims?ScoutPhase.Rims:time>=dealt?ScoutPhase.Wait:ScoutPhase.Deal;
            internal void Complete()
            {
                Array.Fill(opened,true);
                count=offers.Length;
                turning=-1;
                time=Mathf.Max(time,ready+Pulse);
            }
            internal void Advance(float seconds)
            {
                time+=seconds;
                if(turning<0 || time-flipStart<FlipTime)return;
                opened[turning]=true;
                turning=-1;
                count++;
                shown=(ScoutPhase)(-1);
            }
        }

        void ScoutOffers()
        {
            if(scoutDraw==null || !scoutDraw.offers.SequenceEqual(a.offers))
                scoutDraw=new ScoutDraw(a.offers,true);
            var draw=scoutDraw;
            draw.shown=(ScoutPhase)(-1);
            draw.title=Txt(view,"",25,Theme.Ink,Pad,95,w-246,42,true);
            string cost=a.premium?"고급 탐색   ·   계약금 포함":"일반 탐색   ·   계약금 "+OfferCost(a.Signing)+" 원";
            draw.cost=Txt(view,cost,21,Theme.Muted,Pad,136,w-246,32);
            Btn(view,"경매장  ›",w-Pad-174,94,174,70,()=>Go(Page.Exchange));

            float top=174,bottom=h-147;
            var stage=Plate(view,"Scout stage",0,top,w,bottom-top,Color.white,0);
            var sky=stage.gameObject.AddComponent<VerticalGradient>();
            sky.Top=Theme.Hex(0x1F2C48);sky.Bottom=Theme.Hex(0x101A30);
            var auraLayer=Ui.Isolate(Ui.Fill(Ui.Node(stage,"Backlights")));
            int total=draw.offers.Length;
            int cols=h>w*1.11f?3:5;
            int rows=(total+cols-1)/cols;
            float gap=Mathf.Clamp(w*.024f,15,32);
            float maxHeight=(bottom-top-98-(rows-1)*84)/rows;
            float cw=Math.Min((w-2*gap*1.45f-(cols-1)*gap)/cols,maxHeight*.81f);
            float ch=Math.Min(maxHeight,cw<156?cw*1.97f:cw*1.62f);
            float y=(bottom-top-rows*ch-(rows-1)*84)*.5f+8;
            draw.cards=new ScoutCard[total];
            for(int i=0;i<total;i++)
            {
                int row=i/cols,n=Math.Min(cols,total-row*cols);
                float x=(w-n*cw-(n-1)*gap)*.5f+(i%cols)*(cw+gap);
                draw.cards[i]=BuildScoutCard(stage,auraLayer,i,x,y+row*(ch+84),cw,ch);
            }
            draw.progress=Txt(view,"",23,Mint,Pad,h-134,w-270,74,true);
            draw.skip=Btn(view,"결과 보기  ››",w-234,h-134,212,74,()=>{
                if(draw!=scoutDraw || draw.Phase==ScoutPhase.Result)return;
                draw.Complete();
                TickScout(0);
            },2);
            draw.skip.name="결과 보기";
            draw.actions=Ui.Fill(Ui.Node(view,"Scout actions"));
            ScoutActions(draw.actions);
            draw.actions.gameObject.SetActive(false);
            ScoutSummary(draw.actions,h-52);
            RefreshScoutChoices();
            TickScout(0);
        }

        void ScoutActions(RectTransform parent)
        {
            float span=w-2*Pad;
            float width=(span-12)/2;
            Btn(parent,"영입 포기",Pad,h-134,width,72,ConfirmScoutAbandon);
            Btn(parent,"다시 뽑기",Pad+width+12,h-134,width,72,()=>Search(a.premium,false,true),2);
        }

        void ConfirmScoutAbandon()
        {
            long refund=a.ScoutAbandonRefund;
            string message=refund>0?"탐색비 50% 환급  +"+OfferCost(refund)+"원":"추가 환급 금액이 없어요.";
            Confirm("현재 후보의 영입을 포기할까요?\n"+message,()=>{
                if(!a.AbandonScout())return;
                scoutDraw=null;
                Done(refund>0?"탐색비 50% 환급  +"+OfferCost(refund)+"원":"영입을 마감했어요.");
            });
        }

        void RefreshScoutChoices()
        {
            var d=scoutDraw;
            d.affordable=a.premium || a.money>=a.Signing;
            d.hasChoice=false;
            for(int i=0;i<d.cards.Length;i++)
            {
                var r=d.offers[i];
                var card=d.cards[i];
                var owned=a.Find(r.id);
                card.eligible=a.Eligible(r.id,r.grade);
                d.hasChoice|=card.eligible;
                string grade=Grades[r.grade].ToString();
                string split=card.compact?"\n":" · ";
                card.caption.text=owned==null?"신규"+split+"잠재 "+grade:card.eligible?
                    "재계약"+(card.compact?"\n":" ")+$"{Grades[owned.potential]} → {grade}":
                    $"보유 {Grades[owned.potential]}"+split+"후보 "+grade;
                card.caption.color=card.eligible?Puzzles.BoardColor(r.grade):Theme.Ink;
                card.dim.SetActive(!card.eligible);
            }
            d.shown=(ScoutPhase)(-1);
        }

        void TickScout(float seconds)
        {
            var d=scoutDraw;
            d.Advance(seconds);
            var phase=d.Phase;
            if(d.affordable!=(a.premium || a.money>=a.Signing))RefreshScoutChoices();
            if(phase!=d.shown)
            {
                d.shown=phase;
                bool done=phase==ScoutPhase.Result;
                d.title.text=phase switch {
                    ScoutPhase.Deal=>"이력서를 펼치고 있어요",
                    ScoutPhase.Wait=>"이력서가 모두 도착했어요",
                    ScoutPhase.Rims=>"후보의 잠재 등급을 확인하세요",
                    ScoutPhase.Rise=>"후보의 잠재 등급이 올랐어요!",
                    ScoutPhase.Flip=>"원하는 카드를 한 장씩 뒤집어 보세요",
                    _=>!d.hasChoice?"보유 잠재보다 높은 후보가 없어요":
                        !d.affordable?"계약금이 부족해요":"계약할 후보 한 명을 눌러 주세요"
                };
                d.skip.gameObject.SetActive(!done);
                if(done && a.lastScoutRefund>0)
                {
                    d.cost.text="탐색비 50% 환급   +"+OfferCost(a.lastScoutRefund)+"원";
                    d.cost.color=Mint;
                }
                else if(done && a.ScoutAbandonRefund>0)
                {
                    d.cost.text="영입 포기 시 환급  +"+OfferCost(a.ScoutAbandonRefund)+"원";
                    d.cost.color=Theme.Muted;
                }
                d.progress.gameObject.SetActive(!done);
                d.actions.gameObject.SetActive(done);
                d.progress.text=phase==ScoutPhase.Flip?$"공개한 카드   {d.count} / {d.offers.Length}":"카드를 한 번에 확인할 수 있어요";
                for(int i=0;i<d.cards.Length;i++)
                    d.cards[i].hit.interactable=done?a.CanSign(d.offers[i]):
                        phase==ScoutPhase.Flip && d.turning<0 && !d.opened[i];
            }
            for(int i=0;i<d.cards.Length;i++)d.cards[i].Render(d,i);
        }

        void PickScout(ScoutDraw d,int i)
        {
            if(d!=scoutDraw || page!=Page.Scout || review!=null || RewardsOpen)return;
            if(d.Phase==ScoutPhase.Flip && d.turning<0 && !d.opened[i])
            {
                d.turning=i;
                d.flipStart=d.time;
                d.shown=(ScoutPhase)(-1);
                TickScout(0);
                return;
            }
            var offer=d.offers[i];
            if(d.Phase!=ScoutPhase.Result || !a.CanSign(offer))return;
            Confirm(Names[offer.id]+"  잠재 "+Grades[offer.grade]+"  ·  "+(a.premium?"추가 비용 없음":OfferCost(a.Signing)+"원")+
                "\n이 계약으로 다른 후보는 마감돼요.",()=>{
                // 후보의 추첨 전 등급과 계약 직전 보유 잠재는 서로 다를 수 있다.
                int before=a.Find(offer.id)?.potential??-1;
                if(!a.Sign(offer)){Notify("계약 조건이 바뀌었어요.");return;}
                var member=a.Find(offer.id);
                artist=member.id;focus=member.Room;
                scoutSigning=new ScoutSigning(artist,before,member.potential);
                Done(dest:Page.ScoutSigned);
            });
        }
    }
}
