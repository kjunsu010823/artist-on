using UnityEngine;
using static UnityEngine.Mathf;
using static MusicTycoon.ArtistOn.Furnishing;

namespace MusicTycoon.ArtistOn
{
    // Stage architecture for the building camera. All props stay behind the
    // four instrument bays. The painted detail view has its own artwork.
    internal static partial class StudioInterior
    {
        const int Espresso=0x301D26, Copper=0xA55837, Honey=0xFFA64C, Ivory=0xFFF2BA;
        static readonly int[] PracticeBoards={0x9F5940,0xA25C40,0xB5724E,0x814034,0xA86349};
        internal static float SpotX(int i)=>-2.05f+i*1.43f;
        internal const float LampX=-4.11f;

        static Color PracticeWall(float x,float y)
        {
            var c=Light(0x3C374D,.60f+.41f*Sin(Clamp01(y/4.55f)*PI),
                .85f*Glow(x,y,-3.7f,2.31f,1.14f,1.60f)+.33f*Glow(x,y,-.47f,1.41f,2.04f,1.24f));
            return Color.Lerp(c,ColorOf(0x5F5B8E),.81f*Glow(x,y,4.4f,1.65f,1.99f,1.52f));
        }

        static void Practice(Transform root,int lv)
        {
            Panel(root);
            LampWall(root);
            Ficus(root);
            Carpet(root);
            Combo(root,lv);
            if(lv>=2)RoadCase(root);
            if(lv>=3)Award(root);
        }

        // Front surface accents share one mesh with the solid object.
        static void Stripe(Furnishing f,float x,float y,float z,float w,float h,int rgb)
        {
            Color c=ColorOf(rgb);
            float a=x-w*.5f,b=x+w*.5f;
            f.Quad(new(a,y-h*.5f,z),new(a,y+h*.5f,z),new(b,y+h*.5f,z),new(b,y-h*.5f,z),c,c,c,c);
        }

        static void Panel(Transform root)
        {
            var f=new Furnishing();
            const float cx=-.62f,width=5.21f;
            f.Box(cx,2.80f,2.765f,width+.25f,1.83f,.17f,0x2B1B24);
            f.Box(cx,2.84f,2.655f,width+.19f,1.78f,.12f,Copper);
            f.Box(cx,2.84f,2.568f,width+.064f,1.682f,.076f,0x4C2925);
            Stripe(f,cx,1.982f,2.55f,width+.052f,.019f,0xDB8348);

            // Three overlapping pools illuminate the cloth even at building
            // scale, where the room-level atmospheric layer is switched off.
            Color Cloth(float x,float y)
            {
                float depth=Max(0,3.56f-y);
                float hot=0;
                for(int i=0;i<3;i++)
                {
                    float d=x-SpotX(i);
                    float cone=d/(.16f+.55f*depth);
                    hot+=Exp(-cone*cone-1.32f*depth)+.31f*Exp(-2.1f*d*d-1.48f*depth);
                }
                float gain=Clamp01((3.66f-y)*12)*hot;
                return Light(0x392933,.69f+.36f*Sin((y-2.02f)*1.88f),1.74f*gain);
            }
            const int nx=56,ny=17;
            var row=new Color[nx+1];
            for(int j=0;j<=ny;j++)
            {
                float y=2.018f+j*1.635f/ny;
                Color belowLeft=default,left=default;
                for(int i=0;i<=nx;i++)
                {
                    float x=cx+width*(i/(float)nx-.5f);
                    Color c=Cloth(x,y);
                    if(j>0 && i>0)
                        f.Quad(new(x-width/nx,y-1.635f/ny,2.515f),new(x-width/nx,y,2.515f),
                               new(x,y,2.515f),new(x,y-1.635f/ny,2.515f),belowLeft,left,c,row[i]);
                    belowLeft=row[i];row[i]=left=c;
                }
            }
            f.Box(cx,3.69f,2.445f,width+.18f,.115f,.28f,0x653226);
            Stripe(f,cx,3.657f,2.30f,width+.16f,.015f,0xC47542);
            for(int i=0;i<3;i++)
            {
                float x=SpotX(i);
                f.Box(x,3.596f,2.38f,.35f,.087f,.19f,Espresso);
                f.Box(x,3.546f,2.36f,.28f,.036f,.22f,Honey);
                f.Disc(x,3.524f,2.32f,.116f,.028f,.081f,Ivory);
            }
            f.Bake(root,"Acoustic panel and pin lights");
        }

