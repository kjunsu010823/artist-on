using UnityEngine;
using MusicTycoon.Core.UI.Kit;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class AlbumPlayer
    {
        bool pickingDuet;
        int duetTier,duetA,duetB;
        long duetBonus;

        void SelectPair(float w,float h)
        {
            float width=Mathf.Min(680,w-40),height=Mathf.Min(h-36,650);
            void Close(){pickingDuet=false;Draw();}
            var box=Overlay(w,h,width,height,Close);
            Word(box,"듀오 녹음",29,Mint,24,14,width-48,47,true);
            Word(box,"친밀도 10점부터 듀오를 선택해요. 일반 2인 발매는 파트를 직접 배정하세요.",19,Theme.Ink,24,61,width-48,44);
            float gap=(height-207)/6;
            int pos=0;
            for(int x=0;x<3;x++)
            for(int y=x+1;y<4;y++)
            {
                var left=Find(x);var right=Find(y);
                if(left==null || right==null)continue;
                int value=agency.BondPoints(x,y),tier=agency.Friendship(x,y);
                bool ready=Ready(left)&&Ready(right),unlocked=tier>0;
                float rowHeight=gap-6,size=Mathf.Min(61,rowHeight-4);
                var row=Block(box,"Duo "+x+y,20,112+gap*pos++,width-40,rowHeight,
                    unlocked ? Theme.Hex(0x193938) : Theme.Raised,12);
                Portrait(row,left,8,(rowHeight-size)/2,size);
                Portrait(row,right,7+size,(rowHeight-size)/2,size);
                float offset=17+size*2;
                Word(row,left.name+"  ×  "+right.name,20,Theme.Ink,offset,0,width-offset-306,rowHeight,true);
                Word(row,value+" / 30",18,unlocked?Mint:Theme.Muted,width-302,0,83,rowHeight,true,TextAnchor.MiddleCenter);
                string detail=!unlocked?"친밀도 "+(10-value)+" 더":!ready?"회복 필요":"순수익 +"+tier*10+"%  ›";
                Word(row,detail,19,unlocked&&ready?Mint:Theme.Muted,width-218,0,162,rowHeight,true,TextAnchor.MiddleRight);
                if(unlocked && ready)Hit(row,()=>{
                    if(!Ready(left)||!Ready(right)||agency.Friendship(left.id,right.id)==0){Draw();return;}
                    pickingDuet=false;
                    Arrange(true,(1<<left.id)|(1<<right.id));
                    feedback="";save?.Invoke();Draw();
                });
            }
            if(pos==0)Word(box,"두 번째 멤버를 영입하면 조합을 볼 수 있어요.",21,Theme.Muted,18,118,width-36,height-228,false,TextAnchor.MiddleCenter);
            KeyButton(box,"듀오 닫기","편성으로 돌아가기",20,height-82,width-40,62,Close);
        }

        void DuetArt(float cx,float area,float w)
        {
            float size=Mathf.Min(area,w-64,520);
            var cover=Block(body,"Duo cover",cx-size/2,84+(area-size)/2,size,size,Theme.Hex(0x223646),22);
            var pair=Block(cover,"Pair",size*.045f,size*.18f,size*.91f,size*.60f,Theme.Hex(0x364260),15);
            Portrait(pair,Find(duetA),size*.006f,size*.066f,size*.45f);
            Portrait(pair,Find(duetB),size*.454f,size*.066f,size*.45f);
            Word(cover,"D U O    /    "+Genre[Style],20,Mint,0,0,size,size*.18f,true,TextAnchor.MiddleCenter);
            Word(cover,Find(duetA).name+"   ×   "+Find(duetB).name,25,Theme.Ink,0,size*.78f,size,size*.22f,true,TextAnchor.MiddleCenter);
        }
    }
}
