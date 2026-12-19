using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector2;

namespace MusicTycoon.ArtistOn
{
    // 所有灯光、仪表和空气粒子共用一个透明网格。仅在房间特写时更新。
    internal sealed class RoomAtmosphere
    {
        readonly Mesh mesh;
        readonly Material blend;
        readonly MeshRenderer layer;
        readonly List<Vector3> vertices = new(1536);
        readonly List<Color32> colors = new(1536);
        readonly List<int> faces = new(4096);
        const float Front = -3.46f;
        const int Amber = 0xFFBB62, Ice = 0x66F5FF, Pearl = 0xFFF4C6;
        const int Sides = 16;
        static readonly V[] Ring = Circle();
        static V[] Circle()
        {
            var ring = new V[Sides];
            for (int i = 0; i < Sides; i++)
                ring[i] = new V(Cos(2*PI*i/Sides), Sin(2*PI*i/Sides));
            return ring;
        }

        internal RoomAtmosphere(Transform stage)
        {
            mesh = new Mesh { name = "Room lights and instruments" };
            mesh.MarkDynamic();
            blend = new Material(Resources.Load<Material>(AgencyWorld.Art + "50-Shadow-Blend")) {
                name = "Room light wash", mainTexture = Texture2D.whiteTexture, renderQueue = 3010
            };
            // 输出到 RawImage 时还要合成一次。叠加灯光不能降低背景原有的不透明度。
            blend.SetInt("_ColorMask", (int)(ColorWriteMask.All & ~ColorWriteMask.Alpha));
            layer = AgencyWorld.Shape(stage, "Room light", mesh, blend);
            layer.enabled = false;
        }

        internal void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(blend);
        }

        internal void Sample(Transform room, int id, float time, bool occupied, float songBeat, MemberCue cue, AgencySky climate, float strength, StageGenre genre)
        {
            layer.enabled = room != null;
            if (room == null) return;
            layer.transform.localPosition = room.localPosition;
            vertices.Clear();
            colors.Clear();
            faces.Clear();
            switch (id)
            {
                case 0: Office(time,climate); break;
                case 1: Desk(time); break;
                case 2:
                    if(occupied && genre!=StageGenre.Default)Live(time,true,songBeat,strength,genre);
                    else
                    {
                        for(int k=0;k<3;k++) Halo(new V(-4.25f+3.1f*k,4.11f),.78f,.55f,Amber,.21f);
                        Dust(time,new V(-4,.3f),new V(8,3.6f),Pearl);
                    }
                    break;
                case 3: Booth(time, occupied,genre); break;
                case 4: Lounge(time); break;
            }
            if (cue.Lead != null && (id==2 || id==3)) Exchange(cue,room.localPosition);
            if (id==0 || id==1) Window(id,time,climate);
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(faces, 0, false);
            mesh.bounds = new Bounds(new Vector3(0, 2, 0), new Vector3(14, 7, 8));
        }

