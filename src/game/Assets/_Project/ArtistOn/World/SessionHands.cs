using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class PerformanceRig
    {
        // 世界坐标转成演员原画坐标，角色的抬肩、移位都不改变乐器的落点。
        V Locate(Vector3 world,out float depth)
        {
            Vector3 q=renderer.transform.InverseTransformPoint(world);
            depth=q.z;
            return new V(q.x+512,bottom-q.y);
        }

        void UseFixture(RoomStation item,float elapsed)
        {
            switch(item.Action)
            {
                case RoomAction.Vocal: SingIntoMic(item,elapsed);break;
                case RoomAction.Sofa: SofaBreak(item,elapsed);break;
                case RoomAction.Vinyl:
                    item.SampleVinyl(elapsed,out var l,out float lg,out var r,out float rg);
                    TouchObject(item,-1,l,lg);
                    TouchObject(item,1,r,rg);
                    break;
                case RoomAction.Midi:
                    for(int hand=0;hand<2;hand++)
                    {
                        var key=item.MidiTip(hand,phrase,elapsed,out bool down);
                        Reach(null,hand==0?-1:1,key,1,true,down,item);
                    }
                    break;
                case RoomAction.Mix:
                    item.Mix(phrase,elapsed,out var fade,out var gain);
                    TouchObject(item,-1,fade,1);
                    TouchObject(item,1,gain,1);
                    break;
            }
        }

        void TouchObject(RoomStation station,int side,Vector3 position,float grip,bool finger=true)
            =>Reach(null,side,position,grip,finger,grip>=1,station);

        void PlayGear(SessionGear gear,float grip)
        {
            if(grip<=0)
            {
                gear.Park();
                for(int s=-1;s<=1;s+=2)
                {
                    V hand=Resting(s);
                    Arm(s>0,Elbow(s,hand),hand);
                    Fist(hand,s);
                }
                return;
            }
            gear.BeginFrame();
            if(gear.Part==0)
            {
                var lips=body+Lips[who];
                var mouth=renderer.transform.TransformPoint(new Vector3(lips.x-512,bottom-lips.y,0));
                Reach(gear,-1,gear.Microphone(mouth,grip),grip,false,true);
                V hand=V.Lerp(Resting(1),right+new V(164+100*phrase.Reach,
                    191-312*phrase.Reach+23*Sin(beat)),grip);
                Arm(true,Elbow(1,hand),hand);
                Fingers(hand,1);
                return;
            }
            if(gear.Part==3)
            {
                for(int side=-1;side<=1;side+=2)
                    Reach(gear,side,gear.Drumstick(side,phrase,grip),grip,false,true);
                return;
            }
            if(gear.Part==2 || gear.Part==5)
            {
                gear.StringTargets(phrase,grip,out var bow,out var neck);
                Reach(gear,1,neck,grip,false,true);
                Reach(gear,-1,bow,grip,gear.Part==5,true);
                return;
            }
            for(int i=0;i<2;i++)
            {
                Vector3 hit=gear.KeyTip(i,phrase,grip,out bool pressed);
                Reach(gear,i==0?-1:1,hit,grip,true,pressed);
            }
        }

        V Resting(int side)
        {
            float swing=side*Sin(clock*4.4f);
            return (side<0?left:right)+new V(side*(102+swing*29),376+swing*27);
        }

        V Elbow(int side,V hand)
        {
            V shoulder=side<0?left:right;
            return V.Lerp(shoulder,hand,.49f)+new V(side*94,Clamp((350-(hand.y-shoulder.y))*.4f,23,142));
        }

        // 肩点留在画面层，前臂逐渐伸向乐器，手腕与指尖共享同一深度。
        // 键盘用食指末端与键面接触；握持用手心包裹把手。
        void Reach(SessionGear gear,int side,Vector3 target,float grip,bool fingers,bool touching,RoomStation station=null)
        {
            V tip=Locate(target,out float depth);
            V offset=fingers?new V(-side*12,43):V.zero;
            V palm=V.Lerp(Resting(side),tip-offset,grip);
            V shoulder=side<0?left:right;
            int start=points.Count;
            V elbow=Elbow(side,palm);
            if(station!=null)
            {
                float folded=InverseLerp(330,60,palm.y-shoulder.y);
                elbow=V.Lerp(shoulder,palm,.49f)+new V(side*Lerp(84,26,folded),Lerp(39,175,folded));
                if(fingers)
                {
                    // Reach across the desk from the outside. Shortening the
                    // forearm any further would turn rolled cuffs inside out.
                    float forward=Clamp((palm.y-shoulder.y)*.5f+folded*94,72,225);
                    float reach=Clamp(side*(palm.x-shoulder.x)+136,126,240);
                    elbow=shoulder+new V(side*reach,forward);
                    if((elbow-palm).sqrMagnitude<118*118)
                        elbow=palm+new V(side*118,0);
                }
            }
            Arm(side>0,elbow,palm);
            V axis=palm-shoulder;
            float length=Max(1,axis.magnitude);
            float plane=Lerp(z-.012f,depth,grip);
            // 同一衣袖各层必须共面延伸，非线性深度会令里层轮廓穿出外套。
            float slope=Min(.00078f,Abs(plane)*.56f/length)/length;
            float armBottom=z;
            for(int i=start;i<points.Count;i++)
            {
                Vector3 p=points[i];
                V delta=palm-new V(p.x+512,bottom-p.y);
                p.z+=plane+.011f-armBottom+slope*V.Dot(delta,axis);
                points[i]=p;
            }
            int first=points.Count;
            if(fingers)Fingers(palm,side);
            else Fist(palm,side);
            // 用实际生成的指尖顶点做误差检查，不用手腕中心代替它。
            Vector3 centre=new(palm.x-512+offset.x,bottom-palm.y-offset.y,plane);
            float closest=float.MaxValue;
            int at=first;
            if(fingers)
            {
                for(int i=first;i<points.Count;i++)
                {
                    Vector3 v=points[i]-centre;
                    float dist=v.x*v.x+v.y*v.y;
                    if(dist<closest){closest=dist;at=i;}
                }
            }
            float deltaZ=plane-points[at].z;
            for(int i=first;i<points.Count;i++)
            {
                Vector3 p=points[i];
                p.z+=deltaZ;
                points[i]=p;
            }
            if(touching && grip>=1)
            {
                Vector3 anchor=fingers?points[at]:(points[first]+points[first+Sides/2])*.5f;
                var actual=renderer.transform.TransformPoint(anchor);
                if(station!=null)station.Touch(actual,target);
                else gear.CheckContact(actual,target);
            }
        }
    }
}