        static void LampWall(Transform root)
        {
            var f=new Furnishing();
            f.Box(-4.854f,2.13f,2.745f,2.61f,4.26f,.15f,Espresso);
            for(int i=0;i<13;i++)
            {
                float x=-6.05f+i*.20f;
                f.Box(x,2.13f,2.64f,.167f,4.18f,.11f,0x502829);
                Color Wood(float y)=>Light(i%3==0?0x713A32:0x854131,.63f+.22f*Sin(.9f*y),
                                            1.28f*Glow(x,y,-4.04f,2.86f,1.04f,1.24f));
                for(int j=0;j<8;j++)
                {
                    float y=.1f+j*.51f;
                    Color lo=Wood(y),hi=Wood(y+.51f);
                    f.Quad(new(x-.072f,y,2.57f),new(x-.072f,y+.51f,2.57f),
                           new(x+.072f,y+.51f,2.57f),new(x+.072f,y,2.57f),lo,hi,hi*.8f,lo*.8f);
                }
                Stripe(f,x+.073f,2.12f,2.551f,.012f,4.02f,0xB66538);
            }

            const float stem=-4.93f,z=1.86f;
            f.Disc(stem,.07f,z,.342f,.066f,.27f,0x532D2C);
            f.Rod(new(stem,.08f,z),new(stem,3.02f,z),.035f,0x743C29);
            Stripe(f,stem+.013f,1.62f,z-.036f,.015f,2.85f,Brass);
            for(int i=0;i<3;i++)
                f.Rod(new(stem,.14f+1.38f*i,z),new(stem,.23f+1.38f*i,z),.058f,Brass);
            Vector3 v=new(stem,3.02f,z);
            for(int i=1;i<=9;i++)
            {
                float a=PI*i/9;
                var next=new Vector3(stem+(LampX-stem)*.5f*(1-Cos(a)),3.02f+.47f*Sin(a)+.46f*i/9,z);
                f.Rod(v,next,.026f,0xA3572E);
                f.Rod(v+new Vector3(.009f,.012f,-.022f),next+new Vector3(.009f,.012f,-.022f),.008f,Brass);
                v=next;
            }
            // Flared spun-brass shade with an illuminated lip and underside.
            const float shade=LampX;
            f.Rod(new(shade,3.38f,z),new(shade,3.53f,z),.084f,Espresso);
            for(int i=0;i<16;i++)
            {
                Vector3 Ring(int k,float radius,float y)
                {
                    float a=2*PI*k/16;
                    return new Vector3(shade+radius*Cos(a),y,z+radius*Sin(a));
                }
                float glint=Pow(Max(0,Cos(2*PI*(i-10)/16)),8);
                var lower=Light(0xC26C32,.79f,.78f*glint);
                var upper=Light(0x7D3926,.73f,.76f*glint);
                f.Quad(Ring(i,.346f,3.127f),Ring(i,.115f,3.433f),Ring(i+1,.115f,3.433f),
                       Ring(i+1,.346f,3.127f),lower,upper,upper,lower);
            }
            f.Disc(shade,3.115f,z,.36f,.048f,.36f,Honey);
            f.Disc(shade,3.082f,z-.024f,.291f,.042f,.279f,Ivory);
            f.Disc(shade,3.042f,z,.082f,.076f,.07f,0xFFF4BA);
            f.Bake(root,"Walnut slats and reading lamp");
        }

