using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        Action refreshPracticeQuote;
        void ChoosePractice(Artist x,SeatChange change=null)
        {
            if(review || page!=Page.Room || roomId!=2 || RewardsOpen)return;
            int part=x.session;
            bool follow=x.follow;
            var mask=review=Plate(view,"Practice selector",0,0,w,h,Theme.Hex(0x050812,.76f),0);
            mask.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(676,w-36);
            float offset=change!=null?44:0;
            float height=620+offset;
            var p=Plate(mask,"Practice settings",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x171F30),22);
            Txt(p,x.name+"  ·  세션 선택",28,Theme.Ink,24,13,width-46,48,true);
            var cost=Txt(p,"30초마다  +"+a.LessonXp(x).ToString("0.##")+" EXP    ·    연습비 "+Cash(a.LessonCost(x))+"원",19,Mint,24,63,width-48,36,true);
            var buttons=new Button[6];
            var faces=new Text[6];
            var ticks=new Image[6];
            float cell=(width-60)/2;
            void Close()
            {
                mask.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(mask.gameObject);
                else DestroyImmediate(mask.gameObject);
                review=null;
                refreshPracticeQuote=null;
                refreshRoom();
            }
            if(change!=null)
            {
                var quote=Txt(p,"",21,Mint,24,510,width-48,45,true,true);
                quote.name="Practice income";
                refreshPracticeQuote=()=>{
                    var before=a.Income();
                    var after=a.Income(x,2,change.previous);
                    quote.text="분당 순수익  "+SignedRate(before.Net)+" → "+SignedRate(after.Net)+"     "+RateChange(before.Net,after.Net);
                    quote.color=RateColor(after.Net-before.Net);
                    cost.text="30초마다  +"+a.LessonXp(x).ToString("0.##")+" EXP    ·    연습비 "+Cash(a.LessonCost(x))+"원";
                };
                refreshPracticeQuote();
            }
            Btn(p,"취소",24,523+offset,147,69,Close);
            string apply=x.Room==2?"설정 적용":"연습 시작";
            var start=Btn(p,apply,183,523+offset,width-207,69,()=>WithRecordingWarning(x,2,()=>{
                if(x.xp[part]>=x.Cap(part)){Notify("이 세션의 숙련도가 최대예요.");return;}
                if(a.money<a.LessonCost(x)){Notify("연습비가 부족해요.");return;}
                if(change==null && x.Room!=2)
                {Close();Notify("업무가 바뀌었어요. 다시 선택하세요.");return;}
                double previousRate=a.Income().Net;
                int old=x.session;
                x.session=part;
                if(change!=null && !ApplySeat(change))
                { x.session=old;Close();return; }
                x.follow=follow;
                Close();
                bool saved=TrySave();
                world.Refresh();
                if(saved && change!=null)TransferNotice(x,previousRate);
            },outgoing:change?.previous),1);
            start.name="Apply practice";
            Button toggle=null;
            toggle=Btn(p,"",24,448,width-48,55,()=>{follow=!follow;Refresh();});
            for(int i=0;i<6;i++)
            {
                int s=i;
                var b=buttons[i]=Btn(p,"",24+(i%2)*(cell+12),111+i/2*110,cell,100,()=>{part=s;Refresh();});
                b.name="Practice session "+i;
                Ui.Icon(b.transform,SessionIcons[i],28,Theme.Muted,14,14);
                ticks[i]=Ui.Icon(b.transform,"check",24,Mint,cell-105,17);
                faces[i]=Txt(b.transform,(i==x.Main?"★ ":"")+Sessions[i],21,Theme.Ink,53,8,cell-160,43,true);
                Txt(b.transform,"Lv."+(x.Skill(i)+1),18,Theme.Ink,cell-87,8,72,43,true,true);
                var text=SessionProgress(x,s,out float fraction);
                Txt(b.transform,text,19,Theme.Muted,17,49,cell-34,30);
                var progress=Ui.Place(Ui.Bar(b.transform,fraction,Mint,6),17,82,cell-34,6);
                ((RectTransform)progress.GetChild(0)).anchorMax=new Vector2(fraction,1);
            }
            void Refresh()
            {
                for(int i=0;i<6;i++)
                {
                    buttons[i].image.color=i==part?Theme.Hex(0x1F4846):Theme.Raised;
                    faces[i].color=i==part?Mint:Theme.Ink;
                    ticks[i].gameObject.SetActive(i==part);
                }
                SetOption(toggle,follow?"만렙 시 다음 파트로 전환   ·   켜짐":"만렙 시 다음 파트로 전환   ·   꺼짐",follow,true);
                start.interactable=x.xp[part]<x.Cap(part);
                SetOption(start,start.interactable?Sessions[part]+"  ·  "+apply:"숙련도 최대",true);
            }
            Refresh();
        }
    }
}
