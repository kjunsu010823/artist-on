using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RainPractice
    {
        static readonly int GripId=Shader.PropertyToID("_Grip");
        static readonly int JointsId=Shader.PropertyToID("_Joints");
        static readonly Vector2 Shoulder=new(587,403);
        static readonly Vector2 Relaxed=new(566,503);
        static readonly Vector2 Handle=new(678,399);
        float grip, lastTime, startAt, startGrip;
        bool reaching;
        internal bool ChangingGrip => reaching ? grip<1 : grip>0;

        // 切换播放方向时从当前姿势继续。动画按实际时间采样，低帧率下也能握住同一位置。
        void UpdateGrip(float now,bool atStand,bool playing,bool leaving)
        {
            if (!atStand || now<lastTime)
            {
                grip=startGrip=0;
                reaching=false;
            }
            lastTime=now;
            if (!atStand) return;
            if (leaving) playing=false;
            if (playing!=reaching)
            {
                reaching=playing;
                startGrip=grip;
                startAt=now+(playing && grip==0?.1f:0);
            }
            float elapsed=Mathf.Max(0,now-startAt);
            // 退场时到第一步只有约 0.36 秒。正常暂停则保留完整的放手动作。
            float duration=leaving ? .30f : reaching ? .94f : .74f;
            grip=Mathf.MoveTowards(startGrip,reaching?1:0,elapsed/duration);
            float u=Mathf.SmoothStep(0,1,grip/.91f);
            Vector2 wrist=Vector2.Lerp(Relaxed,Handle,u);
            wrist.x-=Mathf.Sin(u*Mathf.PI)*3;
            // 由肩和腕解两段等长约束。肘关节始终朝外，袖子不会随手腕伸缩。
            const float upper=54, lower=57;
            var delta=wrist-Shoulder;
            float d=delta.magnitude;
            var axis=delta/d;
            float along=(upper*upper-lower*lower+d*d)/(2*d);
            var normal=new Vector2(-axis.y,axis.x);
            var elbow=Shoulder+axis*along+normal*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
            float angle=Mathf.Lerp(.15f,2.32f,u);
            float curl=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.82f,1,grip));
            paint.SetVector(GripId,new Vector4(grip,Mathf.Sin(angle),Mathf.Cos(angle),curl));
            paint.SetVector(JointsId,new Vector4(elbow.x,elbow.y,wrist.x,wrist.y));
        }
    }
}
