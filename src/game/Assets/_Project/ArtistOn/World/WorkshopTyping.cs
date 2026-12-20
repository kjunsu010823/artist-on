using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 总览和原画共用时间轴。按成员编号取样，换座或切换镜头时不重启动作。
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
            // 先抬眼看屏幕，再抬下巴。返回键盘时目光先落回行首。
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
        // 掌根靠在键盘外沿，只有指尖在相邻的两枚键帽之间移动。
        internal Vector3 LaptopPalm(int side)=>laptop.TransformPoint(
            new Vector3(side*5*PitchX,BaseHeight+KeyHeight+.060f,KeyRow));

        // 左右手交替轻敲，按下时固定到键帽中心。抬手后才移向下一键。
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