        static void Ficus(Transform root)
        {
            var f=new Furnishing();
            const float x=-5.41f,z=1.37f;
            f.Rod(new(x,.025f,z),new(x,.56f,z),.29f,0x895849);
            f.Rod(new(x,.515f,z),new(x,.593f,z),.323f,0xD18B58);
            f.Disc(x,.592f,z,.283f,.027f,.27f,Espresso);
            for(int b=0;b<3;b++)
            {
                Vector3 from=new(x,.52f,z),tip=new(x+.19f*(b-1),b==1?2.25f:1.94f+b*.079f,z-.12f*b);
                // Keep branches visible against the warm slats, even when
                // the whole building is only a few hundred pixels wide.
                f.Rod(from,tip,.027f,0x382622);
                f.Rod(from+new Vector3(.014f,0,-.024f),tip+new Vector3(.014f,0,-.024f),.009f,0xB5803D);
                for(int i=0;i<8;i++)
                {
                    int sign=i%2==0?-1:1;
                    Vector3 stem=Vector3.Lerp(from,tip,.30f+i*.10f);
                    float phase=i*2.37f+b*1.83f;
                    float len=.36f+.081f*Sin(phase);
                    float offset=Max(-5.96f-stem.x,sign*len);
                    float rise=.037f*i-.236f+.09f*Cos(phase);
                    Color top=ColorOf((b+i)%3==0?0xAE9732:0x7F9733);
                    Color fold=ColorOf((b+i)%2==0?0x4D772F:0x637E2D);
                    Color low=ColorOf(0x1A3823);
                    Vector3 ridge=stem,upper=stem,lower=stem;
                    for(int j=1;j<=6;j++)
                    {
                        float t=j/6f,lobe=Sin(PI*t);
                        var mid=stem+new Vector3(offset*t,.072f*lobe+rise*t,-.18f*t-.086f*lobe);
                        var up=mid+new Vector3(0,(.062f+.018f*Sin(phase))*lobe,.05f*lobe);
                        var down=mid+new Vector3(0,-.105f*lobe,.024f*lobe);
                        var vein=Color.Lerp(fold,top,.57f);
                        if(sign>0)
                        {
                            f.Quad(ridge,upper,up,mid,vein,top,top,vein);
                            f.Quad(lower,ridge,mid,down,low,fold,fold,low);
                        }
                        else
                        {
                            f.Quad(mid,up,upper,ridge,vein,top,top,vein);
                            f.Quad(down,mid,ridge,lower,low,fold,fold,low);
                        }
                        ridge=mid;upper=up;lower=down;
                    }
                }
            }
            f.Bake(root,"Potted ficus");
        }

