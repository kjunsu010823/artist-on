using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        bool vinylHelpOpen;
        RectTransform vinylHelp;

        void VinylBalance(RectTransform parent,float x,float y,float width,bool stacked=false,float minimumHeight=62)
        {
            float height=stacked?88:Mathf.Max(62,minimumHeight);
            var hit=Ui.Place(Ui.Node(parent,"바이닐 안내"),x,y,width,height);
            Ui.Touch(hit,ShowVinylHelp);
            if(!stacked)Plate(hit,"Balance",0,3,width,height-6,Theme.Hex(0x213449),15);
            float size=stacked?64:40;
            Ui.Place(Ui.Record(hit,size,Theme.Amber),stacked?12:10,(height-size)/2,size,size);
            Ui.Icon(hit,"info",26,Theme.Ink,width-40,(height-26)/2);
            if(stacked)
            {
                Txt(hit,"보유 바이닐",19,Theme.Ink,88,8,width-132,34,true);
                Txt(hit,$"{benefits.vinylBalance:N0}개",27,Theme.Amber,88,40,width-132,42,true);
            }
            else Txt(hit,$"바이닐  {benefits.vinylBalance:N0}개",21,Theme.Amber,62,0,width-108,height,true);
        }

        void ShowVinylHelp()
        {
            if(vinylHelp!=null || weeklyBusy || benefits==null)return;
            vinylHelpOpen=true;
            // Keep the live list and pending purchase in place while the guide owns input.
            var background=view.GetComponent<CanvasGroup>();
            if(background==null)background=view.gameObject.AddComponent<CanvasGroup>();
            background.interactable=false;
            background.blocksRaycasts=false;
            vinylHelp=Plate(view,"Vinyl help",0,0,w,h,Theme.Hex(0x040916,.80f),0);
            vinylHelp.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups=true;
            Ui.Touch(Ui.Fill(Ui.Node(vinylHelp,"안내 바깥")),CloseVinylHelp);
            float width=Math.Min(w-44,660);
            const float height=504;
            var card=Plate(vinylHelp,"Vinyl guide",(w-width)/2,(h-height)/2,width,height,Theme.Hex(0x1B2334),24);
            card.GetComponent<Image>().raycastTarget=true;
            Ui.Place(Ui.Record(card,72,Theme.Amber),24,20,72,72);
            Txt(card,"바이닐",32,Theme.Ink,112,20,170,72,true);
            Txt(card,$"보유  {benefits.vinylBalance:N0}개",24,Theme.Amber,282,20,width-312,72,true).alignment=TextAnchor.MiddleRight;
            Plate(card,"Divider",28,110,width-56,2,Theme.Line,0);
            Txt(card,"획득 방법",23,Mint,30,128,width-60,38,true);
            Txt(card,"지금은 새로 받을 수 있는 바이닐이 없어요.",22,Theme.Ink,30,172,width-60,36);
            Txt(card,"이미 보유한 바이닐은 계속 사용할 수 있어요.",22,Theme.Ink,30,208,width-60,36);
            Txt(card,"사용 방법",23,Mint,30,262,width-60,38,true);
            Txt(card,"앨범의 ‘주간 트렌드’에서 ‘영구 소장’을 누르세요.",22,Theme.Ink,30,306,width-60,36);
            Txt(card,"바이닐로 교환한 곡은 무료 기간이 끝나도 들을 수 있어요.",22,Theme.Ink,30,342,width-60,36);
            Btn(card,"닫기",26,398,width-52,82,CloseVinylHelp,1);
        }

        void CloseVinylHelp()
        {
            vinylHelpOpen=false;
            if(vinylHelp==null)return;
            var background=view.GetComponent<CanvasGroup>();
            background.interactable=true;
            background.blocksRaycasts=true;
            vinylHelp.gameObject.SetActive(false);
            if(Application.isPlaying)Destroy(vinylHelp.gameObject);
            else DestroyImmediate(vinylHelp.gameObject);
            vinylHelp=null;
        }
    }
}
