using System;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        void TrendPage(RectTransform body,float width,float height)
        {
            var current=tracks.FirstOrDefault(Free);
            var head=Plate(body,"Featured",0,0,width,250,Theme.Hex(0x20364B),24);
            var sleeve=Plate(head,"Sleeve",20,20,210,210,Theme.Hex(0x575180),18);
            var gradient=sleeve.gameObject.AddComponent<VerticalGradient>();
            gradient.Top=Theme.Hex(0x8267AD);
            gradient.Bottom=Theme.Hex(0x214660);
            sleeve.GetComponent<Image>().color=Color.white;
            Ui.Place(Ui.Record(sleeve,172,Mint),19,19,172,172);
            float span=width-274;
            if(current==null)
            {
                Txt(head,"이번 주 공개곡 준비 중",28,Theme.Ink,254,52,span,64,true);
                Txt(head,"소장한 곡은 계속 감상할 수 있어요.",21,Theme.Muted,254,124,span,60);
            }
            else
            {
                var pick=feature.pick;
                var weight=feature.weights?.FirstOrDefault(x=>x.genre==pick.genreId);
                string share=weight==null?"":$"  ·  지난주 발매 비중 {weight.shareBps/100f:0.#}%";
                Txt(head,pick.genreName+share,21,Mint,254,14,span,38,true);
                Txt(head,current.title,34,Theme.Ink,254,54,span,58,true);
                Txt(head,current.owned?"영구 소장 중":"무료 감상  ·  "+Korea(feature.expiresAt)+"까지 (한국 시간)",20,Theme.Ink,254,112,span,42);
                TrackButtons(head,current,254,170,span);
            }
            Txt(body,"지난 공개곡",24,Theme.Ink,4,270,width-310,52,true);
            Txt(body,$"보유 바이닐  {benefits.vinylBalance:N0}",22,Theme.Amber,width-310,270,304,52,true).alignment=TextAnchor.MiddleRight;
            var past=tracks.Where(x=>x!=current).ToArray();
            var list=MemberScroll(null,body,332,width,height-332,past.Length*89);
            if(past.Length==0)Txt(list,"아직 지난 공개곡이 없어요.",22,Theme.Muted,0,22,width,64,false,true);
            for(int i=0;i<past.Length;i++)
            {
                var track=past[i];
                var row=Plate(list,"Song "+track.id,0,i*89,width-12,82,Theme.Surface);
                Ui.Place(Ui.Record(row,58,track.owned?Mint:Lilac),16,15,58,58);
                Txt(row,track.title,23,Theme.Ink,92,6,width-332,40,true);
                Txt(row,track.lastFeatured+" 공개  ·  "+(track.owned?"영구 소장":"무료 기간 종료"),19,track.owned?Mint:Theme.Muted,92,46,width-332,32);
                TrackButtons(row,track,width-216,10,182);
            }
            if(buying!=null)ConfirmOwnership();
        }

        void TrackButtons(RectTransform parent,Track track,float x,float y,float width)
        {
            bool listen=CanListen(track);
            float half=listen && !track.owned?(width-12)/2:width;
            if(listen)Btn(parent,playing==track?"정지":"재생",x,y,half,62,()=>{
                if(playing==track){StopSong();Go(Page.Weekly);}
                else RunWeekly(Listen(track));
            },Free(track)?1:2);
            if(!track.owned)Btn(parent,track.onSale?"영구 소장":"판매 종료",x+width-half,y,half,62,
                !track.onSale?null:()=>{buying=track;Go(Page.Weekly);},3);
        }

        void ConfirmOwnership()
        {
            var mask=Plate(view,"Confirm",0,0,w,h,Theme.Hex(0x030919,.84f),0);
            mask.GetComponent<Image>().raycastTarget=true;
            float width=Math.Min(660,w-44);
            var card=Plate(mask,"Purchase",(w-width)/2,(h-400)/2,width,400,Theme.Surface);
            var track=buying;
            Txt(card,"영구 소장",29,Theme.Ink,28,16,width-168,62,true);
            Btn(card,"취소",width-132,16,108,62,WeeklyBack);
            Txt(card,track.title,27,Mint,28,90,width-56,54,true);
            Txt(card,"선택한 재화가 온라인 기획사에서 차감돼요.",21,Theme.Ink,28,148,width-56,42);
            bool enough=benefits.vinylBalance>=track.vinylPrice;
            Txt(card,$"보유 바이닐 {benefits.vinylBalance:N0}개"+(enough?"":"  ·  수량 부족"),20,Theme.Amber,28,190,width-56,40,true);
            Btn(card,$"바이닐 {track.vinylPrice:N0}개로 교환",24,238,width-48,66,enough?()=>RunWeekly(Own(track,true)):null,1);
            Btn(card,$"서버 자금 {track.price:N0}원으로 구매",24,314,width-48,64,()=>RunWeekly(Own(track,false)),2);
        }
    }
}
