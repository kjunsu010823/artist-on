using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static long RoundRate(double rate)=>(long)Math.Round(rate,MidpointRounding.AwayFromZero);
        static string SignedRate(double rate)
        {
            long amount=RoundRate(rate);
            return (amount>0?"+":amount<0?"−":"")+Cash(Math.Abs(amount))+"원";
        }
        static string RateChange(double before,double after)
        {
            string crossing=before>=0 && after<0?"적자 전환  ":before<0 && after>=0?"흑자 전환  ":"";
            return crossing+SignedRate(after-before)+"/분";
        }

        static string Difference(Agency.Rate before,Agency.Rate after)
        {
            string text="";
            void Add(string item,double value)
            {
                if(value==0)return;
                text+=(text.Length==0?"":"   ·   ")+item+" "+SignedRate(value);
            }
            Add("외주",after.work-before.work);
            Add("연습비",before.tuition-after.tuition);
            Add("녹음",after.Studio-before.Studio);
            return text.Length>0?text:"현재 순수익은 그대로예요.";
        }

        Action IncomeBand(RectTransform parent,float top,float width,Artist member,int next,Artist outgoing,bool cancelQueue)
        {
            var panel=Plate(parent,"Income preview",0,top,width,77,Theme.Hex(0x0E1421),13);
            var flow=Txt(panel,"",21,Theme.Ink,16,5,width*.60f-16,36,true);
            var delta=Txt(panel,"",20,Mint,width*.60f,5,width*.40f-16,36,true);
            delta.name="Rate change";
            delta.alignment=TextAnchor.MiddleRight;
            var detail=Txt(panel,"",18,Theme.Muted,16,39,width-32,32);
            return ()=>{
                var before=a.Income();
                var after=cancelQueue?before:a.Income(member,next,outgoing);
                flow.text="분당 순수익   "+SignedRate(before.Net)+" → "+SignedRate(after.Net);
                delta.text=RateChange(before.Net,after.Net);
                delta.color=RateColor(after.Net-before.Net);
                detail.text=cancelQueue?"예약을 취소해도 지금 하는 일은 유지돼요.":Difference(before,after);
            };
        }

        static Color RateColor(double rate)=>RoundRate(rate)>0?Mint:RoundRate(rate)<0?Theme.Coral:Theme.Muted;
    }
}
