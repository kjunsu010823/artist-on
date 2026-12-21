using UnityEngine;
using V3=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class SessionGear
    {
        // 무선 핸드 마이크. 그릴과 손잡이는 하나의 강체를 공유하며 손가락의 파지점은 항상 스위치 아래에 있다.
        Transform capsule;
        static readonly V3 MicHold=new(0,-.218f,-.055f);
        void BuildMic()
        {
            if(Level>=2)
            {
                var speaker=new Furnishing();
                Monitor(speaker);
                Bake(speaker,root,"Vocal monitor");
            }
            var f=new Furnishing();
            f.Rod(V3.down*.421f,V3.down*.072f,.047f,Ink);
            f.Rod(V3.down*.396f,V3.down*.118f,.039f,Slate);
            f.Rod(V3.down*.392f,V3.down*.373f,.049f,Level==3?Gold:Steel);
            f.Rod(V3.down*.123f,V3.down*.083f,.057f,Black);
            f.Disc(0,0,0,.098f,.112f,.092f,Ink);
            f.Disc(0,.006f,-.013f,.087f,.100f,.091f,Steel);
            f.Disc(-.027f,.05f,-.084f,.033f,.021f,.011f,Ivory);
            f.Rod(V3.down*.02f,V3.down*.003f,.103f,Slate);
            if(Level>=2)Grille(f);
            capsule=Bake(f,root,"Handheld vocal mic");
        }

        internal V3 Microphone(V3 mouth,V3 resting,float grip,RehearsalPose song)
        {
            if(!capsule.gameObject.activeSelf)capsule.gameObject.SetActive(true);
            float drop=song.Breath;
            var angle=Quaternion.Euler(0,0,-23f-17f*song.Belt-6f*drop+3f*song.Sway);
            var target=root.InverseTransformPoint(mouth)+
                new V3(-.115f-.048f*song.Belt-.085f*drop,-.092f+.034f*song.Belt-.345f*drop,-.215f);
            var hand=V3.Lerp(root.InverseTransformPoint(resting),target+angle*MicHold,grip);
            capsule.localRotation=Quaternion.Slerp(Quaternion.Euler(0,0,-67),angle,grip);
            capsule.localPosition=hand-capsule.localRotation*MicHold;
            if(grip>=1)Pressed++;
            return capsule.TransformPoint(MicHold);
        }

        internal V3 HandleAxis(int side)=>Part==0 ? capsule.up : sticks[(side+1)/2].up;

        const float BrassY=1.17f, StickLength=.415f, StickTip=.023f;
        readonly Transform[] sticks=new Transform[2], cymbals=new Transform[2];
        static V3 Head(int side)=>side<0?new V3(-.31f,.985f,-.406f):new V3(.335f,1.04f,-.406f);
        static V3 Brass(int side)=>new(side*.839f,BrassY,-.36f);
        static V3 RestGrip(int side)=>Head(side)+new V3(side*.127f,StickTip,.042f);
        static Quaternion RestAngle(int side)=>Quaternion.Euler(0,-12*side,90*side);

        void BuildDrums()
        {
            var f=new Furnishing();
            Bench(f,Slate);
            if(Recording) BuildPads(f);
            else BuildAcousticKit(f);
            for(int i=0;i<2;i++)
            {
                var rod=new Furnishing();
                rod.Rod(V3.down*.159f,V3.up*(StickLength-.044f),.022f,0x552F30);
                rod.Rod(V3.down*.151f,V3.up*(StickLength-.039f),.017f,0xEBA660);
                rod.Rod(new V3(0,-.148f,-.018f),new V3(0,StickLength-.039f,-.018f),.012f,0xFFE4AA);
                rod.Rod(V3.up*(StickLength-.048f),V3.up*StickLength,.012f,0xE2A45A);
                rod.Disc(0,StickLength,0,StickTip,StickTip,StickTip,Ivory);
                sticks[i]=Bake(rod,root,"Stick "+i);
            }
        }

        void BuildAcousticKit(Furnishing f)
        {
            int shell=Level==3?0x319D97:Level==2?0x54659C:Red;
            V3 drum=new(0,.416f,-.467f);
            f.Rod(drum+V3.forward*.159f,drum+V3.back*.11f,.423f,Black);
            f.Rod(drum+V3.back*.108f,drum+V3.back*.125f,.403f,Steel);
            f.Rod(drum+V3.back*.125f,drum+V3.back*.146f,.37f,shell);
            f.Rod(drum+V3.back*.146f,drum+V3.back*.153f,.336f,Ink);
            for(int j=-2;j<=2;j++)
                f.Box(j*.064f,.416f,-.626f,.038f,.206f-.064f*Abs(j),.023f,Gold);
            for(int i=0;i<10;i++)
            {
                float a=PI*i/5;
                f.Disc(.384f*Cos(a),.416f+.384f*Sin(a),-.613f,.021f,.021f,.014f,Ivory);
            }
            for(int s=-1;s<=1;s+=2)
            {
                V3 p=Head(s),c=Brass(s);
                V3 basePoint=new(s*.533f,.029f,p.z+.12f);
                f.Rod(basePoint,p-V3.up*.096f,.028f,Steel);
                f.Rod(basePoint-V3.right*.101f,basePoint+V3.right*.101f,.029f,Black);
                float depth=s<0?.20f:.254f;
                f.Rod(p-V3.up*depth,p-V3.up*.031f,.284f,shell);
                f.Rod(p-V3.up*depth,p-V3.up*(depth-.035f),.293f,s<0?Steel:Ink);
                f.Rod(p-V3.up*.053f,p-V3.up*.007f,.299f,Steel);
                f.Rod(p-V3.up*.019f,p,.285f,Ivory);
                for(int j=-1;j<=1;j++)
                {
                    float dx=.197f*j;
                    V3 v=p+new V3(dx,0,-Sqrt(.081f-dx*dx));
                    f.Rod(v-V3.up*(depth-.028f),v-V3.up*.044f,.015f,Steel);
                }
                f.Rod(new V3(c.x,.04f,c.z),c,.024f,Ink);
                f.Rod(new V3(c.x,.13f,c.z-.018f),c+V3.back*.018f,.010f,Steel);
                for(int i=-1;i<=1;i+=2)
                    f.Rod(new V3(c.x+.12f*i,.018f,c.z-.023f),new V3(c.x,.18f,c.z),.018f,Slate);
                int index=(s+1)/2;
                var brass=new Furnishing();
                brass.Disc(0,0,0,.218f,.037f,.20f,Gold);
                brass.Disc(0,.022f,0,.125f,.045f,.128f,0xE59749);
                brass.Rod(V3.zero,V3.up*.102f,.022f,Ink);
                // 하이햇 하단 심벌은 스탠드에 고정한다. 상단 심벌만 타격 후 가볍게 진동한다.
                if(s>0)f.Disc(c.x,c.y-.049f,c.z,.214f,.018f,.195f,0xCA7938);
                cymbals[index]=Bake(brass,root,s>0?"Hi-hat":"Crash");
            }
            if(Level>=2)FloorToms(f);
            Bake(f,root,"Snare, tom and bass drum");
        }

        void ParkDrums()
        {
            for(int i=0;i<2;i++)
            {
                int side=2*i-1;
                cymbals[i].localPosition=Brass(side);
                cymbals[i].localRotation=Quaternion.identity;
                sticks[i].localPosition=RestGrip(side);
                sticks[i].localRotation=RestAngle(side);
            }
        }

        // 화면 왼손은 2, 4박에 스네어를 치고 오른손은 8분음표를 연주한다. 후반 악구는 하이햇에서 탐으로 전환한다.
        // 손목은 얕은 호를 따라 이동하고 스틱은 손바닥을 중심으로 회전한다. 앞으로 향한 스틱은 정면 투시로 짧아지므로 두 평행 막대로 그리지 않는다.
        internal V3 Drumstick(int side,PerformancePhrase phrase,float grip)
        {
            int i=(side+1)/2;
            bool treble=side>0;
            float beat=Repeat(phrase.Beat,8);
            float cycle=treble?.5f:2f;
            float t=Repeat(beat-(treble?0:1),cycle);
            float remaining=cycle-t;
            float rebound=SmoothStep(0,1,(t-.018f)/(treble?.115f:.176f));
            float relax=SmoothStep(0,1,(t-(treble?.14f:.23f))/(treble?.105f:.66f));
            float prepare=1-SmoothStep(0,1,(remaining-(treble?.14f:.22f))/(treble?.12f:.63f));
            float drop=SmoothStep(0,1,(remaining-.012f)/(treble?.128f:.208f));
            float height=Lerp(rebound*.86f-relax*(treble?.17f:.33f),1,prepare)*drop;
            height*=.8f+.20f*phrase.Gain;
            float hat=0;
            if(treble)
            {
                float bar=Repeat(beat,4);
                float change=beat<4 ? 2.5f:1.5f;
                hat=1-SmoothStep(0,1,(bar-change-.036f)/.41f)+SmoothStep(0,1,(bar-3.53f)/.41f);
                height*=.87f+.13f*Cos((beat+.125f)*2*PI);
            }
            float turn=4*hat*(1-hat);
            V3 pad=Head(side)+new V3(-side*.147f,0,-.028f);
            var cym=cymbals[i];
            float ring=Sin(t*PI*9)*(1-SmoothStep(0,1,t/.36f));
            cym.localRotation=Quaternion.Euler(0,0,3*ring*grip*hat);
            V3 metal=cym.localPosition+cym.localRotation*new V3(-.10825318f,.0445f,0);
            V3 pivot=V3.Lerp(pad,metal,hat);
            float strike=Lerp(treble?-.29f:-.36f,-.205f,hat);
            float yaw=Lerp(-side*.665f,.84f,hat);
            float angle=strike+height*(treble?.86f:1.13f)+.21f*turn;
            V3 axis=new(Sin(yaw),0,-Cos(yaw));
            V3 direction=axis*Cos(angle)+V3.up*Sin(angle);
            V3 atImpact=axis*Cos(strike)+V3.up*Sin(strike);
            V3 wrist=pivot+V3.up*(StickTip+height*(treble?.045f:.062f)+turn*.041f)-atImpact*StickLength;
            // 방향을 바꿀 때 손목이 스틱 끝을 따라 가로로 쓸리지 않도록 손바닥에서 드럼 헤드까지의 깊이를 유지한다.
            wrist.x=Lerp(wrist.x,.447f,turn);
            wrist.z=Min(wrist.z,-.078f);
            var rod=sticks[i];
            rod.localPosition=V3.Lerp(RestGrip(side),wrist,grip);
            rod.localRotation=Quaternion.Slerp(RestAngle(side),Quaternion.FromToRotation(V3.up,direction),grip);
            if(height==0 && grip>=1)
            {
                Pressed++;
                CheckContact(rod.TransformPoint(V3.up*StickLength),root.TransformPoint(pivot+V3.up*StickTip));
            }
            return rod.TransformPoint(V3.zero)+V3.back*.066f;
        }

        Transform instrument,bow;
        const float StringFace=-.159f;
        void BuildStrings(bool bass)
        {
            var f=new Furnishing();
            for(int i=-1;i<=1;i+=2)
            {
                V3 leg=new(i*.225f,.028f,.017f);
                f.Rod(leg,new V3(0,.385f,.147f),.028f,Ink);
                f.Rod(leg+V3.up*.099f,leg+new V3(-i*.024f,.22f,-.023f),.029f,Slate);
            }
            f.Rod(new(0,.31f,.14f),new(0,.864f,.14f),.029f,Slate);
            f.Box(0,.85f,.093f,.315f,.063f,.109f,Ink);
            if(Level>=2)Monitor(f);
            // 악기 받침대를 발뒤꿈치 뒤로 물려 발을 들거나 발끝을 돌릴 때 지지대가 바짓가랑이를 관통하지 않게 한다.
            Bake(f,root,"Instrument rack").localPosition+=V3.forward*.14f;

            if(!bass)
            {
                BuildViolin();
                return;
            }
            f=new Furnishing();
            const float length=1.15f, scale=1.18f;
            int finish=Level switch
            {
                3=>0x704BB0,
                2=>0x136994,
                _=>0x299E92
            };
            f.Disc(-.19f,0,0,.295f*scale,.316f*scale,.114f,Ink);
            f.Disc(.075f,0,0,.254f*scale,.215f*scale,.105f,Ink);
            f.Disc(-.19f,0,-.029f,.278f*scale,.297f*scale,.098f,finish);
            f.Disc(.075f,0,-.029f,.234f*scale,.193f*scale,.092f,finish);
            f.Disc(-.21f,.113f,-.103f,.135f,.044f,.022f,Mint);
            f.Box(length*.57f,0,-.071f,length*.89f,.149f,.12f,Black);
            f.Box(length*.577f,0,-.131f,length*.873f,.121f,.019f,0x674042);
            f.Box(length-.017f,0,-.066f,.216f,.157f,.13f,finish);
            for(int i=0;i<4;i++)
            {
                float x=length-.101f+i*.052f;
                f.Rod(new V3(x,0,-.068f),new V3(x,.131f,-.068f),.013f,Steel);
                f.Disc(x,.132f,-.072f,.024f,.034f,.024f,Gold);
                f.Rod(new V3(-.345f,(i-1.5f)*.021f,StringFace),new V3(x,(i-1.5f)*.021f,StringFace),.005f,Ivory);
            }
            f.Box(-.31f,0,-.126f,.085f,.16f,.043f,Black);
            for(int i=0;i<9;i++)f.Box(.264f+i*.079f,0,-.145f,.012f,.136f,.013f,Gold);
            f.Disc(.055f,-.078f,-.094f,.179f,.105f,.035f,Ivory);
            f.Box(.047f,0,-.132f,.077f,.193f,.037f,Ink);
            for(int i=0;i<2;i++)f.Disc(-.20f+i*.098f,-.17f,-.121f,.032f,.032f,.02f,Gold);
            if(Level>=2)Inlay(f,length,true);
            instrument=Bake(f,root,"Electric bass");
        }

        // 단면은 엔드핀에서 현 방향을 따라 넥까지 배치한다. 아치형 상판, 오목한 C자 허리와 코너 블록은 동일한 외곽선을 공유한다.
        static readonly (float x,float radius)[] ViolinSections =
        {
            (-.443f,0),(-.437f,.076f),(-.418f,.141f),(-.389f,.198f),(-.350f,.237f),
            (-.298f,.257f),(-.236f,.261f),(-.174f,.246f),(-.122f,.217f),(-.095f,.218f),
            (-.089f,.183f),(-.059f,.147f),(-.018f,.131f),(.034f,.128f),(.079f,.145f),
            (.104f,.171f),(.112f,.198f),(.143f,.189f),(.196f,.207f),(.246f,.201f),
            (.291f,.178f),(.327f,.143f),(.351f,.093f),(.359f,.049f),(.363f,0)
        };
        const float ViolinStrings=-.123f;
        static readonly V3 ChinRest=new(-.265f,.147f,-.09f);
        static readonly V3 FrogGrip=new(0,.086f,-.077f);

        void ViolinPlate(Furnishing f)
        {
            Color edge=Furnishing.ColorOf(0x321B29), rib=Furnishing.ColorOf(0x773225);
            Color honey=Furnishing.ColorOf(Level==3 ? 0xFFBC68 : 0xF99645);
            Color amber=Furnishing.ColorOf(Level==3 ? 0xBF4823 : 0xC85B27);
            for(int j=1;j<ViolinSections.Length;j++)
            {
                var a=ViolinSections[j-1];
                var b=ViolinSections[j];
                for(int side=-1;side<=1;side+=2)
                {
                    // 아치형 표면에서 퍼플링, 테두리, 측판, 후판 순으로 이어 붙이며 좌우 반전 시에도 앞면의 정점 순서를 유지한다.
                    V3 u=new(a.x,0,-.058f), v=new(b.x,0,-.058f);
                    Color last=honey;
                    void Strip(float fraction,float z,Color color)
                    {
                        V3 l=new(a.x,a.radius*fraction*side,z);
                        V3 r=new(b.x,b.radius*fraction*side,z);
                        if(side==1) f.Quad(u,l,r,v,last,color,color,last);
                        else f.Quad(v,r,l,u,last,color,color,last);
                        u=l;v=r;last=color;
                    }
                    Strip(.57f,-.054f,side>0 ? honey:amber);
                    Strip(.82f,-.044f,amber);
                    Strip(.87f,-.041f,rib);
                    Strip(.92f,-.040f,honey);
                    Strip(.96f,-.036f,edge);
                    Strip(1,-.025f,edge);
                    Strip(.98f,.036f,rib);
                    Strip(1,.054f,edge);
                    Strip(0,.055f,rib);
                }
            }
        }

        void BuildViolin()
        {
            var f=new Furnishing();
            ViolinPlate(f);
            const int ebony=0x241925, varnish=0xA54620;
            // 서로 반대 방향으로 휘어진 두 f홀과 원형 끝부분을 그리고 브리지 양쪽에 여유를 둔다.
            for(int side=-1;side<=1;side+=2)
            {
                V3 a=new(-.138f,.117f*side,-.063f), b=new(-.11f,.151f*side,-.063f);
                V3 c=new(.062f,.080f*side,-.063f), d=new(.078f,.113f*side,-.063f);
                f.Rod(a,b,.011f,ebony);
                f.Rod(b,c,.013f,ebony);
                f.Rod(c,d,.010f,ebony);
                f.Disc(a.x,a.y,a.z,.021f,.021f,.009f,ebony);
                f.Disc(d.x,d.y,d.z,.018f,.018f,.009f,ebony);
            }
            f.Disc(ChinRest.x,ChinRest.y,ChinRest.z,.127f,.081f,.033f,ebony);
            f.Disc(-.266f,.146f,-.101f,.110f,.067f,.028f,Slate);
            f.Box(-.335f,0,-.07f,.218f,.063f,.044f,ebony);
            f.Disc(-.237f,0,-.083f,.09f,.064f,.024f,ebony);
            f.Box(-.018f,0,-.085f,.029f,.164f,.069f,Ivory);
            f.Box(.516f,0,-.043f,.446f,.105f,.096f,varnish);
            f.Box(.43f,0,-.093f,.581f,.122f,.04f,ebony);
            f.Box(.742f,0,-.068f,.045f,.122f,.1f,ebony);
            f.Box(.823f,0,-.069f,.191f,.095f,.093f,varnish);
            for(int i=0;i<4;i++)
            {
                float side=i%2==0 ? 1 : -1;
                float x=.743f+.049f*i, y=(i-1.5f)*.023f;
                f.Rod(new(-.205f,y,ViolinStrings),new(.726f,y,ViolinStrings),.005f,Ivory);
                f.Rod(new(x,0,-.056f),new(x,side*.098f,-.056f),.015f,ebony);
                f.Disc(x,side*.098f,-.056f,.036f,.025f,.023f,ebony);
                if(Level>=2) f.Box(-.211f,y,-.122f,.025f,.015f,.016f,Gold);
            }
            f.Disc(.936f,0,-.073f,.071f,.069f,.06f,ebony);
            f.Disc(.937f,.01f,-.09f,.060f,.054f,.057f,varnish);
            f.Disc(.946f,.006f,-.146f,.028f,.028f,.01f,Gold);
            if(Level==3) f.Disc(.937f,.006f,-.158f,.015f,.015f,.008f,ebony);
            instrument=Bake(f,root,"Violin");

            // 활털은 로컬 Y축을 따른다. 활대는 안쪽으로 약간 휘며 활 밑부분, 파지점, 활 끝이 함께 이동한다.
            f=new Furnishing();
            const float length=1.385f;
            f.Rod(V3.up*.083f,V3.up*length,.012f,Ivory);
            V3 last=new(0,.02f,-.069f);
            for(int i=1;i<=6;i++)
            {
                float t=i/6f;
                V3 end=new(0,length*t,-.069f+.025f*Sin(PI*t));
                f.Rod(last,end,.016f,i==1?ebony:0x75351D);
                last=end;
            }
            f.Box(0,length-.011f,-.035f,.033f,.043f,.089f,Gold);
            f.Box(0,FrogGrip.y,-.04f,.067f,.137f,.104f,ebony);
            f.Box(0,.013f,-.057f,.058f,.032f,.059f,Gold);
            f.Rod(new(0,.15f,-.061f),new(0,.192f,-.058f),.023f,Gold);
            bow=Bake(f,instrument,"Violin bow");
        }

        void HoldStrings(bool bass,float beat,float grip,RehearsalPose pose=default)
        {
            if(bass)
            {
                float sway=Sin(beat*PI*.5f);
                instrument.localPosition=V3.Lerp(new V3(0,.60f,.027f),new V3(-.213f,1.03f+.035f*sway,-.216f),grip);
                instrument.localRotation=Quaternion.Euler(0,0,Lerp(80,23+5*sway,grip));
                return;
            }
            // 악기는 고정된 턱받침을 중심으로 기울이고 활은 현의 접촉점을 중심으로 현을 바꾼다. 정면에서 활을 든 손이 왼쪽 아래로 펼쳐져 보인다.
            var chin=new V3(.04f+.025f*pose.Sway,1.851f+.016f*pose.Bob,-.143f);
            var tilt=Quaternion.Euler(44,47,13+1.8f*pose.Sway);
            instrument.localRotation=Quaternion.Slerp(Quaternion.Euler(0,0,80),tilt,grip);
            instrument.localPosition=V3.Lerp(new V3(0,.51f,.027f),chin-tilt*ChinRest,grip);
            var angle=Quaternion.Euler(8+2*pose.Note,0,0);
            var contact=new V3(.045f,-.0345f,ViolinStrings-.016f);
            float draw=Lerp(.545f,.915f,pose.Draw);
            bow.localRotation=Quaternion.Slerp(Quaternion.Euler(0,0,-80),angle,grip);
            bow.localPosition=V3.Lerp(new V3(-.46f,.266f,-.07f),contact-angle*(V3.up*draw),grip);
        }

        internal void StringTargets(PerformancePhrase phrase,float grip,out V3 picking,out V3 stopping)
        {
            bool bass=Part==5;
            float beat=phrase.Beat;
            var pose=bass ? default : new RehearsalPose(phrase);
            HoldStrings(bass,beat,grip,pose);
            stopping=instrument.TransformPoint(bass ? new V3(.735f+.098f*Sin(beat*PI*.5f),.01f,StringFace-.012f)
                                                   : new V3(.551f+.043f*pose.Note,-.009f,ViolinStrings-.048f));
            picking=bass ? instrument.TransformPoint(new V3(-.071f,.0315f*Cos(PI*beat),StringFace-.005f))
                         : bow.TransformPoint(FrogGrip);
            if(grip>=1)Pressed+=2;
        }
    }
}
