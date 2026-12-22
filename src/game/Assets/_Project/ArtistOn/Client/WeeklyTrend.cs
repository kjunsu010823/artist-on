using System;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        static readonly int[] SleeveColors={0x685B9C,0x447E89,0x9D6358,0x46688D,0x946487,0x647E54,0x856B48,0x415C84,0x8E566C,0x43827A,0x785991,0x936F52};
        static string GenreName(long id)=>id==1?"발라드":id==2?"R&B":"장르 "+id;
        static string TrackGenre(Track track)=>track.genreCode=="BALLAD"?"발라드":track.genreCode=="RNB"?"R&B":track.genreId>0?GenreName(track.genreId):"음원";

        void WeeklyCover(RectTransform parent,Track track,float x,float y,float size)
        {
            int index=(int)Math.Abs((track?.id??0)%SleeveColors.Length);
            var cover=Plate(parent,"Sleeve "+(track?.id??0),x,y,size,size,Color.white,14);
            var gradient=cover.gameObject.AddComponent<VerticalGradient>();
            gradient.Top=Theme.Hex(SleeveColors[index]);
            gradient.Bottom=Theme.Hex(0x182C40);
            float disc=size*.70f;
            Ui.Place(Ui.Record(cover,disc,Theme.Hex(SleeveColors[(index+2)%SleeveColors.Length])),(size-disc)*.5f,(size-disc)*.44f,disc,disc);
        }

        void TrendPage(RectTransform body,float width,float height)
        {
            float footer=playing!=null?114:0;
            float listHeight=Mathf.Max(100,height-footer-90);
            bool wide=width>=930;
            float chartWidth=wide?(width-12)*.49f:width;
            float featuredWidth=chartWidth;
            float chartHeight=wide?154:184,featuredHeight=wide?232:252;
            float featuredY=chartHeight+8;
            float pastX=wide?chartWidth+12:0;
            float pastWidth=width-pastX;
            float pastY=wide?0:featuredY+featuredHeight+12;
            var current=tracks.FirstOrDefault(Free);
            var past=tracks.Where(x=>x!=current).ToArray();
            float full=Mathf.Max(featuredY+featuredHeight,pastY+64+Mathf.Max(82,past.Length*104))+8;
            Txt(body,"이번 주 음악 시장",23,Theme.Ink,2,0,width-286,82,true);
            VinylBalance(body,width-272,0,272,false,82);
            var list=MemberScroll(null,body,82,width,listHeight,full);
            var scroll=list.parent.GetComponent<ScrollRect>();
            if(scroll)
            {
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition=Mathf.Clamp01(1-weeklyScroll);
                scroll.onValueChanged.AddListener(v=>weeklyScroll=1-v.y);
            }
            TrendChart(list,chartWidth,chartHeight);
            var head=Plate(list,"Featured",0,featuredY,featuredWidth,featuredHeight,Theme.Hex(0x20364B),24);
            float cover=wide?116:140;
            float tx=cover+32;
            float span=featuredWidth-tx-16;
            WeeklyCover(head,current,16,18,cover);
            Txt(head,current==null?"이번 주 무료 공개곡":(current.owned?"이번 주 공개곡 · ":"이번 주 무료곡 · ")+TrackGenre(current),21,Mint,tx,12,span,34,true);
            if(current==null)
            {
                Txt(head,"공개곡 준비 중",28,Theme.Ink,tx,50,span,68,true);
                Txt(head,"소장곡은 계속 감상할 수 있어요.",20,Theme.Muted,tx,119,span,44);
            }
            else
            {
                Txt(head,current.title,28,Theme.Ink,tx,wide?44:48,span,50,true);
                Txt(head,current.owned?"영구 소장 중":Korea(feature.expiresAt)+"까지 무료",21,Theme.Ink,tx,wide?87:100,span,34);
                Txt(head,current.owned?"기간 제한 없이 감상 가능":CurrentWeekRemaining(),19,Theme.Muted,tx,wide?115:134,span,30);
                TrackButtons(head,current,16,featuredHeight-88,featuredWidth-32);
            }
            Txt(list,"지난 공개곡  "+past.Length,25,Theme.Ink,pastX+4,pastY,pastWidth-12,56,true);
            if(past.Length==0)Txt(list,"아직 지난 공개곡이 없어요.",22,Theme.Muted,pastX+4,pastY+64,pastWidth-8,70,false,true);
            for(int i=0;i<past.Length;i++)
            {
                var track=past[i];
                var row=Plate(list,"Song "+track.id,pastX,pastY+64+i*104,pastWidth-12,96,Theme.Surface);
                WeeklyCover(row,track,12,12,72);
                Txt(row,track.title,23,Theme.Ink,96,8,pastWidth-274,42,true);
                Txt(row,ShortReleaseDate(track.lastFeatured)+" 공개  ·  "+(track.owned?"영구 소장":"무료 종료"),20,track.owned?Mint:Theme.Muted,96,52,pastWidth-274,36);
                TrackButtons(row,track,pastWidth-172,7,152);
            }
            if(footer>0)DrawWeeklyPlayer(body,width,height-footer);
            if(buying!=null)ConfirmOwnership();
        }

        static string ShortReleaseDate(string date)=>DateTime.TryParse(date,out var value)?value.ToString("M/d"):date??"";

        string CurrentWeekRemaining()
        {
            var remaining=TimeOf(feature?.expiresAt)-DateTimeOffset.UtcNow;
            if(remaining.TotalSeconds<=0)return "한국 시간 기준";
            return remaining.TotalDays>=1?$"남은 시간 {(int)remaining.TotalDays}일 {remaining.Hours}시간":
                $"남은 시간 {Math.Max(1,(int)Math.Ceiling(remaining.TotalHours))}시간";
        }

        void TrendChart(RectTransform parent,float width,float height)
        {
            var chart=Plate(parent,"Trend chart",0,0,width,height,Theme.Surface,20);
            Txt(chart,"지난주 장르별 활동 비중",23,Theme.Ink,16,9,width-32,40,true);
            var weights=feature?.weights??Array.Empty<Weight>();
            // The server supplies the shares. Missing activity is displayed as unavailable.
            float barX=126,barWidth=width-barX-86;
            for(int i=0;i<2;i++)
            {
                long id=i+1;
                var weight=weights.FirstOrDefault(x=>x.genre==id);
                float y=42+i*(height<160?38:47);
                Color tint=i==0?Theme.Ballad:Theme.Rnb;
                Txt(chart,GenreName(id),21,tint,16,y-7,barX-20,40,true);
                Plate(chart,"Share track",barX,y+6,barWidth,18,Theme.Track,8);
                if(weight!=null && weight.shareBps>0)
                    Plate(chart,"Share "+id,barX,y+6,barWidth*Mathf.Clamp01(weight.shareBps/10000f),18,tint,8);
                Txt(chart,weight==null?"—":$"{weight.shareBps/100f:0.#}%",20,Theme.Ink,width-78,y-7,62,40,true).alignment=TextAnchor.MiddleRight;
            }
            Txt(chart,"감상 50%  ·  발매 30%  ·  공연 20%",18,Theme.Muted,16,height-34,width-32,30,true,true);
        }

        void TrackButtons(RectTransform parent,Track track,float x,float y,float width)
        {
            bool listen=CanListen(track);
            float half=listen && !track.owned?(width-12)/2:width;
            if(listen)
            {
                string caption=playing==track?(weeklyPaused?"계속 재생":"일시정지"):"재생";
                Btn(parent,caption,x,y,half,82,()=>ToggleWeeklyTrack(track),Free(track)?1:2);
            }
            if(!track.owned)Btn(parent,track.onSale?"영구 소장":"판매 종료",x+width-half,y,half,82,
                !track.onSale?null:()=>{buying=track;Go(Page.Weekly);},3);
        }

        void ToggleWeeklyTrack(Track track)
        {
            if(!CanListen(track))return;
            if(playing!=track){RunWeekly(Listen(track));return;}
            if(stream==null || stream.clip==null)return;
            weeklyPaused=!weeklyPaused;
            if(weeklyPaused)stream.Pause();else stream.UnPause();
            Go(Page.Weekly);
        }

        static string WeeklyTime(float seconds)=>$"{Mathf.FloorToInt(Mathf.Max(0,seconds))/60:00}:{Mathf.FloorToInt(Mathf.Max(0,seconds))%60:00}";
        void DrawWeeklyPlayer(RectTransform body,float width,float top)
        {
            var dock=Plate(body,"Weekly player",0,top,width,114,Theme.Hex(0x1B2334),18);
            if(playing==null || stream==null || stream.clip==null)
            {
                Ui.Icon(dock,"headphones",30,Mint,22,42);
                Txt(dock,"곡을 선택해 감상해 보세요.",22,Theme.Muted,68,20,width-88,74,true);
                return;
            }
            float controls=206;
            Txt(dock,playing.title,22,Theme.Ink,18,4,width-controls-36,38,true);
            weeklyElapsed=Txt(dock,"",18,Mint,18,43,152,36,true);
            var rail=Plate(dock,"Weekly seek",176,29,width-controls-194,82,Color.clear,4);
            var slider=rail.gameObject.AddComponent<Slider>();
            rail.GetComponent<Image>().raycastTarget=true;
            slider.minValue=0;slider.maxValue=1;
            Plate(rail,"Track",0,33,rail.rect.width,12,Theme.LineStrong,6);
            // Stretch the track and the handle slide area over the same horizontal range.
            var fillArea=Ui.Fill(Ui.Node(rail,"Fill area"),0,33,0,37);
            var fill=Ui.Fill(Ui.Shape(fillArea,"Progress",null,Mint,Image.Type.Simple).rectTransform);
            fill.GetComponent<Image>().raycastTarget=false;
            var handleArea=Ui.Fill(Ui.Node(rail,"Handle area"),0,29,0,29);
            var knob=Ui.Shape(handleArea,"Handle",Shapes.Fill(12),Theme.Ink);
            knob.rectTransform.anchorMin=knob.rectTransform.anchorMax=new Vector2(.5f,.5f);
            knob.rectTransform.sizeDelta=new Vector2(24,0);
            slider.fillRect=fill;slider.handleRect=knob.rectTransform;slider.targetGraphic=knob;
            slider.onValueChanged.AddListener(SeekWeekly);
            weeklySeek=slider;
            Btn(dock,weeklyPaused?"재생":"일시정지",width-controls,16,108,82,()=>ToggleWeeklyTrack(playing),1);
            Btn(dock,"정지",width-90,16,82,82,()=>{StopSong();Go(Page.Weekly);});
            UpdateWeeklyPlayer();
        }

        void SeekWeekly(float value)
        {
            if(playing==null || stream==null || stream.clip==null || !CanListen(playing))return;
            stream.timeSamples=Mathf.Clamp(Mathf.RoundToInt(value*(stream.clip.samples-1)),0,stream.clip.samples-1);
            UpdateWeeklyPlayer();
        }

        void UpdateWeeklyPlayer()
        {
            if(playing==null || stream==null || stream.clip==null)return;
            if(weeklyElapsed)weeklyElapsed.text=WeeklyTime(stream.timeSamples/(float)Math.Max(1,stream.clip.frequency))+" / "+WeeklyTime(stream.clip.length);
            if(weeklySeek)weeklySeek.SetValueWithoutNotify(stream.timeSamples/(float)Math.Max(1,stream.clip.samples-1));
        }

        void ConfirmOwnership()
        {
            var mask=Plate(view,"Confirm",0,0,w,h,Theme.Hex(0x030919,.84f),0);
            mask.GetComponent<Image>().raycastTarget=true;
            float width=Math.Min(690,w-44);
            const float height=546;
            var card=Plate(mask,"Purchase",(w-width)/2,(h-height)/2,width,height,Theme.Surface);
            var track=buying;
            Txt(card,"영구 소장",29,Theme.Ink,24,12,width-170,72,true);
            Btn(card,"취소",width-132,8,108,82,WeeklyBack);
            Txt(card,track.title,26,Mint,24,83,width-48,45,true);
            Txt(card,"무료 기간이 끝나도 계속 감상할 수 있어요.",21,Theme.Ink,24,127,width-48,42);
            bool enough=benefits.vinylBalance>=track.vinylPrice;
            VinylBalance(card,24,175,272,false,82);
            Txt(card,enough?$"교환 후 {benefits.vinylBalance-track.vinylPrice:N0}개":$"{track.vinylPrice-benefits.vinylBalance:N0}개 부족",21,
                enough?Mint:Theme.Amber,314,175,width-338,82,true);
            Btn(card,$"바이닐 {track.vinylPrice:N0}개로 교환",24,263,width-48,82,enough?()=>RunWeekly(Own(track,true)):null,1);
            long balance=benefits.serverBalance;
            bool known=balance>=0,affordable=!known || balance>=track.price;
            string funds=known?$"서버 보유 {balance:N0}원": "서버 자금 조회 불가";
            string after=known?(affordable?$"구매 후 {balance-track.price:N0}원":$"{track.price-balance:N0}원 부족"):"서버에서 잔액 확인";
            Txt(card,funds,19,Theme.Muted,24,357,width-48,40);
            Txt(card,after,21,affordable?Mint:Theme.Amber,24,400,width-48,36,true);
            Btn(card,$"서버 자금 {track.price:N0}원으로 구매",24,446,width-48,82,affordable?()=>RunWeekly(Own(track,false)):null,2);
        }
    }
}
