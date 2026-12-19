using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // One shell per facility. Props live in local metres and keep their origins when the office moves.
    internal static class StudioInterior
    {
        const int Beam=0x402B30, Oak=0xA56542, Brass=0xE4A467;
        static readonly int[] Wall={0xB8875D,0x405758,0x525364,0x694554,0xB36954};
        static Color Light(int rgb,float k,float gold)
        {
            Color c=Furnishing.ColorOf(rgb)*k+new Color(.45f,.28f,.13f)*gold;c.a=1;return c;
        }
        static float Glow(float x,float y,float cx,float cy,float rx,float ry)=>
            Exp(-((x-cx)*(x-cx)/(rx*rx)+(y-cy)*(y-cy)/(ry*ry)));

        static void Shell(Transform root,int id,int level)
        {
            bool lit=level>0;
            var f=new Furnishing();
            int paint=lit?Wall[id]:0x353441;
            Color At(float x,float y)
            {
                float hot=0;
                if(lit)
                {
                    if(id==2)for(int i=0;i<3;i++)hot+=.88f*Glow(x,y,-4.25f+i*3.1f,4.07f,.35f+(4.3f-y)*.46f,1.95f);
                    else hot=id switch{
                        0=>Glow(x,y,-1.35f,1.9f,1.65f,1.4f),1=>Glow(x,y,-3.6f,2.5f,1.85f,1.1f),
                        3=>Glow(x,y,-3.34f,3.82f,1.8f,.9f),_=>Glow(x,y,-4.66f,2.8f,1.45f,1.9f)};
                }
                float light=.66f+.4f*Sin(Clamp01(y/4.55f)*PI)+.11f*Cos(x*.77f)-.14f*Pow(Abs(x)/6.25f,6);
                var c=Light(paint,light,hot);
                float city=Glow(x,y,4.2f,1.96f,1.92f,1.9f);
                return Color.Lerp(c,new Color(.51f,.50f,.68f),.32f*city);
            }
            const int nx=56,ny=18;
            const float z=2.87f;
            for(int i=0;i<nx;i++)for(int j=0;j<ny;j++)
            {
                float x=12.5f*i/nx-6.25f,y=j*.25f,r=12.5f*(i+1)/nx-6.25f,t=y+.25f;
                f.Quad(new(x,y,z),new(x,t,z),new(r,t,z),new(r,y,z),At(x,y),At(x,t),At(r,t),At(r,y));
            }
            f.Box(0,2.22f,3f,12.5f,4.55f,.2f,Beam);
            f.Box(0,-.24f,0,12.5f,.45f,6.72f,0x32222B);
            f.Box(0,4.43f,0,12.5f,.28f,6.72f,0x342531);
            f.Box(0,4.25f,2.62f,12.5f,.14f,.32f,Beam);
            f.Box(0,4.32f,-3.37f,12.5f,.043f,.03f,Oak);
            f.Box(0,.116f,2.71f,12.5f,.23f,.18f,Beam);
            f.Box(0,.233f,2.69f,12.5f,.032f,.18f,Oak);
            for(int q=-1;q<=1;q+=2)f.Box(q*6.20f,2.13f,-.22f,.12f,4.4f,6.20f,Beam);
            for(int i=0;i<15;i++)
            {
                float zz=-3.14f+i*.414f;
                int rgb=lit?new[]{0xAA704E,0xB07755,0xAB7254,0x986046,0xAE775D}[i%5]:0x524044;
                f.Box(0,-.01f,zz,12.48f,.02f,.401f,rgb);
                for(int n=0;n<3;n++)f.Box(-5.95f+(i*1.6f%4)+4*n,.001f,zz,.012f,.002f,.40f,Beam);
            }
            f.Box(0,-.021f,-3.37f,12.48f,.07f,.06f,lit?Oak:Beam);
            f.Box(0,-.128f,-3.37f,12.48f,.027f,.06f,0x674142);
            f.Bake(root,"Oak floor and plaster");
            Window(root,lit);
        }

        static void Window(Transform root,bool lit)
        {
            var f=new Furnishing();
            const float x=4.3f,y=2.57f,z=2.63f;
            var tint=lit?Color.white:new Color(.42f,.45f,.60f);
            f.Quad(new(2.86f,1.22f,z),new(2.86f,3.94f,z),new(5.74f,3.94f,z),new(5.74f,1.22f,z),tint,tint,tint,tint);
            var skyline=f.Bake(root,"Seoul at dusk");
            var mp=new MaterialPropertyBlock();
            mp.SetTexture("_MainTex",Resources.Load<Texture2D>(AgencyWorld.Art+"Evening"));
            mp.SetVector("_MainTex_ST",new Vector4(.36f,.66f,.51f,.012f));
            skyline.SetPropertyBlock(mp);
            f=new Furnishing();
            foreach(int s in new[]{-1,1})
            {
                f.Box(x+1.44f*s,y,2.59f,.11f,2.82f,.18f,Beam);
                f.Box(x,y+s*1.36f,2.59f,3,.12f,.17f,Beam);
            }
            f.Box(x,y,2.55f,.066f,2.72f,.08f,Beam);
            f.Box(x,y-.28f,2.55f,2.87f,.065f,.08f,Beam);
            f.Box(x,1.16f,2.49f,3.21f,.1f,.47f,lit?Oak:Beam);
            f.Box(x,3.99f,2.52f,3.22f,.135f,.21f,lit?Oak:Beam);
            f.Bake(root,"Window frame");
        }

        static void Practice(Transform root,int lv)
        {
            var f=new Furnishing();
            for(int q=0;q<3;q++)
            {
                float x=-4.25f+q*3.1f;
                f.Box(x,4.08f,2.25f,.32f,.22f,.28f,0x322931);
                f.Box(x,3.97f,2.22f,.27f,.04f,.21f,0xFFE2AD);
            }
            f.Bake(root,"Three pin lights");
            f=new Furnishing();
            f.Box(-5.32f,.62f,1.47f,1.25f,1.22f,.74f,0x322A31);
            f.Box(-5.32f,.52f,1.067f,1.10f,.86f,.072f,0x615259);
            for(int i=0;i<16;i++)f.Box(-5.82f+i*.066f,.51f,1.02f,.022f,.8f,.012f,0x453943);
            f.Box(-5.32f,1.081f,1.031f,1.1f,.125f,.04f,0x9F684D);
            for(int i=0;i<5;i++)f.Disc(-5.72f+i*.16f,1.08f,.99f,.041f,.043f,.035f,Brass);
            f.Box(-5.32f,1.26f,1.46f,.46f,.066f,.15f,Beam);
            f.Bake(root,"Combo amp");
            if(lv>=2)
            {
                f=new Furnishing();
                f.Box(-.93f,2.45f,2.73f,6.64f,2.35f,.16f,Beam);
                f.Box(-.93f,2.45f,2.62f,6.53f,2.23f,.08f,Oak);
                for(int k=0;k<3;k++)f.Box(-3.06f+k*2.13f,2.45f,2.54f,2.10f,2.12f,.11f,0x555466+k*0x030505);
                f.Box(-.93f,1.28f,2.51f,6.8f,.08f,.39f,Oak);
                f.Bake(root,"Rehearsal mirror");
            }
            if(lv==3)
            {
                f=new Furnishing();
                for(int k=0;k<11;k++)f.Box(-6.05f+k*.143f,2.24f,2.60f,.095f,4.04f,.23f,k%2==0?0x966049:0x784635);
                f.Box(-4.49f,2.28f,2.59f,.037f,3.92f,.12f,0xFFD894);
                f.Box(-.92f,3.75f,2.40f,6.98f,.041f,.16f,0xFCD495);
                f.Box(-.18f,.015f,-.96f,10.6f,.022f,3.6f,0x664449);
                f.Box(-.18f,.027f,-2.67f,10.35f,.002f,.04f,Brass);
                f.Bake(root,"Walnut slats and rug");
            }
        }
        internal static Transform Build(Transform parent,int id,int level)
        {
            var obj=new GameObject("Studio "+id+" Lv."+level){layer=AgencyWorld.Layer};
            var node=obj.transform;
            node.SetParent(parent,false);
            Shell(node,id,level);
            if(id==2 && level>0)Practice(node,level);
            else if(level>0)OtherStudios.Furnish(node,id,level);
            return node;
        }
        internal static void Release(Transform node)
        {
            if(node==null)return;
            node.gameObject.SetActive(false);
            foreach(var f in node.GetComponentsInChildren<MeshFilter>(true))
            {
                if(f.sharedMesh==null || !f.sharedMesh.name.StartsWith("Studio • "))continue;
                if(Application.isPlaying)Object.Destroy(f.sharedMesh);else Object.DestroyImmediate(f.sharedMesh);
            }
            if(Application.isPlaying)Object.Destroy(node.gameObject);else Object.DestroyImmediate(node.gameObject);
        }
    }
}
