using UnityEngine;
using UnityEngine.UI;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using static MusicTycoon.ArtistOn.Agency;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        sealed class ScoutCard
        {
            internal RectTransform sheet,back,front;
            internal Image rim,inset,label,badge,aura,glint;
            internal Text caption,grade,upgrade;
            internal GameObject dim;
            internal Button hit;
            internal bool eligible,compact;
            internal Image[] motes;
            internal Vector2 launch;
            int tint=-2;

            void SetGrade(int value,bool raised)
            {
                if(tint==value)return;
                tint=value;
                Color ink=value<0?Theme.Hex(0x889FC4):Puzzles.BoardColor(value);
                rim.color=badge.color=label.color=upgrade.color=ink;
                inset.color=Theme.Alpha(ink,value==3?.96f:.48f);
                grade.text=value<0?"":Grades[value].ToString();
                badge.gameObject.SetActive(value>=0);
                upgrade.gameObject.SetActive(raised);
                aura.enabled=value>=2;
                if(aura.enabled)aura.sprite=ScoutArt.Aura(value==3);
                for(int i=0;i<motes.Length;i++)
                    motes[i].enabled=value==3 || value==2 && i<4;
            }

            internal void Render(ScoutDraw draw,int index)
            {
                float t=draw.time;
                var r=draw.offers[index];
                float entry=Mathf.Clamp01((t-index*ScoutDraw.Stagger)/ScoutDraw.Entry);
                if(sheet.gameObject.activeSelf!=(entry>0))sheet.gameObject.SetActive(entry>0);
                if(entry<=0)return;
                bool raised=r.grade>r.original && t>=draw.rise;
                int level=t<draw.rims?-1:raised?r.grade:r.original;
                SetGrade(level,raised);
                float pulse=raised?Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-draw.rise)/ScoutDraw.Pulse)):0;
                float turn=draw.turning==index?Mathf.Clamp01((t-draw.flipStart)/ScoutDraw.FlipTime):0;
                bool open=draw.opened[index] || turn>=.5f;
                if(front.gameObject.activeSelf!=open)
                {
                    front.gameObject.SetActive(open);
                    back.gameObject.SetActive(!open);
                    inset.enabled=!open || level==3;
                }
                // 两面在侧向最窄处切换。外层按钮和光晕的位置始终不动。
                float angle=180*Mathf.SmoothStep(0,1,turn);
                sheet.localRotation=Quaternion.Euler(0,0,(1-entry)*-9);
                sheet.anchoredPosition=launch*Mathf.Pow(1-entry,3)+Vector2.up*(pulse*10);
                float faceWidth=Mathf.Max(.025f,Mathf.Abs(Mathf.Cos(angle*Mathf.Deg2Rad)));
                sheet.localScale=new Vector3(faceWidth,1,1)*(.78f+.22f*entry+pulse*.055f+.04f*Mathf.Sin(turn*Mathf.PI));
                if(level<0){glint.enabled=false;return;}
                bool s=level==3;
                float start=raised?draw.rise:draw.rims;
                float sweep=Mathf.Clamp01((t-start)/ScoutDraw.Pulse);
                glint.enabled=s || sweep<1;
                if(glint.enabled)
                {
                    glint.rectTransform.anchoredPosition=new Vector2(-12-(1-sweep)*(sheet.rect.width-24),-5);
                    if(!s)glint.rectTransform.localScale=Vector3.one*Mathf.Sin(sweep*Mathf.PI)*(level<2?.6f:.94f);
                }
                if(level<2)return;
                float wave=.5f-.5f*Mathf.Cos(t*(s?2.42f:1.75f)+index*1.3f);
                var ink=Puzzles.BoardColor(level);
                float bloom=Mathf.Clamp01((t-start)*3.2f);
                aura.canvasRenderer.SetAlpha(bloom*(s?.84f+.16f*wave:.64f+.31f*wave));
                aura.rectTransform.localScale=new Vector3(faceWidth,1,1)*(1+wave*(s?.042f:.018f)+pulse*.05f);
                if(s)glint.rectTransform.localScale=Vector3.one*(.58f+wave*.6f+pulse*.4f);
                float width=sheet.rect.width,height=sheet.rect.height;
                for(int i=0;i<(s?motes.Length:4);i++)
                {
                    float u=Mathf.Repeat(t*.43f+i*.382f+index*.13f,1);
                    float f=Mathf.Repeat(.17f+i*.618f,1);
                    float dx=(i%4) switch {0=>-.55f,1=>.55f,_=>f-.5f};
                    float dy=(i%4) switch {2=>.55f,3=>-.51f,_=>f-.5f};
                    var rect=motes[i].rectTransform;
                    rect.anchoredPosition=new Vector2(dx*width,dy*height+(u-.4f)*38)*(1+pulse*.14f);
                    motes[i].color=Theme.Alpha(Color.Lerp(ink,Color.white,.58f),Mathf.Sin(u*Mathf.PI)*bloom);
                }
            }
        }

        ScoutCard BuildScoutCard(RectTransform stage,RectTransform lights,int i,float x,float y,float width,float height)
        {
            var d=scoutDraw;
            var r=d.offers[i];
            var c=new ScoutCard{compact=width<156};
            var slot=Ui.Place(Ui.Node(stage,"Resume "+i),x,y,width,height);
            c.hit=Ui.Touch(slot,()=>PickScout(d,i));
            c.launch=new Vector2(stage.rect.width*.5f-x-width*.5f,-height*.23f);
            var effects=Ui.Place(Ui.Node(lights,"Aura "+i),x,y,width,height);
            c.aura=Ui.Shape(effects,"Halo",null,Color.white,Image.Type.Simple);
            Ui.Fill(c.aura.rectTransform,-width*.5f,-height*.36f,-width*.5f,-height*.36f);
            c.aura.enabled=false;
            c.motes=new Image[r.grade==3?16:r.grade==2?4:0];
            for(int j=0;j<c.motes.Length;j++)
            {
                var dot=Ui.Shape(effects,"Spark",ScoutArt.Star,Color.white,Image.Type.Simple);
                dot.rectTransform.sizeDelta=Vector2.one*(j%3==0?19:10);
                dot.enabled=false;
                c.motes[j]=dot;
            }
            var sheet=c.sheet=Ui.Fill(Ui.Node(slot,"Card"));
            var back=c.back=Plate(sheet,"Sleeve",0,0,width,height,Color.white);
            var bg=back.gameObject.AddComponent<VerticalGradient>();
            bg.Top=Theme.Hex(0x354C73);bg.Bottom=Theme.Hex(0x182843);
            float disc=Mathf.Min(width*.71f,height*.48f);
            float cx=width*.5f,cy=height*.445f;
            Image Disc(string name,Sprite sprite,float diameter,Color color)
            {
                var image=Ui.Shape(back,name,sprite,color,Image.Type.Simple);
                Ui.Place(image,cx-diameter/2,cy-diameter/2,diameter,diameter);
                return image;
            }
            Disc("Sleeve inset",Shapes.Circle,disc+10,Theme.Hex(0x17223B));
            Disc("Vinyl",ScoutArt.Vinyl,disc,Color.white);
            c.label=Disc("Center",Shapes.Circle,disc*.39f,Color.white);
            Disc("Spindle",Shapes.Circle,disc*.068f,Night);
            Txt(back,"ARTIST ON",Mathf.Clamp((int)(width*.117f),20,28),Theme.Ink,
                5,height*.768f-16,width-10,34,true,true);
            Txt(back,(i+1).ToString("00"),20,Theme.Muted,2,height*.89f-16,width-4,31,false,true);

            c.front=Ui.Fill(Ui.Node(sheet,"Candidate"));
            c.front.gameObject.SetActive(false);
            Ui.Fill(Ui.Portrait(c.front,Portraits.Find(Names[r.id]),16));
            c.dim=Plate(c.front,"Already owned",0,0,width,height,Theme.Hex(0x0B1425,.32f)).gameObject;
            Ui.Fill(Ui.Portrait(c.front,ScoutArt.Fade,16));
            Txt(c.front,Names[r.id],Mathf.Clamp((int)(width*.14f),23,31),Theme.Ink,4,height-(c.compact?107:86),width-8,40,true,true);
            c.caption=Txt(c.front,"",21,Theme.Ink,4,height-(c.compact?72:48),width-8,c.compact?61:33,true,true);
            c.rim=Ui.Shape(sheet,"Rarity",Shapes.Ring(16,3.5f),Color.white);
            Ui.Fill(c.rim.rectTransform);
            c.inset=Ui.Shape(sheet,"Filigree",Shapes.Ring(10,1.5f),Color.white);
            Ui.Fill(c.inset.rectTransform,8,8,8,8);
            float badge=Mathf.Clamp(width*.213f,34,48);
            c.badge=Ui.Shape(sheet,"Grade",Shapes.Fill(8),Color.white);
            Ui.Place(c.badge,12,12,badge,badge);
            c.grade=Txt(c.badge.transform,"",Mathf.RoundToInt(badge*.73f),Night,0,-1,badge,badge,true,true);
            c.upgrade=Txt(sheet,$"{Grades[r.original]} → {Grades[r.grade]}",25,Theme.AmberTop,
                0,-49,width,39,true,true);
            c.glint=Ui.Shape(sheet,"Star",ScoutArt.Star,Theme.Hex(0xFFFADE),Image.Type.Simple);
            c.glint.rectTransform.anchorMin=c.glint.rectTransform.anchorMax=Vector2.one;
            c.glint.rectTransform.sizeDelta=Vector2.one*59;
            c.glint.rectTransform.anchoredPosition=new Vector2(-12,-6);
            return c;
        }
    }
}
