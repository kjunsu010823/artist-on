using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        void ChoosePractice(Artist x)
        {
            if(review || page!=Page.Room || roomId!=2 || RewardsOpen)return;
            int part=x.session;
            bool follow=x.follow;
            var mask=review=Plate(view,"Practice selector",0,0,w,h,Theme.Hex(0x050812,.76f),0);
            mask.GetComponent<Image>().raycastTarget=true;
            float width=Mathf.Min(676,w-36);
            const float height=620;
            var p=Plate(mask,"Practice settings",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x171F30),22);
            Txt(p,x.name+"  ·  세션 선택",28,Theme.Ink,24,13,width-46,48,true);
            Txt(p,"30초마다  +"+a.LessonXp(x).ToString("0.##")+" EXP    ·    연습비 "+Cash(a.LessonCost(x))+"원",19,Mint,24,63,width-48,36,true);
            var buttons=new Button[6];
            var faces=new Text[6];
            float cell=(width-60)/2;
            void Close()
            {
                mask.gameObject.SetActive(false);
                if(Application.isPlaying)Destroy(mask.gameObject);
                else DestroyImmediate(mask.gameObject);
                review=null;
            }
            Btn(p,"취소",24,523,147,69,Close);
            string apply=x.rest>0?"회복 후 연습":x.job==2?"설정 적용":"연습 시작";
            var start=Btn(p,apply,183,523,width-207,69,()=>WithRecordingWarning(x,2,()=>{
                if(x.xp[part]>=x.Cap(part)){Notify("이 세션의 숙련도가 최대예요.");return;}
                if(a.money<a.LessonCost(x)){Notify("연습비가 부족해요.");return;}
                int old=x.session;
                x.session=part;
                if(x.job!=2 && !a.Assign(x,2)){x.session=old;Notify("연습에 배정할 수 없어요.");return;}
                x.follow=follow;
                Close();Save();world.Refresh();refreshRoom();
            }),1);
            start.name="Apply practice";
            Button toggle=null;
            toggle=Btn(p,"",24,448,width-48,55,()=>{follow=!follow;Refresh();});
            for(int i=0;i<6;i++)
            {
                int s=i;
                var b=buttons[i]=Btn(p,"",24+(i%2)*(cell+12),111+i/2*110,cell,100,()=>{part=s;Refresh();});
                b.name="Practice session "+i;
                Ui.Icon(b.transform,SessionIcons[i],29,Lilac,15,14);
                faces[i]=Txt(b.transform,(i==x.Main?"★ ":"")+Sessions[i],21,Theme.Ink,55,8,cell-152,43,true);
                Txt(b.transform,"Lv."+(x.Skill(i)+1),18,Theme.Ink,cell-87,8,72,43,true,true);
                var text=SessionProgress(x,s,out float fraction);
                Txt(b.transform,text,17,Theme.Muted,17,49,cell-34,30);
                var progress=Ui.Place(Ui.Bar(b.transform,fraction,Mint,6),17,82,cell-34,6);
                ((RectTransform)progress.GetChild(0)).anchorMax=new Vector2(fraction,1);
            }
            void Refresh()
            {
                for(int i=0;i<6;i++)
                {
                    buttons[i].image.color=i==part?Theme.Hex(0x1F4846):Theme.Raised;
                    faces[i].color=i==part?Mint:Theme.Ink;
                }
                SetOption(toggle,follow?"숙련도 최대 시 다음 세션으로 전환":"숙련도 최대 시 연습 종료",follow,true);
                start.interactable=x.xp[part]<x.Cap(part);
                SetOption(start,start.interactable?Sessions[part]+"  ·  "+apply:"숙련도 최대",true);
            }
            Refresh();
        }
    }
}
