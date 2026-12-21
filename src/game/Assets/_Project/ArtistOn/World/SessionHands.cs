using UnityEngine;
using V=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class PerformanceRig
    {
        // 월드 좌표를 연주자의 원화 좌표로 변환한다. 캐릭터의 어깨 올림과 위치 이동은 악기 접촉점에 영향을 주지 않는다.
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
                // 빈손은 어깨 옆에서 자연스럽게 내려온다. 긴 음에서 앞으로 기울 때 손바닥이 허벅지 바깥으로 움직이고 숨을 쉴 때 손목이 늦게 움직인다.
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

        // 활을 든 손의 두 투영 길이 합은 고정한다. 어깨와 활 밑부분으로 팔꿈치 위치를 역산하며 항상 아래쪽 해를 선택한다.
        static V BowElbow(V shoulder,V hand,float draw)
        {
            V reach=hand-shoulder;
            float length=Max(.001f,reach.magnitude);
            V axis=reach/length;
            float upper=Lerp(160,195,draw),lower=360-upper;
            float along=Clamp((length*length+upper*upper-lower*lower)/(2*length),-upper,upper);
            return shoulder+axis*along+new V(-axis.y,axis.x)*Sqrt(Max(0,upper*upper-along*along));
        }

        // 어깨점은 화면 레이어에 두고 아래팔은 악기를 향해 점차 뻗는다. 손목과 손끝은 같은 깊이를 공유한다.
        // 건반은 검지 끝으로 건반 면에 접촉하고 손잡이는 손바닥으로 감싸 쥔다.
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
                // 손잡이에는 이미 손 올림 보간이 적용되어 있으므로 손바닥을 다시 보간하지 않는다.
                palm=tip;
                var song=new RehearsalPose(phrase);
                V support=shoulder+new V(-71-56*song.Belt,154-67*song.Belt+26*song.Breath);
                elbow=V.Lerp(Elbow(side,palm),support,grip);
            }
            if(gear!=null && gear.Part==2)
            {
                // 왼팔은 악기 넥을 받치고 오른팔은 팔꿈치로 활 밑부분을 움직인다. 엄지와 검지 사이 공간은 팔꿈치를 따라 활대 반대편으로 뒤집히지 않는다.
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
                // 작업실의 앞으로 뻗는 소매 모양을 재사용한다. 손끝이 건반을 옮기면 손목은 일부만 따라가고 팔꿈치는 어깨 아래에 가깝게 유지한다.
                V home=Locate(gear.KeyHome(side),out _);
                V travel=tip-home;
                bool rolled=who==1 || who==3;
                float slide=travel.x-Clamp(.44f*travel.x,-24,24);
                V wrist=home+new V((rolled?-3:7)*side+slide,-44+.36f*travel.y);
                // 반소매에서 노출된 아래팔은 피아노 표면 위에서 가로로 되접히지 않고 앞쪽으로 뻗는다.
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
                // 접은 소매의 아래팔은 앞을 향하고 팔꿈치는 몸에 가깝게 둔다. 건반 움직임은 손가락에만 영향을 준다.
                float reach=who switch {1=>84,3=>91,2=>111,_=>107};
                float clearance=who==1 || who==3 ? .115f : .132f;
                float support=bottom-(station.DeskHeight+clearance)/renderer.transform.localScale.y;
                elbow=new V(palm.x+side*reach,support);
            }
            if(station!=null && station.Action==RoomAction.Planning)
            {
                // 팔꿈치는 책상 위에 둔다. 팔을 펼쳤을 때 책 바깥쪽 위팔을 보존하고 소맷단이 책상 가장자리를 관통하지 않게 한다.
                float span=Max(288,side*(palm.x-512)+98);
                float support=bottom-(PlanningDesk.Top(station.Seat.z+depth)+.139f-station.Seat.y)/renderer.transform.localScale.y;
                if(who==1)
                {
                    // 정면 화면에서 모니터가 건반을 가린다. 아래팔의 작은 상하 움직임은 해당 손목의 움직임과 같은 위상을 유지한다.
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
            // 같은 소매의 각 레이어는 동일 평면으로 연장해야 한다. 비선형 깊이는 내부 레이어가 외투 밖으로 드러나게 한다.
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
            // 손목 중심으로 대체하지 말고 실제 생성된 손끝 정점으로 오차를 검사한다.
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
