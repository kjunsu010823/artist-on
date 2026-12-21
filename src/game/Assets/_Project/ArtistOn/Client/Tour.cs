using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        int guideIndex;
        bool guideOnly;
        bool Guiding=>a.Touring || guideOnly;
        static readonly string[] GuideText={
            "이곳에서 매니저와 스카우터, 트레이너, 프로듀서를 관리해요.\n시설을 하나씩 열고 마지막에 매니저에게 운영을 맡겨요.",
            "블록을 배치하면 외주 보수가 올라요. 실제 근무 중에만 수익이 생겨요.\n첫 조각을 놓아 두었어요. 안내가 끝나면 외주를 시작해요.",
            "연습실을 누르면 네 슬롯에서 각자 연습할 세션을 정할 수 있어요.\n30초마다 숙련도가 오르고, 종합 랭크가 오르면 새 퍼즐이 열려요.",
            "체력이 떨어진 멤버가 이곳에서 쉬어요.\n매니저가 있으면 회복한 뒤 원래 하던 일로 돌아가요.",
            "정기 녹음은 한 명부터, 정식 발매는 네 명이 함께해요.\n해금 조건을 달성해 신곡을 내면 외주 수익이 영구적으로 3% 올라요."
        };

        void Tour()
        {
            int i=guideOnly?guideIndex:Mathf.Clamp(a.lesson-1,0,4),r=BuildOrder[i];
            focus=r;
            float height=Math.Min(h*.39f,290);
            Ui.Place(scene,0,Theme.Hud,w,h-height-Theme.Hud);
            world.Focus(r,false);world.Refresh();
            Btn(view,guideOnly?"설명 닫기":"건너뛰기",w-185,Theme.Hud+16,164,62,SkipTour);
            var card=Plate(view,"Facility guide",0,h-height,w,height,Theme.Hex(0x192134),0);
            float width=Math.Min(820,w-48),left=(w-width)/2;
            Txt(card,(i+1)+" / 5    "+Rooms[r],29,Theme.Ink,left,11,width-230,48,true);
            Txt(card,guideOnly?"시설 안내":"안내 중 지출  0원",20,Mint,left+width-224,12,224,46,true,true);
            for(int k=0;k<5;k++)Plate(card,"Step",left+k*(width+6)/5,66,(width+6)/5-6,6,k<=i?Mint:Theme.LineStrong,3);
            bool first=i==0 && !guideOnly;
            var lead=a.artists[0];
            string text=first?lead.name+"의 "+Sessions[lead.Main]+" 파트를 먼저 들어볼까요?\n바로 시작하면 시설 5곳과 매니저가 무료로 준비돼요.":GuideText[r];
            Txt(card,text,22,Theme.Ink,left,81,width,height-184);
            string next=i<4?Rooms[BuildOrder[i+1]]+(guideOnly?" 보기":" 열기   ·   무료"):guideOnly?"사옥으로":"매니저 채용하고 시작   ·   무료";
            float tourWidth=first?width*.40f:width;
            if(first)
                Btn(card,Sessions[lead.Main]+" 듣고 시작하기",left+tourWidth+14,height-94,width-tourWidth-14,72,()=>{
                    a.AdvanceTour(Now,true);
                    focus=-1;
                    Save();
                    world.Refresh();
                    Go(Page.Studio);
                    player.PreviewLineup();
                },1);
            Btn(card,first?"시설 둘러보기":next,left,height-94,tourWidth,72,()=>{
                if(guideOnly)
                {
                    if(++guideIndex==5)SkipTour();
                    else Go(Page.Home);
                    return;
                }
                a.AdvanceTour(Now);
                focus=-1;
                Done(a.Touring?"":"안내 완료  ·  아티스트를 누르면 업무를 바꿀 수 있어요.",Page.Home);
            },first?0:1);
        }
        void SkipTour()
        {
            if(guideOnly){guideOnly=false;focus=-1;Go(Page.Home);return;}
            if(a.Founding)
            {
                if(a.founderStep==FounderScenes-1){ProgressFounding(false);return;}
                Confirm("창립 안내를 마칠까요?\n남은 계약과 시설을 준비하고 〈첫눈에〉를 한 번 발매해요.",()=>ProgressFounding(true));
                return;
            }
            Confirm("시설 안내를 건너뛸까요?\n남은 시설과 첫 매니저가 무료로 열려요.",()=>{
                a.AdvanceTour(Now,true);
                focus=-1;
                Done("시설과 매니저 준비 완료  ·  설정에서 설명을 다시 볼 수 있어요.",Page.Home);
            });
        }
    }
}
