using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // 허리부터 옷자락, 바지 솔기, 두 신발의 원화를 유지한다. 가랑이 위쪽 중심선은 위치를 공유하며
        // 각 원화의 투명 분기점에 도달한 뒤에야 왼쪽과 오른쪽 바짓가랑이를 독립적으로 구부린다.
        const int WaistRow = 10, UpperCount = 2 * (WaistRow + 1);
        static readonly int[] TrouserY =
        {
            950, 970, 991, 1005, 1025, 1045, 1068, 1081, 1093, 1120,
            1150, 1180, 1200, 1220, 1240, 1260, 1290, 1320, 1360, 1400, 1420, 1450, 1536
        };
        // 분기점과 원화에서 손가락에 가려진 양쪽 윤곽이다. 순서는 Cast와 같다.
        static readonly Vector2[] Fork = { new(517,1081), new(508,1093), new(513,1025), new(512,1068) };
        static readonly int[,] TrouserLeft = {
            { 350, 347, 347, 348, 348, 348, 346, 342, 340, 338 },
            { 349, 350, 351, 351, 348, 346, 344, 320, 296, 270 },
            { 356, 356, 357, 356, 355, 350, 350, 321, 296, 270 },
            { 347, 352, 354, 354, 352, 349, 344, 321, 296, 270 }
        };
        static readonly int[,] TrouserRight = {
            { 686, 695, 695, 695, 694, 692, 692, 694, 697, 697 },
            { 675, 674, 673, 673, 675, 677, 679, 701, 724, 750 },
            { 667, 668, 667, 667, 668, 674, 674, 702, 724, 750 },
            { 678, 671, 668, 668, 672, 675, 678, 702, 724, 750 }
        };
        readonly Vector3[] c2Body = new Vector3[UpperCount + 4 * TrouserY.Length];
        readonly Vector2[] c2UV = new Vector2[UpperCount + 4 * TrouserY.Length];
        readonly Color32[] c2Tone = new Color32[UpperCount + 4 * TrouserY.Length];

        Mesh CreateC2Body()
        {
            var mesh = new Mesh {name = "C2 · joined waist and trousers"};
            mesh.MarkDynamic();
            var indices = new int[6*(WaistRow+2*(TrouserY.Length-1))];
            int next=0;
            void AddQuad(int a,int b)
            {
                indices[next++]=a; indices[next++]=b; indices[next++]=a+1;
                indices[next++]=a+1; indices[next++]=b; indices[next++]=b+1;
            }
            for(int i=0;i<WaistRow;i++) AddQuad(i*2,i*2+2);
            for(int i=UpperCount;i<c2Body.Length-4;i+=2) AddQuad(i,i+4);
            System.Array.Fill(c2Tone,new Color32(255,255,255,255));
            mesh.vertices=c2Body;
            mesh.colors32=c2Tone;
            mesh.triangles=indices;
            mesh.bounds=new Bounds(new Vector3(0,1.30f,0),new Vector3(2.4f,3.45f,.42f));
            return mesh;
        }

        void BindC2Body()
        {
            System.Array.Copy(source,c2UV,UpperCount);
            for(int i=0;i<TrouserY.Length;i++)
            {
                int v=UpperCount+i*4;
                float y=1-TrouserY[i]/1536f;
                float l=0,r=1;
                if(!Singing && i<TrouserLeft.GetLength(1))
                {
                    l=i==0?source[UpperCount-2].x:TrouserLeft[identity,i]/1024f;
                    r=i==0?source[UpperCount-1].x:TrouserRight[identity,i]/1024f;
                }
                c2UV[v]=new Vector2(l,y);
                c2UV[v+1]=c2UV[v+2]=new Vector2(Fork[identity].x/1024f,y);
                c2UV[v+3]=new Vector2(r,y);
            }
            body.uv=c2UV;
        }

        // 경로 길이로 각 모퉁이의 통과 시각을 정하며 굽은 구간은 둥글게 유지한다. 반대 방향으로 떠날 때도 같은 지지발을 사용한다.
        readonly struct Aisle
        {
            readonly Vector3 start, ab, bc, cd, de;
            readonly float b,c,d,length;

            public Aisle(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e)
            {
                start=a;
                ab=(b-a).normalized; bc=(c-b).normalized;
                cd=(d-c).normalized; de=(e-d).normalized;
                this.b=Vector3.Distance(a,b);
                this.c=this.b+Vector3.Distance(b,c);
                this.d=this.c+Vector3.Distance(c,d);
                length=this.d+Vector3.Distance(d,e);
            }

            static float RoundTurn(float s)
            {
                const float radius=.21f;
                return s<=-radius ? 0 : s>=radius ? s : (s+radius)*(s+radius)/(4*radius);
            }

            public Vector3 At(float t)
            {
                float s=Clamp01(t)*length;
                Vector3 p=start+ab*s+(bc-ab)*RoundTurn(s-b)+(cd-bc)*RoundTurn(s-c);
                return length>d ? p+(de-cd)*RoundTurn(s-d) : p;
            }
        }

        struct FootPose
        {
            public float slide, lift, heel, depth;
        }
        FootPose c2Left, c2Right;
        float c2Rise,c2Lead;

        // 지지발은 보폭 중점에 고정한다. 긴 가로 이동이 정면 다리 길이를 초과하면 발끝을 자연스럽게 움직여
        // 발이 다른 다리를 관통하지 않게 한다. 움직이는 발이 지면에서 떨어진 뒤 위치를 바꾼다.
        static FootPose FootAt(Vector3 target,Vector3 floor,int side,float travel,float phase)
        {
            float dx=.32f*(target.x-floor.x)/Unit;
            float outward=side*dx;
            float reach=outward>0 ? 84 : 39;
            float slide=dx/Sqrt(1+dx*dx/(reach*reach));
            return new FootPose
            {
                slide=slide,
                lift=Max(-6,(target.y-floor.y)/Unit)+travel*63,
                heel=travel*Cos(phase*PI)*.135f,
                depth=Clamp(target.z-floor.z,-.105f,.105f)
            };
        }

        float C2Travel(float p,Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 e,bool reverse)
        {
            var route=new Aisle(a,b,c,d,e);
            int count=d==e ? 6 : 7;
            float cycle=p*count;
            int n=Min(count-1,FloorToInt(cycle));
            float u=cycle-n;
            float air=Sin(PI*u);
            air*=air;
            Vector3 floor=route.At(p);
            root.localPosition=floor;
            StepFacing(p,route,reverse);
            Vector3 Anchor(int k)=>route.At(k<=0 ? 0 : k>=count-1 ? 1 : (k+.5f)/count);
            Vector3 plant=Anchor(n);
            Vector3 pass=Vector3.Lerp(Anchor(n-1),Anchor(n+1),SmoothStep(0,1,InverseLerp(.05f,.95f,u)));
            bool leftUp=(n&1)==0;
            c2Left=FootAt(leftUp?pass:plant,floor,-1,leftUp?air:0,u);
            c2Right=FootAt(leftUp?plant:pass,floor,1,leftUp?0:air,u);
            float gate=SmoothStep(0,1,Min(cycle,count-cycle)*1.6f);
            float direction=route.At(p+.045f).x-route.At(p-.045f).x;
            c2Lead=Clamp(direction*2,-1,1)*gate*(reverse?-1:1);
            c2Rise=(24*air-7)*gate;
            return -Cos(cycle*PI)*gate*(reverse?-1:1);
        }

        static float BlendLeg(float start,float end,float y)=>SmoothStep(0,1,InverseLerp(start,end,y));

        void PoseC2Body(float sit,float sway,float lift,float foot,float stance)
        {
            System.Array.Copy(points,c2Body,UpperCount);
            bool walking=Moving || Crossing;
            float seated=Clamp01(sit/155);
            // 바지 허리선은 옷자락과 같이 움직이고 앉은 자세에서는 허벅지의 투영만 짧아진다. 종아리와 신발 밑창의 길이는 유지한다.
            float weight=Min(181,sit-.64f*lift);
            float hip=sway*.83f;
            int row=WaistRow;
            bool concert=Singing;
            for(int i=0;i<TrouserY.Length;i++)
            {
                int v=UpperCount+4*i;
                float y=TrouserY[i];
                if(concert)
                {
                    // 보컬 전용 스프라이트는 완전한 허리 회전과 기존 바지 모양을 유지한다. 정면 바지 솔기를 적용하지 않는다.
                    while(row<Rows-1 && y>Band[row+1]) row++;
                    float f=InverseLerp(Band[row],Band[row+1],y);
                    Vector3 l=Vector3.Lerp(points[row*2],points[row*2+2],f);
                    Vector3 r=Vector3.Lerp(points[row*2+1],points[row*2+3],f);
                    c2Body[v]=l;
                    c2Body[v+1]=c2Body[v+2]=Vector3.Lerp(l,r,c2UV[v+1].x);
                    c2Body[v+3]=r;
                    c2Tone[v]=c2Tone[v+1]=c2Tone[v+2]=c2Tone[v+3]=new Color32(255,255,255,255);
                    continue;
                }
                float pelvis=1-BlendLeg(972,1280,y);
                float thigh=BlendLeg(Fork[identity].y,1260,y);
                float shin=BlendLeg(1160,1400,y);
                float knee=thigh*(1-shin);
                float heel=BlendLeg(1340,1420,y);
                float crease=BlendLeg(1190,1240,y)*(1-BlendLeg(1240,1300,y));
                float centre=Fork[identity].x-512;
                for(int leg=0;leg<2;leg++)
                {
                    var pose=walking ? leg==0?c2Left:c2Right : default;
                    int side=2*leg-1;
                    float baseX=hip*pelvis+pose.slide*(.56f*knee+shin);
                    float flex=pose.lift/63;
                    float spread=seated*23+flex*12;
                    // 핸드 마이크를 들었을 때 두 발은 지면에 고정하고 무릎 굽힘과 체중 이동은 바지 윤곽만 바꾼다.
                    float aperture=side*(knee*spread+shin*seated*10+stance*(16*knee+55*shin));
                    float raise=pose.lift*(.65f*knee+shin);
                    float tilt=pose.heel*heel;
                    float depth=pose.depth*(.63f*knee+shin);
                    float fold=Clamp01(seated+flex*.62f);
                    for(int edge=0;edge<2;edge++)
                    {
                        int k=v+leg*2+edge;
                        float x=1024*c2UV[k].x-512;
                        float across=x-(centre+side*96);
                        float wide=across*(knee*fold*.14f-pose.depth*shin*.39f);
                        float turn=(foot-y-39)*tilt;
                        float h=foot-y-weight*pelvis+raise+across*tilt;
                        c2Body[k]=new Vector3((x+baseX+aperture+wide-turn)*Unit,h*Unit,depth);
                        float tint=1-fold*(.21f*crease+(edge==leg?.02f:.09f)*knee)-Max(0,pose.depth)*.75f*shin;
                        byte shade=(byte)RoundToInt(255*Clamp01(tint));
                        c2Tone[k]=new Color32(shade,shade,shade,255);
                    }
                }
            }
            // 동일한 이음매를 공유해 옷자락과 바지 허리선 사이에 투명한 틈을 만들지 않는다.
            int seam=UpperCount;
            points[seam-2]=c2Body[seam-2]=c2Body[seam];
            points[seam-1]=c2Body[seam-1]=c2Body[seam+3];
            body.SetVertices(c2Body,0,c2Body.Length,UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            body.SetColors(c2Tone);
        }
    }
}
