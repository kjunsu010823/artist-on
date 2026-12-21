using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldPerformer
    {
        // 옆모습은 같은 C2 걸음걸이의 전신 보간 프레임을 사용해 정면 텍스처에서 무릎이 겹치거나 팔이 어깨에서 떨어지는 것을 방지한다.
        // 각 시트에는 온전한 걸음 24프레임 뒤에 22.5°, 45°, 67.5° 전환을 각각 8프레임씩 배치한다.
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
            // 모퉁이를 돌기 전에 머리를 돌린다. 반대 방향 이동은 같은 경로의 거리를 역산한다. 정면은 깊이 방향, 측면은 지면 거리에 따라 프레임을 선택한다.
            float sign=reverse?-1:1;
            float gate=SmoothStep(0,1,Min(p,1-p)*6);
            var delta=route.At(p+.115f)-route.At(p-.115f);
            float yaw=Atan2(delta.x,Abs(delta.z)+.0001f);
            if(Crossing)
            {
                // 테이블을 지날 때는 계속 턴테이블을 바라보고 돌아올 때는 턴테이블을 떠난 후 소파 쪽으로 방향을 바꾼다.
                yaw=Lerp(PI*.5f,yaw,.13f);
            }
            walkFacing=Clamp(yaw*sign*gate/ (PI*.5f),-1,1);
            // 측면에서는 투영 거리로 발바닥을 동기화하고 깊이 방향에서는 걸음 속도를 유지한다. 왼발과 오른발이 교대로 디딘다.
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
