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
                case RoomAction.Planning:
                    item.Plan(elapsed,out var leftMark,out var rightMark);
                    TouchObject(item,-1,leftMark,1,who==1);
                    TouchObject(item,1,rightMark,1,who==1 || who==2);
                    break;
                case RoomAction.Laptop:
                    for(int side=-1;side<=1;side+=2)
                    {
                        var finger=item.LaptopTip(side,deskPose,out bool contact);
                        Reach(null,side,finger,1,true,contact,item);
                    }
                    break;
                case RoomAction.Vocal: SingIntoMic(item,elapsed);break;
                case RoomAction.Sofa: SofaBreak(item,elapsed);break;
                case RoomAction.Vinyl:
                    item.SampleVinyl(elapsed,out var l,out float lg,out var r,out float rg);
                    TouchObject(item,-1,l,lg);
                    TouchObject(item,1,r,rg);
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
            if(gear.Recording)
            {
                if(gear.Part==0)
                {
                    RecordVocal(gear);
                    return;
                }
                MonitorPhones();
            }
            if(gear.Part==0)
            {
                var lips=OnBody(Lips[who]);
                var mouth=renderer.transform.TransformPoint(new Vector3(lips.x-512,bottom-lips.y,0));
                var song=new RehearsalPose(phrase);
                V rest=Resting(-1);
                var lowered=renderer.transform.TransformPoint(new Vector3(rest.x-512,bottom-rest.y,-.205f));
                Reach(gear,-1,gear.Microphone(mouth,lowered,grip,song),grip,false,true);
                // 空手从肩旁自然下垂。长音向前倾时掌心滑到大腿外侧，换气时手腕滞后。
                float trail=Sin((phrase.Beat-.35f)*PI*.5f);
                V hand=V.Lerp(Resting(1),right+new V(81-65*song.Belt+14*trail,
                    405+17*song.Belt-22*song.Dip-12*song.Breath),grip);
                V elbow=V.Lerp(Elbow(1,hand),right+new V(78-13*song.Belt+6*song.Sway,203-6*song.Dip),grip);
                Arm(true,elbow,hand);
                LooseFingers(hand,(hand-elbow).normalized,song.Belt);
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
            float swing=side*(.15f*Sin(clock*4.4f)+.85f*strideSwing);
            return (side<0?left:right)+new V(side*(99+12*swing)+swing*30,396-48*swing);
        }

        V Elbow(int side,V hand)
        {
            V shoulder=side<0?left:right;
            return V.Lerp(shoulder,hand,.49f)+new V(side*94,Clamp((350-(hand.y-shoulder.y))*.4f,23,142));
        }

        // 弓手的两段投影长度之和固定。由肩和弓根反求肘点，始终取靠下的解。
        static V BowElbow(V shoulder,V hand,float draw)
        {
            V reach=hand-shoulder;
            float length=Max(.001f,reach.magnitude);
            V axis=reach/length;
            float upper=Lerp(160,195,draw),lower=360-upper;
            float along=Clamp((length*length+upper*upper-lower*lower)/(2*length),-upper,upper);
            return shoulder+axis*along+new V(-axis.y,axis.x)*Sqrt(Max(0,upper*upper-along*along));
        }

        // 肩点留在画面层，前臂逐渐伸向乐器，手腕与指尖共享同一深度。
        // 键盘用食指末端与键面接触；握持用手心包裹把手。
        void Reach(SessionGear gear,int side,Vector3 target,float grip,bool fingers,bool touching,RoomStation station=null)
        {
            V tip=Locate(target,out float depth);
            bool typing=station?.Action==RoomAction.Laptop;
            V offset=fingers?FingerOffset(side):V.zero;
            V palm=typing?Locate(station.LaptopPalm(side),out _):V.Lerp(Resting(side),tip-offset,grip);
            if(typing)offset=tip-palm;
            V shoulder=side<0?left:right;
            int start=points.Count;
            V elbow=Elbow(side,palm);
            if(gear!=null && gear.Part==0)
            {
                // 手柄已经完成抬手插值，不再对手掌二次插值。
                palm=tip;
                var song=new RehearsalPose(phrase);
                V support=shoulder+new V(-71-56*song.Belt,154-67*song.Belt+26*song.Breath);
                elbow=V.Lerp(Elbow(side,palm),support,grip);
            }
            if(gear!=null && gear.Part==2)
            {
                // 左臂托住琴颈，右臂以肘带动弓根。拇指和虎口不随手肘绕琴杆翻面。
                var song=new RehearsalPose(phrase);
                V support=side>0 ? new V(palm.x-36,shoulder.y+144+8*song.Note)
                                 : BowElbow(shoulder,tip,song.Draw);
                elbow=V.Lerp(elbow,support,grip);
            }
            if(gear!=null && gear.Part==3)
            {
                float outward=side*(palm.x-shoulder.x);
                V drumElbow=shoulder+new V(side*Clamp(.33f*outward+56,65,113),Clamp(.37f*(palm.y-shoulder.y)+190,195,276));
                elbow=V.Lerp(elbow,drumElbow,grip);
            }
            if(station!=null && !typing)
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
            bool keys=gear!=null && (gear.Part==1 || gear.Part==4);
            if(keys)
            {
                // 沿用工作室的前伸袖型。指尖换键，手腕只跟一部分，肘部靠近肩下。
                V home=Locate(gear.KeyHome(side),out _);
                V travel=tip-home;
                bool rolled=who==1 || who==3;
                float slide=travel.x-Clamp(.44f*travel.x,-24,24);
                V wrist=home+new V((rolled?-3:7)*side+slide,-44+.36f*travel.y);
                // 短袖露出的小臂向前，而不是在琴面上横着折回去。
                V support=rolled
                    ? home+new V(-side*15+.38f*slide,-99)
                    : new V(wrist.x+side*Max(104,111-side*slide*.5f),home.y-55);
                if(rolled && gear.Part==1)
                {
                    float span=Max(0,support.y-shoulder.y)*.52f;
                    support.x=shoulder.x+Clamp(support.x-shoulder.x,-span,span);
                    wrist.x=support.x+Clamp(wrist.x-support.x,-32,32);
                }
                palm=V.Lerp(Resting(side),wrist,grip);
                offset=V.Lerp(offset,tip-wrist,grip);
                elbow=V.Lerp(elbow,support,grip);
            }
            if(typing)
            {
                // 卷袖前臂朝前，肘部靠近身体。键程只影响手指。
                float reach=who switch {1=>84,3=>91,2=>111,_=>107};
                float clearance=who==1 || who==3 ? .115f : .132f;
                float support=bottom-(station.DeskHeight+clearance)/renderer.transform.localScale.y;
                elbow=new V(palm.x+side*reach,support);
            }
            if(station!=null && station.Action==RoomAction.Planning)
            {
                // 肘部靠在桌面上。外展可保留书本外侧的上臂，不让袖口穿过桌沿。
                float span=Max(288,side*(palm.x-512)+98);
                float support=bottom-(PlanningDesk.Top(station.Seat.z+depth)+.139f-station.Seat.y)/renderer.transform.localScale.y;
                if(who==1)
                {
                    // 正面屏幕遮住按键，前臂的轻微升降与对应手腕同相。
                    float key=PlanningDesk.Top(PlanningDesk.KeyRow)+PlanningDesk.TypeHeight;
                    float height=station.Seat.y+(bottom-tip.y)*renderer.transform.localScale.y;
                    float raised=Clamp01((height-key)/PlanningDesk.TypeTravel);
                    support-=19*raised;
                    span+=9*raised;
                }
                elbow=new V(512+side*span,Min(support,palm.y+72));
            }
            Arm(side>0,elbow,palm,typing || keys,keys);
            V axis=palm-shoulder;
            float length=Max(1,axis.magnitude);
            float plane=gear!=null && gear.Part==0 ? depth : Lerp(z-.012f,depth,grip);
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
            if(gear!=null && gear.Part==2) ViolinGrip(palm,side);
            else if(gear!=null && (gear.Part==0 || gear.Part==3))
            {
                Vector3 dir=renderer.transform.InverseTransformDirection(gear.HandleAxis(side));
                WrapHandle(palm,new V(dir.x,-dir.y).normalized,side,gear.Part==0);
            }
            else if(keys && (who==1 || who==3))PianoFingers(palm,palm+offset,side);
            else if(fingers)Fingers(palm,side,typing?tip:keys?palm+offset:(V?)null);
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