        static void PracticeWindow(Transform root)
        {
            const float left=2.78f,right=6.02f,z=2.66f;
            var f=new Furnishing();
            Color top=ColorOf(0x5D85FF),low=ColorOf(0xA5BCFF);
            f.Quad(new(left,1.16f,z),new(left,3.94f,z),new(right,3.94f,z),new(right,1.16f,z),
                   low,top,top,low);
            var glass=f.Bake(root,"Seoul at dusk");
            var props=new MaterialPropertyBlock();
            props.SetTexture("_MainTex",Resources.Load<Texture2D>(AgencyWorld.Art+"Evening"));
            props.SetVector("_MainTex_ST",new Vector4(.302f,.50f,.57f,.004f));
            glass.SetPropertyBlock(props);

            f=new Furnishing();
            // Add a closer row of rooftops below the tower in the shared city panorama.
            for(int i=0;i<12;i++)
            {
                float x=left+.135f+i*.27f,h=.34f+.537f*(.5f+.5f*Cos(i*4.27f));
                int facade=i%2==0?0x262240:0x313056;
                Stripe(f,x,1.17f+h/2,2.626f,.272f,h,facade);
                Stripe(f,x,1.167f+h,2.618f,.272f,.03f,0x403A6D);
                Stripe(f,x+.05f,1.20f+h,2.617f,.11f,.054f,facade);
                for(int j=0;j<3;j++)for(int r=0;r<5;r++)
                {
                    float row=.103f+r*.138f;
                    int light=(i*67+r*19+j*23+r*j)%9;
                    if(row>h-.04f || light<4)continue;
                    Stripe(f,x+(j-1)*.075f,1.17f+row,2.605f,.043f,.061f,
                           light==8?0xFBC173:light==7?0xA998C9:0x595987);
                }
            }
            // Sparse highlights in the glazing, behind the solid mullions.
            for(int pane=0;pane<5;pane++)
            {
                float x=left+(right-left)*pane/5f;
                Stripe(f,x+.053f,2.54f,2.568f,.014f,2.65f,0x655592);
                for(int i=0;i<9;i++)
                {
                    float seed=Sin((i+pane*9)*12.9898f)*317.53f;
                    float u=Repeat(seed,.48f);
                    float y=1.43f+Repeat(seed*1.338f,2.31f);
                    Stripe(f,x+.094f+u,y,2.57f,.009f,.034f+.020f*(i%5),0x796AA4);
                }
            }
            for(int i=0;i<=5;i++)
            {
                float x=Lerp(left,right,i/5f);
                f.Box(x,2.54f,2.48f,i==0||i==5?.109f:.047f,2.85f,.18f,0x302032);
                Stripe(f,x+.018f,2.54f,2.38f,.013f,2.78f,0x83515D);
            }
            for(int j=0;j<4;j++)
                f.Box(4.4f,1.16f+j*.921f,2.42f,3.31f,j==0?.126f:.047f,.15f,0x342037);
            f.Box(4.4f,1.084f,2.35f,3.43f,.15f,.51f,0x6F382D);
            f.Box(4.4f,1.159f,2.334f,3.46f,.045f,.55f,0xCA7647);
            f.Box(4.4f,1.013f,2.475f,3.34f,.031f,.34f,0x372036);
            f.Bake(root,"Window frame");
        }

        static void Carpet(Transform root)
        {
            // Feet are at 28 mm. Keep all woven details below them, including
            // the double border at the front of the floor.
            var f=new Furnishing();
            void Thread(float extent,float depth,float y,int rgb)
            {
                Color a=ColorOf(rgb),b=a*.78f;
                float h=-.14f-depth,k=-.14f+depth;
                f.Quad(new(-extent,y,h),new(-extent,y,k),new(extent,y,k),new(extent,y,h),a,b,b,a);
            }
            Thread(5.43f,2.93f,.004f,0x582632);
            Thread(5.37f,2.82f,.007f,0xC4743D);
            Thread(5.30f,2.68f,.010f,0x693136);
            Thread(5.10f,2.12f,.014f,0xE69A51);
            Thread(5.04f,1.99f,.017f,0x983E2B);
            Thread(4.98f,1.85f,.019f,0x873533);
            void Diamond(float x,float z,float radius,float y,int color)
            {
                var c=ColorOf(color);
                f.Quad(new(x-radius,y,z),new(x,y,z+radius*1.77f),
                       new(x+radius,y,z),new(x,y,z-radius*1.77f),c,c,c,c);
            }
            for(int i=-22;i<=22;i++)
            {
                float x=i*.231f;
                for(int sign=-1;sign<=1;sign+=2)
                    Diamond(x,-.14f+sign*2.39f,.095f,.017f,i%2==0?0xDF9050:0xAE5141);
            }
            for(int i=-10;i<=10;i++)
            {
                float x=i*.46f;
                for(int j=-1;j<=1;j++)
                {
                    Diamond(x,-.14f+j*1.12f,.199f,.021f,0xA24D36);
                    Diamond(x,-.14f+j*1.12f,.115f,.023f,0x713339);
                }
            }
            f.Bake(root,"Studio rug");
        }

