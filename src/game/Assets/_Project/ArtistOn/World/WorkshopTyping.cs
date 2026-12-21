using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 전체 화면과 원화가 동일한 시간축을 공유한다. 멤버 번호로 샘플링하며 좌석 또는 카메라를 전환해도 동작을 다시 시작하지 않는다.
    internal readonly struct WorkshopPose
    {
        internal readonly float Breath,Focus,Scan,Blink,Rest;
        readonly float beat;

        static float Ramp(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));

        internal WorkshopPose(float time,int id)
        {
            float phase=Repeat(time+id*1.32f,5.2f+.31f*id);
            float cycle=Repeat(time+1.37f*id,3.23f+.23f*id);
            Blink=Ramp(.0f,.084f,cycle)*Ramp(.236f,.124f,cycle);
            Breath=Sin(time*(1.78f+.054f*id)+1.71f*id);
            Rest=Ramp(3.96f,4.31f,phase)*Ramp(5.17f,4.82f,phase);
            // 먼저 눈을 들어 모니터를 보고 다음으로 턱을 올린다. 건반을 다시 볼 때 시선은 먼저 줄의 시작점으로 돌아온다.
            Focus=Ramp(3.91f,4.39f,phase)*Ramp(5.19f,4.83f,phase);
            float reading=Ramp(3.72f,4.04f,phase)*Ramp(5.08f,4.93f,phase);
            float line=-.76f+.65f*Ramp(4.08f,4.22f,phase)+.84f*Ramp(4.48f,4.68f,phase);
            float rhythm=Sin(time*3.72f+id*1.53f);
            Scan=Lerp(.16f*Sin(time*1.63f+id),line,reading)*(1-Blink);
            beat=time*(2.17f+.173f*id)+id*.719f+.052f*rhythm;
        }

        internal float Step(int side)=>beat+(side>0?.48f:0);
        internal static float Lift(float p)=>Ramp(.22f,.53f,p)*Ramp(.99f,.62f,p);
        internal float Gesture=>.5f+.5f*(Lift(Repeat(Step(-1),1))-Lift(Repeat(Step(1),1)))*(1-Rest);
    }

    internal sealed partial class RoomStation
    {
        const float TapRise=.006f;
        // 손바닥 뿌리는 키보드 바깥쪽에 고정하고 손끝만 두 인접 키캡 사이를 움직인다.
        internal Vector3 LaptopPalm(int side)=>laptop.TransformPoint(
            new Vector3(side*5*PitchX,BaseHeight+KeyHeight+.060f,KeyRow));

        // 양손을 교대로 가볍게 누른다. 누를 때 키캡 중앙에 고정하고 손을 든 뒤에 다음 키로 이동한다.
        internal Vector3 LaptopTip(int side,WorkshopPose pose,out bool contact)
        {
            float step=pose.Step(side);
            int tick=FloorToInt(step);
            float p=step-tick;
            float move=SmoothStep(0,1,InverseLerp(.24f,.89f,p));
            float height=Lerp(WorkshopPose.Lift(p),.16f,pose.Rest)*TapRise;
            int index=tick+Owner+(side<0?1:0);
            float next=Lerp(index&1,(index+1)&1,move);
            float x=side*(4-Lerp(next,.5f,pose.Rest))*PitchX;
            contact=pose.Rest==0 && height<.00001f;
#if UNITY_EDITOR
            if(contact)
            {
                if(side<0)leftTaps++;else rightTaps++;
                if(Abs(x/PitchX-Round(x/PitchX))>.001f || Abs(x)>6*PitchX+.001f)
                    throw new System.InvalidOperationException("Finger missed laptop key");
            }
#endif
            return laptop.TransformPoint(new Vector3(x,BaseHeight+KeyHeight+height,KeyRow));
        }

#if UNITY_EDITOR
        int leftTaps,rightTaps;
        internal void CheckLaptop()
        {
            if(Action!=RoomAction.Laptop || laptop==null || mug==null || mug.gameObject.activeSelf!=(Owner>=0) ||
               Abs(laptop.position.x-root.position.x)>.0001f || Abs(Seat.y+laptop.localPosition.y-OtherStudios.WorkshopTop)>.0001f ||
               Vector3.Dot(laptop.forward,root.forward)<.99999f || ScreenZ>=KeyRow-PitchZ)
                throw new System.InvalidOperationException("Workshop laptop alignment or occupancy");
        }
#endif
    }
}
