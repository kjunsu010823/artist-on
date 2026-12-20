using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        void StaffCards(RectTransform list,float inner,float available)
        {
            const float gap=12;
            int count=Staff.Length;
            float width=(inner-gap*(count-1))/count;
            float height=Mathf.Min(224,available-128);
            float infoHeight=Mathf.Min(146,available-height-gap);
            float top=(available-height-gap-infoHeight)*.5f;
            var atlas=Resources.Load<Texture2D>(AgencyWorld.Art+"Staff");
            var rims=new Image[count];
            var badges=new RectTransform[count];

            // 创立教程已签约的职员在 C 级也保留席位。B 级门槛只针对空缺。
            bool Locked(int i)=>a.staff[i]<0 && i!=0 && a.rank<1;
            bool RequiresRank(int i)=>Locked(i) || a.staff[i]>=a.rank;
            long Price(int i)=>i==0 && a.staff[i]<0?0:StaffCost(a.staff[i]);
            int Recommend()
            {
                if(a.artists.Count==0)return -1;
                int best=-1;
                for(int i=0;i<count;i++)
                {
                    if(RequiresRank(i) || Price(i)>a.money)continue;
                    if(best<0 || a.staff[i]<a.staff[best])best=i;
                }
                return best;
            }

            // 与 StudioStaff 共用四列图集，截取上身。无需生成临时精灵。
            Rect Crop(int i)=>new((i+.1f)/count,.4f,.8f/count,.6f);
            RawImage Portrait(Transform parent,int index,float x,float y,float size)
            {
                var image=Ui.Node(parent,"Staff portrait").gameObject.AddComponent<RawImage>();
                Ui.Place(image,x,y,size,size);
                image.texture=atlas;
                image.uvRect=Crop(index);
                image.raycastTarget=false;
                return image;
            }

            int selected=Mathf.Max(0,Recommend());
            var info=Plate(list,"Staff detail",0,top+height+gap,inner,infoHeight,Theme.Hex(0x1C2332),16);
            float mid=infoHeight*.5f;
            var preview=Portrait(info,selected,10,mid-47,94);
            const float actionWidth=144;
            float labelWidth=inner-actionWidth-140;
            var title=Txt(info,"",22,Theme.Ink,114,mid-49,labelWidth,34,true);
            var effect=Txt(info,"",20,Theme.Ink,114,mid-15,labelWidth,32);
            var cost=Txt(info,"",19,Theme.Muted,114,mid+17,labelWidth,30);
            var action=Btn(info,"",inner-actionWidth-14,mid-34,actionWidth,68,()=>{
                if(RequiresRank(selected)){Go(Page.Profile);return;}
                var error=a.Hire(selected);
                if(error!=""){Notify(error);return;}
                Done(Staff[selected]+"   ·   "+Grades[a.staff[selected]]+" 랭크");
            });

            float artHeight=height-70;
            float size=Mathf.Min(width-8,artHeight-4);
            for(int i=0;i<count;i++)
            {
                int index=i;
                int grade=a.staff[i];
                var slot=Ui.Place(Ui.Node(list,"Room slot "+i),i*(width+gap),top,width,height);
                var card=Btn(slot,"",0,0,width,height,()=>{selected=index;Bind();});
                card.name="Staff card "+i;
                card.image.color=grade>=0?Theme.Hex(0x30374B):Theme.Hex(0x1B2232);
                if(grade>=0)Portrait(card.transform,i,(width-size)*.5f,artHeight-size,size);
                else Ui.Icon(card.transform,Locked(i)?"lock":"plus",36,Theme.Muted,(width-36)*.5f,(artHeight-36)*.5f);
                Txt(card.transform,Staff[i],22,Theme.Ink,4,artHeight+2,width-8,32,true,true);
                string state=grade>=0?Grades[grade]+" 랭크":Locked(i)?"B부터 채용":"미채용";
                Txt(card.transform,state,19,grade>=0?Mint:Theme.Muted,4,artHeight+33,width-8,30,true,true);
                var badge=badges[i]=Plate(card.transform,"Staff recommendation",7,artHeight-31,52,28,Mint,8);
                Txt(badge,"추천",18,Theme.TealInk,0,0,52,28,true,true);
                rims[i]=Ui.Shape(card.transform,"Selection",Shapes.Ring(15,2.5f),Theme.LineStrong);
                Ui.Fill(rims[i].rectTransform);
            }

            void Bind()
            {
                int suggested=Recommend();
                for(int i=0;i<count;i++)
                {
                    rims[i].color=i==selected?Theme.AmberTop:Theme.LineStrong;
                    badges[i].gameObject.SetActive(i==suggested);
                }
                int grade=a.staff[selected];
                bool maximum=grade==Grades.Length-1;
                bool gated=RequiresRank(selected);
                long price=Price(selected);
                preview.uvRect=Crop(selected);
                title.text=Staff[selected]+(grade<0?"  ·  채용 후보":"  ·  "+Grades[grade]+" 랭크");
                effect.text=Role[selected];
                cost.color=maximum || gated?Theme.Muted:price>a.money?Theme.Coral:Theme.AmberTop;
                cost.text=maximum?"최고 랭크에 도달했어요.":gated?
                    "기획사 "+Grades[Mathf.Max(1,grade+1)]+"부터 "+(grade<0?"채용":"승급")+" 가능":
                    (grade<0?"채용비  ":"승급비  ")+(price==0?"무료":Cash(price)+"원");
                action.name="Staff action "+selected;
                action.interactable=!maximum && (gated || price<=a.money);
                string label=maximum?"최고 등급":gated?"승급 조건  ›":price>a.money?"잔액 부족":
                    grade<0?"채용":Grades[grade+1]+" 승급";
                SetOption(action,label,true,gated);
            }
            refreshRoom+=Bind;
            Bind();
        }
    }
}
