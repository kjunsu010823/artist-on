using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // 侧身用同一套 C2 步态的全身补帧，避免正面贴图的双膝交叉或手臂脱肩。
        // 每张表先放 24 帧整步，再放 22.5°、45°、67.5° 三组过渡，每组 8 帧。
        const int WalkColumns=8,WalkRows=6,WalkFrames=WalkColumns*WalkRows;
        const float FrameWidth=208,FrameHeight=320,Sole=303,DrawingUnit=Unit/.192f;
        const string WalkPath=AgencyWorld.Art+"Band/Walk";
        readonly MaterialPropertyBlock walkInk=new();
        readonly Vector2[] walkUV=new Vector2[4];
        MeshFilter walkFilter;
        Mesh walkMesh;
        Texture2D walkSheet;
        static byte[] walkCrowns;
        int walkCast=-1,walkCell=-1;
        bool walkMirrored;
        float walkFacing,walkPhase;
        Vector3 walkAnchor;

        void PrepareWalk()
        {
            if(walkMesh==null)
            {
                walkFilter=artist.GetComponent<MeshFilter>();
                const float side=FrameWidth*.5f*DrawingUnit;
                const float top=Sole*DrawingUnit,low=(Sole-FrameHeight)*DrawingUnit;
                walkMesh=new Mesh{name="C2 · gait"};
                walkMesh.MarkDynamic();
                walkMesh.vertices=new[]{new Vector3(-side,top),new Vector3(side,top),
                    new Vector3(-side,low),new Vector3(side,low)};
                walkMesh.colors=new[]{Color.white,Color.white,Color.white,Color.white};
                walkMesh.triangles=new[]{0,1,2,1,3,2};
            }
            if(walkCrowns==null)
            {
                var table=Resources.Load<TextAsset>(WalkPath+"Crown");
                if(table!=null)walkCrowns=table.bytes;
            }
            if(walkCast==identity)return;
            walkCast=identity;
            if(walkCell>=0)walkFilter.sharedMesh=body;
            walkCell=-1;
            walkSheet=Resources.Load<Texture2D>(WalkPath+Cast[identity]);
            if(walkSheet!=null)walkInk.SetTexture(MainTex,walkSheet);
        }

        void StepFacing(float p,Aisle route,bool reverse)
        {
            // 转头先于过弯，反向时按同一路径倒推距离。正面沿纵深走，横向沿地面距离取帧。
            float sign=reverse?-1:1;
            float gate=SmoothStep(0,1,Min(p,1-p)*6);
            var delta=route.At(p+.115f)-route.At(p-.115f);
            float yaw=Atan2(delta.x,Abs(delta.z)+.0001f);
            if(Crossing)
            {
                // 经过茶几时始终面向唱机；回程在离开唱机后转向沙发。
                yaw=Lerp(PI*.5f,yaw,.13f);
            }
            walkFacing=Clamp(yaw*sign*gate/ (PI*.5f),-1,1);
            // 侧面时用投影距离同步脚底；纵深方向保留步频。左右脚交替落地。
            float steps=Crossing ? (p*5.6f + Abs(root.localPosition.x-seat.x)*.33f) : p*6;
            walkPhase=Repeat((reverse?-steps:steps)*.5f,1);
        }

        bool PoseWalk()
        {
            int heading=Moving || Crossing ? RoundToInt(4*Abs(walkFacing)) : 0;
            if(heading>0 && !Singing)
            {
                PrepareWalk();
                if(walkSheet!=null && walkCrowns!=null && walkCrowns.Length==Cast.Length*WalkFrames*2)
                {
                    int samples=heading==4?24:8;
                    int cell=(heading==4?0:24+(heading-1)*8)+RoundToInt(walkPhase*samples)%samples;
                    if(walkCell==cell && walkMirrored==(walkFacing<0))return true;
                    walkMirrored=walkFacing<0;
                    float u=(cell%WalkColumns+.5f)/WalkColumns,v=1-(cell/WalkColumns+.5f)/WalkRows;
                    float du=Sign(walkFacing)*.5f/WalkColumns,dv=.5f/WalkRows;
                    walkUV[0]=new(u-du,v+dv);walkUV[1]=new(u+du,v+dv);
                    walkUV[2]=new(u-du,v-dv);walkUV[3]=new(u+du,v-dv);
                    walkMesh.uv=walkUV;
                    if(walkCell<0)walkFilter.sharedMesh=walkMesh;
                    walkCell=cell;
                    int k=(identity*WalkFrames+cell)*2;
                    walkAnchor=new Vector3((walkCrowns[k]-.5f*FrameWidth)*Sign(walkFacing)*DrawingUnit,
                        (Sole-walkCrowns[k+1])*DrawingUnit,0);
                    artist.SetPropertyBlock(walkInk);
                    rig.HideForWalk();
                    return true;
                }
            }
            if(walkCell>=0)
            {
                walkCell=-1;
                walkFilter.sharedMesh=body;
            }
            return false;
        }
    }

    internal sealed partial class PerformanceRig
    {
        internal void HideForWalk()=>renderer.enabled=false;
    }
}
