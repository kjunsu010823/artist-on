using UnityEngine;
using UnityEngine.UI;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        ScoutSigning scoutSigning;

        // 계약은 이미 저장됐다. 회전 시에는 같은 결과와 재생 시점에 새 UI만 연결한다.
        sealed class ScoutSigning
        {
            internal readonly int id,before,after;
            internal bool IsNew=>before<0;
            internal float elapsed;
            internal RectTransform previous,hero,accent;
            internal Image halo;
            internal Image[] sparks;
            internal ScoutSigning(int id,int before,int after)
            {
                this.id=id;this.before=before;this.after=after;
            }

            internal void Tick(float dt)
            {
                elapsed+=dt;
                float t=elapsed;
                float entry=Mathf.Clamp01((t-(IsNew?0:.32f))/.38f);
                float ease=1-Mathf.Pow(1-entry,3);
                float pop=Mathf.Sin(Mathf.PI*entry);
                if(!IsNew)
                {
                    float lead=Mathf.SmoothStep(0,1,t/.29f);
                    previous.localScale=Vector3.one*(.85f+lead*.15f);
                    previous.anchoredPosition=Vector2.right*((1-lead)*32);
                }
                hero.localScale=Vector3.one*(ease+.085f*pop);
                hero.anchoredPosition=(IsNew?Vector2.down:Vector2.left)*(1-ease)*54;
                float label=Mathf.Clamp01((t-(IsNew?.28f:.17f))/.24f);
                accent.localScale=Vector3.one*(label+.18f*Mathf.Sin(label*Mathf.PI));
                float beat=.5f-.5f*Mathf.Cos(t*2.8f);
                halo.canvasRenderer.SetAlpha(ease*(after==3?.72f:after==2?.58f:.36f)+beat*.1f);
                halo.rectTransform.localScale=Vector3.one*(.95f+.025f*beat+.1f*pop);
                float burst=Mathf.Clamp01((t-(IsNew?.24f:.54f))/.58f);
                for(int i=0;i<sparks.Length;i++)
                {
                    float angle=i*2.4f;
                    var ray=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    ray/=Mathf.Max(Mathf.Abs(ray.x),Mathf.Abs(ray.y));
                    var star=sparks[i].rectTransform;
                    float wave=Mathf.Sin(t*3+i*1.7f);
                    star.anchoredPosition=Vector2.Scale(ray,hero.rect.size)*.5f+
                        ray*(7+burst*(9+i%4*4)+wave*3);
                    star.localScale=Vector3.one*(.62f+.4f*wave+.68f*Mathf.Sin(burst*Mathf.PI))*ease;
                }
            }
        }

        void ShowScoutSigning()
        {
            var s=scoutSigning;
            Color tint=Puzzles.BoardColor(s.after);
            float cx=w/2,cy=h/2+8;
            float gap=Mathf.Clamp(w*.10f,78,114);
            float width=Mathf.Min((h-296)*.68f,s.IsNew?Mathf.Min(424,w*.62f):Mathf.Min(365,(w-gap-60)/2));
            float height=width/.68f;
            float offset=s.IsNew?0:(width+gap)/2;
            float top=cy-height/2;
            var sky=Plate(view,"Studio",0,0,w,h,Color.white,0).gameObject.AddComponent<VerticalGradient>();
            sky.Top=Theme.Hex(0x213455);sky.Bottom=Theme.Hex(0x090F20);
            float discSize=height*1.74f;
            var disc=Ui.Shape(view,"Record",ScoutArt.Vinyl,Theme.Alpha(tint,.21f),Image.Type.Simple);
            Ui.Place(disc,cx-discSize/2,cy-discSize/2,discSize,discSize);
            float titleY=top-126;
            Color highlight=s.IsNew?Mint:tint;
            Txt(view,s.IsNew?"신규 영입":"잠재력 상승",42,Theme.Ink,0,titleY,w,68,true,true);
            for(int i=0;i<7;i++)
            {
                float bar=10+22*Mathf.Abs(Mathf.Sin(i*1.95f));
                float x=122+i*10;
                Color ink=Theme.Alpha(highlight,1-i*.12f);
                Plate(view,"Wave",cx-x-5,titleY+34-bar/2,5,bar,ink,3);
                Plate(view,"Wave",cx+x,titleY+34-bar/2,5,bar,ink,3);
            }

            RectTransform Card(float center,int grade,bool old)
            {
                var anchor=Ui.Place(Ui.Node(view,old?"Before":"After"),center-width/2,top,width,height);
                var card=Ui.Fill(Ui.Node(anchor,"Illustration"));
                Color color=Puzzles.BoardColor(grade);
                if(!old)
                {
                    var light=grade<2?ScoutArt.SoftAura:ScoutArt.Aura(grade==3);
                    s.halo=Ui.Shape(card,"Radiance",light,grade<2?color:Color.white,Image.Type.Simple);
                    Ui.Fill(s.halo.rectTransform,-width*.5f,-height*.36f,-width*.5f,-height*.36f);
                }
                Ui.Fill(Ui.Portrait(card,Portraits.Find(Names[s.id]),12));
                if(old)Plate(card,"Shade",0,0,width,height,Theme.Hex(0x081229,.34f),12);
                Ui.Fill(Ui.Portrait(card,ScoutArt.Fade,12));
                PotentialRim(card,grade);
                Txt(card,Names[s.id],30,Theme.Ink,0,height-112,width,44,true,true);
                Txt(card,"잠재 "+Grades[grade],33,color,0,height-70,width,49,true,true);
                return card;
            }

            if(!s.IsNew)s.previous=Card(cx-offset,s.before,true);
            s.hero=Card(cx+offset,s.after,false);
            if(s.IsNew)
            {
                var badge=Ui.Place(Ui.Node(s.hero,"New artist"),width-108,-23,130,54);
                s.accent=Ui.Fill(Ui.Node(badge,"Stamp"));
                s.accent.localRotation=Quaternion.Euler(0,0,-9);
                Plate(s.accent,"Mint",0,0,130,54,Mint,12);
                Txt(s.accent,"NEW",32,Night,0,0,130,54,true,true);
            }
            else
            {
                var direction=Ui.Place(Ui.Node(view,"Direction"),cx-gap/2,cy-44,gap,88);
                s.accent=Ui.Fill(Ui.Node(direction,"Arrow"));
                var discArrow=Ui.Shape(s.accent,"Center",Shapes.Circle,Night,Image.Type.Simple);
                Ui.Place(discArrow,gap/2-30,14,60,60);
                Txt(s.accent,"→",46,tint,0,0,gap,88,true,true);
            }
            s.sparks=new Image[s.after==3?20:s.after==2?12:8];
            for(int i=0;i<s.sparks.Length;i++)
            {
                var star=Ui.Shape(s.hero,"Glint",ScoutArt.Star,Color.Lerp(tint,Color.white,.7f),Image.Type.Simple);
                star.rectTransform.sizeDelta=Vector2.one*(i%3==0?30:15);
                s.sparks[i]=star;
            }
            if(!s.IsNew)
            {
                void Tag(RectTransform card,string label,Color ink)
                {
                    var tag=Plate(card,label,width/2-66,-52,132,39,Night,12);
                    Txt(tag,label,22,ink,0,0,132,39,true,true);
                }
                Tag(s.previous,"BEFORE",Theme.Ink);
                Tag(s.hero,"AFTER",tint);
            }
            Btn(view,"확인",cx-156,top+height+42,312,72,()=>Go(scoutOrigin),1);
            s.Tick(0);
        }
    }
}
