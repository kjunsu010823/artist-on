using UnityEngine;
using V3=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 附件和主体在同一个网格内烘焙，升级不增加渲染器，也不移动手指或鼓槌的接触面。
    internal sealed partial class SessionGear
    {
#if UNITY_EDITOR
        internal int VertexCount
        {
            get
            {
                int count=0;
                foreach(var mesh in meshes)if(mesh!=null)count+=mesh.vertexCount;
                return count;
            }
        }
#endif
        void KeyboardCase(Furnishing f,bool synth)
        {
            bool live=Level==3;
            int panel=synth?(live?0x514182:0x353157):(live?0xF3CDA0:0x8F4934);
            int trim=synth?Mint:Gold;
            float y=synth?.749f:.702f;
            f.Box(0,y,-.372f,2.026f,synth?.154f:.235f,.35f,panel);
            f.Box(0,y-.061f,-.552f,1.95f,.021f,.017f,trim);
            if(synth)
            {
                f.Box(0,y,-.55f,.741f,.125f,.023f,Black);
                for(int i=-4;i<=4;i++)
                {
                    float h=.098f-.019f*(Abs(i+1)%3);
                    f.Box(i*.068f,y-.046f+h*.5f,-.566f,.042f,h,.012f,i<2?Mint:Gold);
                }
            }
            else
            {
                f.Box(0,y+.012f,-.553f,.43f,.096f,.02f,Ink);
                for(int i=-2;i<=2;i++)f.Box(i*.05f,y+.012f,-.57f,.024f,.086f-.026f*Abs(i),.018f,Gold);
            }
            for(int s=-1;s<=1;s+=2)
            {
                if(!synth)
                {
                    f.Box(s*.835f,.493f,-.337f,.248f,.863f,.325f,panel);
                    f.Box(s*.83f,.355f,-.506f,.161f,.39f,.019f,live?0xA05B3B:0x5F372E);
                    f.Box(s*.834f,.055f,-.346f,.285f,.11f,.367f,Ink);
                    f.Box(s*.834f,.117f,-.346f,.273f,.038f,.36f,trim);
                }
                else
                {
                    for(int i=0;i<4;i++)
                        f.Rod(new V3(s*(.55f+.108f*i),y,-.542f),new V3(s*(.55f+.108f*i),y,-.57f),.031f,i==0?Red:Steel);
                }
                if(!live)continue;
                f.Box(s*1.058f,.905f,-.323f,.173f,.457f,.43f,Ink);
                f.Box(s*1.057f,.929f,-.542f,.136f,.397f,.037f,panel);
                f.Box(s*1.058f,1.149f,-.324f,.171f,.042f,.409f,trim);
                if(synth)
                {
                    for(int i=0;i<3;i++)f.Box(s*1.058f,.835f+.097f*i,-.57f,.078f,.066f,.027f,i==0?Gold:Mint);
                    f.Rod(new(s*.611f,.067f,-.287f),new(s*1.048f,.772f,-.287f),.038f,Mint);
                }
                else
                {
                    f.Box(s*1.055f,.873f,-.57f,.042f,.238f,.023f,Gold);
                    f.Box(s*.837f,1.146f,-.171f,.25f,.298f,.071f,Ink);
                    f.Box(s*.837f,1.302f,-.174f,.277f,.035f,.101f,Gold);
                    f.Box(s*.835f,1.173f,-.212f,.142f,.147f,.021f,panel);
                }
            }
        }

        void Monitor(Furnishing f)
        {
            bool live=Level==3;
            int trim=live?Gold:Steel;
            float x=live?.843f:.78f;
            float height=live?.758f:.497f;
            float radius=live?.184f:.127f;
            f.Box(x,height*.5f,-.133f,live?.55f:.418f,height,.33f,Black);
            f.Box(x,height*.504f,-.308f,live?.49f:.36f,height-.068f,.021f,Slate);
            f.Box(x,height-.089f,-.325f,live?.49f:.36f,.093f,.019f,trim);
            for(int i=-1;i<=1;i++) f.Box(x+i*.093f,height-.089f,-.339f,.041f,.05f,.022f,i==1?Red:Ink);
            V3 p=new(x,radius+.059f,-.319f);
            f.Rod(p,p+V3.back*.024f,radius,trim);
            f.Rod(p+V3.back*.024f,p+V3.back*.04f,radius*.85f,Ink);
            f.Disc(x,p.y,-.353f,radius*.443f,radius*.443f,.033f,live?Mint:Steel);
            if(!live)return;
            f.Box(x,.525f,-.331f,.381f,.086f,.032f,Black);
            f.Box(x,.525f,-.355f,.283f,.033f,.018f,Mint);
            f.Box(.79f,.054f,-.52f,.542f,.093f,.215f,Ink);
            for(int i=-1;i<=1;i++)
                f.Box(.79f+i*.154f,.114f,-.52f,.128f,.049f,.184f,i<0?Gold:i==0?Red:Mint);
            f.Rod(new V3(.97f,.021f,-.36f),new V3(1.163f,.021f,-.376f),.018f,Black);
            f.Rod(new V3(1.163f,.021f,-.376f),new V3(1.034f,.021f,-.521f),.018f,Black);
        }

        void Grille(Furnishing f)
        {
            int trim=Level==3?Gold:Mint;
            f.Rod(V3.down*.158f,V3.down*.119f,.072f,trim);
            for(int s=-1;s<=1;s+=2)
            {
                V3 p=new(.145f*s,-.04f,0);
                f.Rod(V3.down*.152f,p,.018f,trim);
                f.Rod(p,p+V3.up*.093f,.018f,trim);
                f.Rod(p,p+V3.left*(.045f*s),.024f,Ink);
            }
            if(Level!=3)return;
            f.Rod(V3.down*.196f,V3.down*.151f,.077f,Gold);
            for(int i=-1;i<=1;i++)f.Box(0,i*.04f,-.119f,.153f-Abs(i)*.026f,.017f,.014f,Ink);
        }

        void FloorToms(Furnishing f)
        {
            bool live=Level==3;
            int trim=live?Gold:Steel;
            for(int s=-1;s<=1;s+=2)
            {
                V3 p=new(s*.845f,.672f,-.456f);
                for(int j=-1;j<=1;j+=2)
                    f.Rod(p+new V3(j*.152f,-.189f,0),new V3(p.x+j*.197f,.019f,p.z),.019f,Steel);
                f.Rod(p-V3.up*.291f,p,.207f,live?0x016966:0x364372);
                f.Rod(p-V3.up*.041f,p,.218f,trim);
                f.Rod(p-V3.up*.28f,p-V3.up*.248f,.214f,trim);
                f.Rod(p,p+V3.up*.013f,.188f,Ivory);
                if(!live)continue;
                V3 c=new(s*1.023f,1.467f,-.247f);
                f.Rod(new V3(.839f*s,.737f,-.36f),c,.021f,Steel);
                f.Disc(c.x,c.y,c.z,.183f,.031f,.151f,Gold);
                f.Disc(c.x,c.y+.031f,c.z,.073f,.039f,.069f,Ivory);
                f.Rod(c,c+V3.up*.09f,.024f,Ink);
            }
        }

        void Inlay(Furnishing f,float length,bool bass)
        {
            bool live=Level==3;
            int trim=live?Gold:Ivory;
            for(int s=-1;s<=1;s+=2)
            {
                f.Box(.535f*length,s*.076f,-.136f,.707f*length,.013f,.012f,trim);
                f.Box(length-.017f,s*.074f,-.129f,.211f,.027f,.021f,trim);
            }
            f.Box(length+.093f,0,-.073f,.053f,.182f,.144f,trim);
            f.Box(-.31f,0,-.15f,.052f,.136f,.011f,trim);
            if(!live)return;
            float r=bass?.34f:.262f;
            for(int s=-1;s<=1;s+=2)
            {
                V3 a=new(-.369f,.661f*r*s,-.092f);
                V3 b=new(-.207f,.925f*r*s,-.076f);
                f.Rod(a,b,.017f,Gold);
                f.Rod(b,new V3(-.065f,.813f*r*s,-.074f),.017f,Gold);
            }
            f.Box(length+.133f,0,-.073f,.066f,.125f,.092f,Ink);
            f.Box(length+.164f,0,-.073f,.042f,.093f,.106f,Gold);
            if(bass)f.Box(-.145f,0,-.134f,.068f,.169f,.033f,Gold);
            else f.Disc(-.181f,-.157f,-.076f,.131f,.068f,.039f,Ink);
        }
    }
}
