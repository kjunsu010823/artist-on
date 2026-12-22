using System;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // 所有候选人共用纹理，播放时只改变透明度和变换，不创建材质或粒子对象。
    static class ScoutArt
    {
        static Sprite vinyl, purple, gold, soft, star, fade;

        static Sprite Bake(ref Sprite sprite,string name,int w,int h,Func<float,float,Color> sample)
        {
            if(sprite!=null)return sprite;
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
                pixels[y*w+x]=sample((x+.5f)*2/w-1,(y+.5f)*2/h-1);
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false) {
                name=name,hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
            sprite=Sprite.Create(texture,new Rect(0,0,w,h),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
            sprite.hideFlags=HideFlags.HideAndDontSave;
            return sprite;
        }
        internal static Sprite Vinyl=>Bake(ref vinyl,"Scout LP",256,256,(x,y)=>{
            float r=Mathf.Sqrt(x*x+y*y);
            float stripe=Mathf.Abs(.61f*x+.79f*y);
            float light=.09f+.065f*Mathf.Sin(118*r)+.43f*Mathf.Exp(-stripe*stripe*28);
            light+=.52f*Mathf.Clamp01(1-Mathf.Abs(r-.981f)*90);
            return new Color(light*.81f,light,light*1.34f+.055f,Mathf.Clamp01((1-r)*100));
        });
        internal static Texture Fade=>Bake(ref fade,"Portrait shade",96,96,(_,y)=>
            new Color(.025f,.048f,.11f,Mathf.SmoothStep(.97f,0,Mathf.InverseLerp(-.69f,.09f,y)))).texture;
        internal static Sprite Star=>Bake(ref star,"Scout glint",48,48,(x,y)=>{
            float r=x*x+y*y;
            float beam=Mathf.Exp(-150*Mathf.Min(x*x,y*y));
            return new Color(1,1,1,(beam+Mathf.Exp(-r*18))*Mathf.Clamp01(1-r));
        });
        internal static Sprite SoftAura=>Bake(ref soft,"Scout soft light",192,256,(x,y)=>
            new Color(1,1,1,Light(x,y,false).a));
        internal static Sprite Aura(bool rare)=>rare?
            Bake(ref gold,"S radiance",192,256,(x,y)=>Light(x,y,true)):
            Bake(ref purple,"A radiance",192,256,(x,y)=>Light(x,y,false));

        static Color Light(float x,float y,bool rare)
        {
            // 以卡片半宽为单位，外圈长宽为卡片的 2 倍及 1.72 倍。
            x*=2;y*=2.58f;
            float dx=Mathf.Max(0,Mathf.Abs(x)-.84f),dy=Mathf.Max(0,Mathf.Abs(y)-1.34f);
            float d=Mathf.Max(0,Mathf.Sqrt(dx*dx+dy*dy)-.16f);
            float baseLight=Mathf.Exp(-d*(rare?4:6));
            float core=Mathf.Exp(-d*(rare?7:12));
            float floor=Mathf.Exp(-x*x*1.6f-Mathf.Pow((y+1.58f)*24,2));
            float rays=0;
            if(rare)
            {
                float angle=Mathf.Atan2(y,x);
                rays=Mathf.Pow(Mathf.Abs(Mathf.Sin(25*angle)*Mathf.Cos(9*angle)),5)*.44f*Mathf.Exp(-d*2.7f);
            }
            Color hue=rare?new Color(1,.54f,.06f):new Color(.61f,.27f,1);
            Color c=Color.Lerp(hue,rare?new Color(1,.97f,.61f):new Color(.93f,.79f,1),core+.6f*floor+rays);
            c.a=Mathf.Clamp01(baseLight*(rare?1.25f:1.03f)+rays+floor*.46f)*Mathf.Clamp01((.8f-d)*4);
            return c;
        }
    }
}