        static void Combo(Transform root,int lv)
        {
            var f=new Furnishing();
            const float x=5.57f;
            f.Box(x,.588f,1.52f,.96f,1.156f,.64f,Espresso);
            f.Box(x,.595f,1.199f,.879f,1.057f,.044f,0x9C563B);
            f.Box(x,.502f,1.176f,.812f,.779f,.043f,0x543036);
            for(int i=-9;i<=9;i++)
                Stripe(f,x+i*.041f,.501f,1.146f,.014f,.765f,0x915743);
            for(int j=-7;j<=7;j++)
                Stripe(f,x,.501f+j*.049f,1.14f,.79f,.015f,0x623B39);
            f.Box(x,.999f,1.161f,.818f,.165f,.055f,0x291D27);
            for(int i=0;i<5;i++)
                f.Disc(x-.19f+.124f*i,1.004f,1.112f,.037f,.042f,.025f,Brass);
            Stripe(f,x-.318f,1.007f,1.101f,.047f,.053f,0xFE7340);
            f.Box(x,1.232f,1.52f,.348f,.057f,.093f,Espresso);
            for(int j=-1;j<=1;j+=2)
                f.Box(x+j*.16f,1.18f,1.52f,.043f,.114f,.096f,0xAE6231);
            if(lv==3)
            {
                f.Box(x,1.292f,1.46f,.746f,.266f,.493f,Espresso);
                f.Box(x,1.292f,1.207f,.662f,.205f,.042f,0xD18A48);
                for(int j=-2;j<=2;j++)f.Disc(x+j*.115f,1.289f,1.165f,.032f,.043f,.03f,0x633836);
            }
            f.Bake(root,"Combo amp");
        }

        static void RoadCase(Transform root)
        {
            var f=new Furnishing();
            const float x=-5.49f;
            f.Box(x,.224f,-.36f,.865f,.432f,.61f,0x412330);
            f.Box(x,.336f,-.36f,.884f,.043f,.62f,0xAE6B42);
            for(int i=-1;i<=1;i+=2)
                f.Box(x+i*.341f,.222f,-.36f,.05f,.457f,.639f,0xB87F54);
            f.Box(x,.207f,-.697f,.185f,.106f,.032f,Brass);
            f.Box(x+.155f,.483f,-.375f,.477f,.068f,.475f,0xBD754D);
            f.Box(x+.155f,.521f,-.37f,.456f,.034f,.465f,0xFFCC89);
            f.Rod(new(x-.223f,.438f,-.44f),new(x-.223f,.632f,-.44f),.087f,0xE6A363);
            f.Disc(x-.223f,.633f,-.44f,.07f,.009f,.07f,Espresso);
            f.Box(x-.346f,.541f,-.44f,.018f,.082f,.031f,Brass);
            for(int i=-1;i<=1;i+=2)f.Box(x-.318f,.541f+i*.042f,-.44f,.07f,.018f,.033f,Brass);
            f.Bake(root,"Road case and songbook");
        }

        static void Award(Transform root)
        {
            var f=new Furnishing();
            f.Box(2.42f,3.066f,2.70f,.524f,.714f,.16f,Copper);
            f.Box(2.42f,3.066f,2.603f,.46f,.649f,.064f,Espresso);
            f.Disc(2.42f,3.142f,2.529f,.202f,.202f,.042f,0xFFAE46);
            f.Disc(2.42f,3.142f,2.482f,.065f,.065f,.027f,0x632C21);
            Stripe(f,2.42f,2.827f,2.553f,.263f,.061f,Brass);
            var a=new Vector3(-6.05f,3.83f,2.38f);
            for(int i=1;i<=8;i++)
            {
                float t=i/8f;
                Vector3 b=new(-6.05f+t*2.48f,3.83f-.25f*Sin(t*PI),2.38f);
                f.Rod(a,b,.013f,Espresso);
                f.Disc(b.x,b.y-.057f,b.z,.037f,.067f,.036f,0xFFDC79);
                a=b;
            }
            f.Bake(root,"Gold record and fairy lights");
        }
    }
}