        // 目标位置以正视图的房间尺寸表示。补偿相机俯角，使不同深度的灯芯和光晕重合。
        void Point(V p, float z, int rgb, float alpha)
        {
            vertices.Add(new Vector3(p.x, (p.y - z * .069756f) / .997564f, z));
            colors.Add(new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb,
                                  (byte)RoundToInt(Clamp01(alpha)*255)));
        }

        void Tri(int a, int b, int c)
        {
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        void Strip(V a, V b, V c, V d, int rgb, float start, float end, float z)
        {
            int n = vertices.Count;
            Point(a,z,rgb,start); Point(b,z,rgb,start);
            Point(c,z,rgb,end); Point(d,z,rgb,end);
            Tri(n,n+1,n+2); Tri(n,n+2,n+3);
        }

        void Line(V a, V b, float width, int rgb, float alpha, float z=Front)
        {
            V side = V.Perpendicular((b-a).normalized) * (.5f*width);
            Strip(a-side,a+side,b+side,b-side,rgb,alpha,alpha,z);
        }

        void Halo(V pos, float w, float h, int rgb, float alpha, float z=Front, bool solid=false)
        {
            int n = vertices.Count;
            Point(pos,z,rgb,alpha);
            for (int i=0; i<Sides; i++)
            {
                V v = Ring[i];
                Point(pos+new V(v.x*w, v.y*h), z, rgb, solid ? alpha : 0);
                Tri(n,n+i+1,n+(i+1)%Sides+1);
            }
        }

        void Grade(int rgb, float shade, float z)
        {
            Strip(new(-6.08f,4.09f),new(6.08f,4.09f),new(6.08f,.11f),new(-6.08f,.11f),rgb,shade,shade*.56f,z);
        }

        void Beam(V start, V end, float top, float bottom, int rgb, float strength, float z)
        {
            // 分层渐变，不需要多张光效贴图或粒子系统。
            for (int j=0; j<5; j++)
            {
                float factor = 1-j*.135f;
                V a = V.right * (top*factor);
                V b = V.right * (bottom*factor);
                Strip(start-a,start+a,end+b,end-b,rgb,strength*.21f,.002f,z);
            }
        }

        void Dust(float t, V origin, V size, int color)
        {
            for (int i=1; i<=22; i++)
            {
                float cycle = Repeat(i*.258f + t*(.057f + (i%5)*.013f),1);
                V p = origin + new V(size.x*Repeat(i*.618f,1)+.08f*Sin(i+t),size.y*cycle);
                float alpha = Sin(PI*cycle) * (.42f+.28f*Sin(t*1.7f+i));
                float r = .014f + (i%3)*.007f;
                Halo(p,r,r,color,alpha,-.05f,true);
            }
        }

        void Window(int id,float t,AgencySky weather)
        {
            float left = id==0 ? -1.32f : -5.3f;
            float right = id==0 ? 3.44f : -.75f;
            float wet = weather.Rain+weather.Snow;
            float opacity = Max((1-weather.Sun)*.76f,wet*.45f);
            if (opacity<.01f && weather.Dusk<.01f) return;
            int tone = weather.Snow>.1f ? 0x394779 : 0x162A52;
            Strip(new(left,3.85f),new(right,3.85f),new(right,1.34f),new(left,1.34f),tone,opacity,opacity*.68f,2.09f);
            Strip(new(left,3.8f),new(right,3.8f),new(right,1.34f),new(left,1.34f),0xFB7C6D,.42f*weather.Dusk,.07f*weather.Dusk,2.08f);
            if (wet<=0) return;
            for (int i=1;i<=34;i++)
            {
                float rate = 1.72f + (i%7)*.121f;
                float v = Repeat(.347f*i+t*rate,1);
                float x = Lerp(left+.14f,right-.14f,Repeat(.618f*i,1));
                V p = new(x-.09f*v,3.78f-2.23f*v);
                if (weather.Rain>0) Line(p,p+new V(.023f,.151f),.018f,0xC8E8FF,.61f*weather.Rain,2.05f);
                if (weather.Snow>0) Halo(new(x+.08f*Sin(t+i),3.8f-2.33f*Repeat(i*.35f+t*rate*.091f,1)),.04f,.04f,0xFFFFFF,.78f*weather.Snow,2.05f,true);
            }
        }

        void Office(float t,AgencySky climate)
        {
            Grade(0x85421E,.14f,1.18f);
            float light = climate.Sun*(1-climate.Rain-climate.Snow);
            Halo(new(.39f,2.69f),2.1f,1.9f,0xFFDA77,.36f*light,1.15f);
            Halo(new(.39f,2.69f),.32f,.32f,0xFFFEE1,.86f*light,1.15f,true);
            float drift = .17f*Sin(t*.31f);
            Beam(new(1.43f,3.95f),new(-1.36f+drift,.1f),.53f,1.04f,0xFFE19B,.32f*light,-.2f);
            Beam(new(2.51f,3.95f),new(-.55f+drift,.1f),.14f,.24f,Pearl,.25f*light,-.2f);
            Halo(new(-.04f,.17f),2.86f,.19f,Amber,.33f*light);
            Dust(t,new(-1.38f,.61f),new(3.45f,2.88f),Pearl);
            for (int i=0;i<3;i++)
            {
                float progress = Repeat(.073f*t-.047f*i,1);
                float flap = .036f*Sin(t*5-i);
                V p = new(-.28f+2.66f*progress,3.16f+.085f*i+.13f*Sin(progress*PI*2));
                float alpha = .79f*Sin(progress*PI)*light;
                Line(p,p+new V(-.092f,.023f+flap),.023f,0x995E5B,alpha,2.34f);
                Line(p,p+new V(.078f,.023f+flap),.02f,0x995E5B,alpha,2.34f);
            }
        }

        void Scan(float x, float y, float width, float height, float phase, int hue, float depth)
        {
            V tip = new(x + phase * width, y + height);
            Line(tip,tip-V.up*height,.023f,hue,.89f,depth);
            V trail = V.left * Min(.26f,phase*width);
            Strip(tip,tip-V.up*height,tip+trail-V.up*height,tip+trail,hue,.22f,0,depth);
            Line(tip+V.left*.045f,tip+V.right*.045f,.05f,Pearl,.98f,depth);
        }

        void Desk(float t)
        {
            Grade(0x132A54,.41f,.43f);
            Halo(new(-3.6f,2.72f),1.91f,1.44f,0xFF9356,.38f,.57f);
            for (int i=0;i<2;i++)
            {
                float x = i==0 ? -3.62f : 2.25f;
                int hue = i==0 ? Ice : 0xB4A4FF;
                Halo(new(x+.93f,1.88f),1.74f,1.09f,hue,.21f+.045f*Sin(2*t+i),-.1f);
                Scan(x,1.55f,1.78f,.83f,Repeat(t*.178f+i*.39f,1),hue,-.12f);
                for (int j=0; j<2; j++)
                {
                    V lamp = new((i==0?-3.97f:1.67f)+j*2.32f,3.25f);
                    Beam(lamp,lamp-V.up*2.04f,.27f,.95f,i==0?Amber:Ice,.21f,-.2f);
                    Halo(lamp,.45f,.14f,Pearl,.52f);
                }
                Halo(new(x+.87f,1.14f),1.87f,.18f,hue,.35f,-.18f);
            }
        }

        void Live(float t, bool playing, float songBeat,float strength,StageGenre genre)
        {
            bool ballad=genre==StageGenre.Ballad, rnb=genre==StageGenre.Rnb;
            Grade(ballad?0x612637:rnb?0x210D48:0x130E40,ballad ? .61f:.5f,.38f);
            float accent = playing ? PerformancePhrase.Hit(songBeat,1) : 0;
            float gain = playing ? .54f+.92f*strength : 1;
            for (int i=0;i<4;i++)
            {
                int hue = i%2==0 ? 0x56EDFF : 0xD589FF;
                if (ballad) hue=i%2==0 ? 0xFF9D65 : 0xFFF0B0;
                if (rnb) hue=i%2==0 ? 0xFA39AD : 0x36FFE6;
                float x = (i-1.5f)*3.23f;
                V lamp = new(x,3.74f);
                V target = new(x*.8f+.69f*Sin(t*.94f+i*1.43f),.04f);
                if (ballad) target.x=.74f*x+.55f*Sin(songBeat*PI/8+i);
                if (rnb) target.x=.79f*x+1.34f*Sin(songBeat*PI/4+i*PI);
                Beam(lamp,target,.102f,ballad?1.68f:rnb ? .79f:1.12f,hue,(.54f+.046f*accent)*gain,.24f);
                if (rnb) Line(lamp,target,.023f,hue,.21f+.1f*accent,.31f);
                Halo(lamp,.54f,.31f,hue,.69f);
                Halo(target,1.36f,.137f,hue,.44f+.11f*accent);
                Halo(target+V.up*.57f,1.65f,1.2f,hue,.16f,.26f);
            }
            if (ballad)
            {
                for(int i=0;i<27;i++)
                {
                    float k=Repeat(i*.41421f+songBeat*.027f,1);
                    V p=new(-5.55f+Repeat(i*3.42f,10.9f)+.16f*Sin(t+i),.24f+3.12f*k);
                    float glow=Sin(PI*k);
                    Halo(p,.157f,.157f,Amber,glow*.45f,.29f);
                    Halo(p,.029f,.029f,Pearl,glow*.88f,.28f,true);
                }
            }
            for (int i=0;i<36;i++)
            {
                float x = -5.58f+i*.32f;
                float h = .028f + gain*(.059f+.117f*accent) * (1+Sin(i*1.3f+songBeat*PI*.5f))*.5f;
                int color = ballad ? (i%4<2?Amber:Pearl) : rnb ? (i%4<2?0xFF47B8:0x46F9D7) : i%4<2 ? Ice : 0xD599FF;
                h *= ballad ? .67f:rnb?1.53f:1;
                Line(new(x,.17f),new(x,.17f+h),.142f,color,.71f,.31f);
            }
        }

        void Booth(float t, bool occupied,StageGenre genre)
        {
            Grade(genre==StageGenre.Ballad?0x672931:genre==StageGenre.Rnb?0x390D6C:0x261345,.43f,1.92f);
            Halo(new(-3.28f,2.03f),2.08f,2.02f,0xFF8D51,.32f,1.77f);
            Beam(new(-3.27f,3.4f),new(-3.15f,.32f),.26f,1.56f,Amber,.19f,1.55f);
            Halo(new(1.45f,2.18f),2.14f,1.25f,0xA481FF,.21f,-.32f);
            if (!occupied) return;
            Halo(new(-3.28f,3.82f),1.09f,.32f,0xFF3E29,.56f+.1f*Sin(t*2));
            Scan(.22f,1.56f,2.73f,1.11f,Repeat(t*.149f,1),0xFFA579,.04f);
            for (int j=0;j<2;j++)
            {
                V reel = new(4.68f+.48f*j,2.77f);
                Halo(reel,.222f,.222f,0xB79985,1,.02f,true);
                Halo(reel,.193f,.193f,0x785F64,.67f,.02f,true);
                for (int i=0;i<3;i++)
                {
                    float a = t*(j==0?2.64f:2.02f)+2*PI*i/3;
                    Halo(reel+new V(Cos(a),Sin(a))*.124f,.052f,.052f,0x281E2B,1,.02f,true);
                }
                Halo(reel,.041f,.041f,Pearl,1,.02f,true);
            }
            for (int i=0; i<6; i++)
            {
                int lit = RoundToInt(3+Sin(t*3+i*.8f)+Sin(t*5+i));
                for (int j=0; j<lit; j++)
                {
                    V p = new(4.5f+.054f*j,1.42f-i*.237f);
                    Line(p,p+V.right*.039f,.044f,j>=4?Amber:Ice,.96f,-.43f);
                }
            }
        }

        void Exchange(MemberCue cue, Vector3 origin)
        {
            V lead = (V)(cue.Lead.SeatPosition-origin);
            V other = (V)(cue.Partner.SeatPosition-origin);
            float travel = cue.Travel;
            float side = Sign(other.x-lead.x);
            float power = Max(cue.Prompt,cue.Reply);
            if (power<.02f) return;
            float span = Abs(other.x-lead.x);
            float gap = Min(.63f,span*.24f);
            V position = V.Lerp(lead+V.right*(side*gap),other-V.right*(side*gap),travel);
            position.y += 2.72f + .24f*Sin(PI*travel);
            if(cue.Bond>0)
            {
                V centre=(lead+other)*.5f+V.up*(2.84f+.15f*Sin(PI*travel));
                float a=cue.Chorus;
                if (cue.Bond==2)
                {
                    // 弧形双音汇合，四角星的亮度跟随两人共同动作。
                    float radius=.16f+.069f*Sin(PI*travel);
                    Halo(centre,.58f,.44f,0xFF668F,a*.52f);
                    for(int k=-1;k<=1;k+=2)
                    {
                        V point=centre+new V(radius*.42f*k,.025f);
                        Halo(point,radius*.57f,radius*.56f,0xFF839B,a,Front,true);
                        Line(point+V.up*.048f,point+V.up*.069f,.054f,Pearl,a);
                    }
                    int n=vertices.Count;
                    Point(centre+new V(-.94f*radius,0),Front,0xFF839B,a);
                    Point(centre+new V(.94f*radius,0),Front,0xFF839B,a);
                    Point(centre-V.up*radius,Front,0xFF436B,a);
                    Tri(n,n+1,n+2);
                }
                for(int i=-1;i<=1;i+=2)
                {
                    float x=i*(.33f+.13f*Sin(PI*travel));
                    V star=centre+new V(x,.084f*i);
                    Halo(star,.18f,.18f,Amber,a*.6f);
                    Line(star+V.up*.115f,star-V.up*.115f,.032f,Pearl,a);
                    Line(star+V.right*.078f,star-V.right*.078f,.026f,Pearl,a);
                }
                if(cue.Bond==2)return;
            }
            int color = travel<.97f ? Ice : 0xFFDA78;
            Halo(position,.29f,.29f,color,power*.32f);
            Halo(position,.092f,.067f,0x1A1634,power,Front,true);
            Halo(position,.074f,.053f,color,power,Front,true);
            V stem = position+new V(.056f,.203f);
            Line(position+V.right*.056f,stem,.044f,0x221932,power);
            Line(position+V.right*.056f,stem,.029f,color,power);
            Line(stem,stem+new V(.104f,-.06f),.037f,color,power);
            for(int i=-1;i<=1;i+=2)
            {
                V axis = new(i*.76f,.64f);
                Line(position+V.up*.08f+axis*.174f,position+V.up*.08f+axis*.25f,.028f,Pearl,cue.Reply);
            }
        }

        void Lounge(float t)
        {
            Grade(0x4B1D45,.36f,.01f);
            for(int i=0;i<3;i++)
            {
                V lamp = i==0?new V(-2.08f,3.27f):i==1?new V(2.36f,3.38f):new V(2.84f,3.11f);
                Halo(lamp,1.22f,1.54f,0xFF974D,.41f+.05f*Sin(t+i));
                Halo(lamp,.47f,.53f,Pearl,.62f);
                Halo(lamp,.19f,.19f,0xFFF5AC,.87f,Front,true);
            }
            for(int i=0;i<6;i++)
            {
                float power = Pow(.5f+.5f*Sin(1.52f*t+i*2.15f),3);
                V star = new(-1.09f+i*.54f,3.37f+Repeat(i*.21f,.39f));
                float r=.021f+power*.063f;
                Line(star-V.up*r,star+V.up*r,.021f,Pearl,power);
                Line(star-V.right*r*.8f,star+V.right*r*.8f,.019f,Pearl,power);
                Halo(star,.14f,.14f,Pearl,.55f*power);
            }
            Halo(new(-.08f,2.87f),1.56f,1.03f,0xFFAA59,.33f);
            for(int i=0;i<9;i++)
            {
                float wave = .12f*Sin(i*2+t*2.1f);
                V p = new(-.22f+wave,2.51f-.044f*i);
                Line(p,p+V.right*(.24f+wave),.017f,Pearl,.47f);
            }
            Dust(t*.61f,new(-3.12f,.25f),new(5.83f,2.53f),0xFFDE9C);
        }
    }
}
