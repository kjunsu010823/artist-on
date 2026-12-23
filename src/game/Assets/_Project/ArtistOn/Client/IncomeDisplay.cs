using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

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

        Action IncomeBand(RectTransform parent,float top,float width,Artist member,int next,Artist outgoing,bool cancelQueue,
            bool regularRecording=false)
        {
            var panel=Plate(parent,"Income preview",0,top,width,77,Theme.Hex(0x0E1421),13);
            bool compact=width<460;
            float split=compact?130:width*.60f;
            var flow=Txt(panel,"",compact?19:21,Theme.Ink,16,5,split-16,36,true);
            var delta=Txt(panel,"",20,Mint,split,5,width-split-16,36,true);
            delta.name="Rate change";
            delta.alignment=TextAnchor.MiddleRight;
            var detail=Txt(panel,"",18,Theme.Muted,16,39,width-32,32);
            return ()=>{
                var before=a.Income();
                var after=cancelQueue?before:a.Income(member,next,outgoing);
                string rates=SignedRate(before.Net)+" → "+SignedRate(after.Net);
                flow.text=regularRecording?"녹음/분  "+SignedRate(before.Studio)+" → "+SignedRate(after.Studio):
                    compact?"분당 순수익":"분당 순수익   "+rates;
                delta.text=(regularRecording?"전체 ":"")+RateChange(before.Net,after.Net);
                delta.color=RateColor(after.Net-before.Net);
                detail.text=regularRecording?
                    cancelQueue?"예약 취소 · 현재 팀 유지":"회당 순수익  "+SignedRate(before.recording)+" → "+SignedRate(after.recording)+"  ·  전체/분 "+rates:
                    compact?rates:cancelQueue?"예약을 취소해도 지금 하는 일은 유지돼요.":Difference(before,after);
                if(regularRecording)detail.name="Recording return preview";
            };
        }

        void ClearToast()
        {
            if(toast==null)return;
            var go=toast.gameObject;
            toast=null;
            go.SetActive(false);
            if(Application.isPlaying)Destroy(go);else DestroyImmediate(go);
        }

        void TransferNotice(Artist member,double before,string status=null)
        {
            if(safe==null || RewardsOpen)return;
            double after=a.Income().Net;
            string message=status??(member.Room==0?"배정 해제":ShortJobs[member.Room]+" 시작");
            ClearToast();
            if(page==Page.Home && fullNotice!=null)
            {
                // Reuse the recommendation's location. The artist, NPC tags and
                // shortcuts stay accessible even on a narrow phone.
                var anchor=(RectTransform)fullNotice.transform;
                toast=Plate(safe,"Transfer notice",anchor.anchoredPosition.x,-anchor.anchoredPosition.y,
                    NoticeWidth,62,Theme.Hex(0x233044),15);
                toast.GetComponent<Image>().raycastTarget=true;
                Txt(toast,member.name+"  ·  "+message,20,Theme.Ink,8,1,NoticeWidth-16,31,true,true);
                Txt(toast,RoundRate(after-before)==0?"순수익 변동 없음":RateChange(before,after),
                    18,RateColor(after-before),8,30,NoticeWidth-16,30,true,true).name="Actual rate change";
                toastUntil=Time.unscaledTime+2f;
                return;
            }
            bool inRoom=page==Page.Room && seatPanel!=null && seatPanel.pos<0;
            float width=inRoom?seatPanel.host.rect.width:Mathf.Min(w-44,544);
            float left=inRoom?w-width-22:(w-width)/2;
            float y=inRoom?seatPanel.noticeY:Theme.Hud+12;
            if(inRoom && seatPanel.noticeOutside)
            {
                DetailLayout(out _,out _,out var area);
                width=Mathf.Min(area.x-24,544);
                left=(area.x-width)*.5f;
                y=Mathf.Max(4,area.y-70);
            }
            toast=Plate(safe,"Transfer notice",left,y,width,60,Theme.Hex(0x233044),14);
            float half=width*.5f;
            Txt(toast,member.name+"  ·  "+message,20,Theme.Ink,14,0,half-18,60,true);
            var label=Txt(toast,RoundRate(after-before)==0?"순수익 변동 없음":RateChange(before,after),
                20,RateColor(after-before),half-3,0,half-11,60,true);
            label.name="Actual rate change";
            label.alignment=TextAnchor.MiddleRight;
            toastUntil=Time.unscaledTime+2f;
        }
        static Color RateColor(double rate)=>RoundRate(rate)>0?Mint:RoundRate(rate)<0?Theme.Coral:Theme.Muted;
    }
}
