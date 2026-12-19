using UnityEngine;
using V3=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class SessionGear
    {
        // 话筒支架不随演员移动，伸缩臂跟踪嘴部；掌心压在臂杆的观众一侧。
        static readonly V3 MicFoot=new(-.37f,1.31f,-.27f), MicRest=new(-.13f,1.76f,-.26f);
        Transform boom, capsule;
        void BuildMic()
        {
            var f=new Furnishing();
            f.Disc(MicFoot.x,.046f,MicFoot.z,.236f,.046f,.174f,Black);
            f.Disc(MicFoot.x,.075f,MicFoot.z,.184f,.04f,.122f,Slate);
            f.Rod(new(MicFoot.x,.04f,MicFoot.z),MicFoot,.038f,Ink);
            f.Rod(new(MicFoot.x,.16f,MicFoot.z-.035f),MicFoot+V3.back*.035f,.011f,Steel);
            f.Rod(MicFoot-V3.up*.51f,MicFoot-V3.up*.40f,.054f,Gold);
            f.Disc(MicFoot.x,MicFoot.y,MicFoot.z,.08f,.08f,.063f,Slate);
            if(Level>=2)Monitor(f);
            Bake(f,root,"Microphone stand");
            f=new Furnishing();
            f.Rod(V3.zero,V3.up,.047f,Black);
            f.Rod(V3.up*.5f,V3.up*.89f,.055f,Slate);
            f.Rod(V3.up*.78f,V3.up*.83f,.059f,Mint);
            boom=Bake(f,root,"Microphone arm");
            f=new Furnishing();
            f.Disc(0,0,0,.112f,.127f,.105f,Ink);
            f.Disc(0,.009f,-.018f,.101f,.114f,.103f,Steel);
            f.Disc(-.037f,.055f,-.09f,.031f,.023f,.014f,Ivory);
            f.Rod(V3.down*.032f,V3.down*.012f,.12f,Slate);
            if(Level>=2)Grille(f);
            capsule=Bake(f,root,"Vocal grille");
        }

        void AimMic(V3 target)
        {
            V3 axis=target-MicFoot;
            boom.localPosition=MicFoot;
            boom.localRotation=Quaternion.FromToRotation(V3.up,axis);
            boom.localScale=new V3(1,axis.magnitude,1);
            capsule.localPosition=target;
            capsule.localRotation=boom.localRotation;
        }

        internal V3 Microphone(V3 mouth,float grip)
        {
            V3 target=root.InverseTransformPoint(mouth)+new V3(-.13f,-.089f,-.231f);
            AimMic(V3.Lerp(MicRest,target,grip));
            if(grip>=1)Pressed++;
            return boom.TransformPoint(new V3(0,.595f,-.055f));
        }

        const float HeadY=.997f, BrassY=1.17f, StickLength=.365f;
        readonly Transform[] sticks=new Transform[2], cymbals=new Transform[2];
        static V3 Head(int side)=>new(side*.358f,HeadY,-.406f);
        static V3 Brass(int side)=>new(side*.839f,BrassY,-.36f);

        void BuildDrums()
        {
            var f=new Furnishing();
            Bench(f,Slate);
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
                f.Rod(p-V3.up*.25f,p-V3.up*.031f,.284f,shell);
                f.Rod(p-V3.up*.254f,p-V3.up*.209f,.293f,Ink);
                f.Rod(p-V3.up*.053f,p-V3.up*.007f,.299f,Steel);
                f.Rod(p-V3.up*.019f,p,.285f,Ivory);
                for(int j=-1;j<=1;j++)
                {
                    float dx=.197f*j;
                    V3 v=p+new V3(dx,0,-Sqrt(.081f-dx*dx));
                    f.Rod(v-V3.up*.221f,v-V3.up*.044f,.015f,Steel);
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
                cymbals[index]=Bake(brass,root,"Crash "+index);
                var rod=new Furnishing();
                rod.Rod(V3.down*.115f,V3.up*StickLength,.023f,0x623D38);
                rod.Rod(V3.down*.093f,V3.up*StickLength,.017f,Gold);
                rod.Rod(new V3(0,-.09f,-.021f),new V3(0,StickLength,-.021f),.009f,Gold);
                rod.Disc(0,StickLength,0,.026f,.026f,.026f,Ivory);
                sticks[index]=Bake(rod,root,"Stick "+index);
            }
            if(Level>=2)FloorToms(f);
            Bake(f,root,"Tom pair and bass drum");
        }

        void ParkDrums()
        {
            for(int i=0;i<2;i++)
            {
                int side=2*i-1;
                cymbals[i].localPosition=Brass(side);
                cymbals[i].localRotation=Quaternion.identity;
                sticks[i].localPosition=Head(side)+new V3(side*.117f,.026f,.026f);
                sticks[i].localRotation=Quaternion.Euler(0,16*side,90*side);
            }
        }

        // 在交替拍上击中鼓皮。每四拍一次跨向铜镲，只有离开鼓皮时才横移。
        internal V3 Drumstick(int side,PerformancePhrase phrase,float grip)
        {
            int i=(side+1)/2;
            float beat=phrase.Beat-i*.5f;
            float phase=Repeat(beat+.5f,1)-.5f;
            float rise=SmoothStep(0,1,(Abs(phase)-.06f)/(phase<0 ? .23f:.38f));
            float crash=Repeat(beat+2+(side<0?2:0),4)-2;
            float change=1-SmoothStep(0,1,(Abs(crash)-.13f)/.55f);
            var cym=cymbals[i];
            cym.localPosition=Brass(side);
            cym.localRotation=Quaternion.Euler(0,0,side*8*Sin(crash*PI*7)*change*grip);
            // 接触铜镲上盖的 30° 环顶点，包含击打后的晃动。
            V3 brassTop=cym.localPosition+cym.localRotation*new V3(-.10825318f*side,.0445f,0);
            V3 surface=V3.Lerp(Head(side),brassTop,change);
            float angle=Lerp(.89f,-.67f,rise*Min(phrase.Gain,1.19f));
            V3 direction=new V3(-side*Cos(angle),-Sin(angle),-.14f).normalized;
            if(change>0)
            {
                V3 outside=new V3(side*.71f,-.68f+rise,-.16f).normalized;
                direction=V3.Slerp(direction,outside,change).normalized;
            }
            float lift=rise*.41f*phrase.Gain;
            V3 tip=surface+V3.up*(.026f+lift);
            var rod=sticks[i];
            rod.localPosition=V3.Lerp(Head(side)+new V3(side*.117f,.026f,.026f),tip-direction*StickLength,grip);
            rod.localRotation=Quaternion.Slerp(Quaternion.Euler(0,16*side,90*side),Quaternion.FromToRotation(V3.up,direction),grip);
            if(rise==0 && grip>=1)Pressed++;
            return rod.TransformPoint(V3.zero)+V3.back*.035f;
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
            Bake(f,root,"Instrument rack");

            f=new Furnishing();
            float length=bass?1.15f:.87f;
            int finish=Level switch
            {
                3=>bass?0x704BB0:0xBA302F,
                2=>bass?0x136994:0x984A2C,
                _=>bass?0x299E92:0xCD6529
            };
            float scale=bass?1.18f:.93f;
            f.Disc(-.19f,0,0,.295f*scale,.316f*scale,.114f,Ink);
            f.Disc(.075f,0,0,.254f*scale,.215f*scale,.105f,Ink);
            f.Disc(-.19f,0,-.029f,.278f*scale,.297f*scale,.098f,finish);
            f.Disc(.075f,0,-.029f,.234f*scale,.193f*scale,.092f,finish);
            f.Disc(-.21f,.113f,-.103f,.135f,.044f,.022f,bass?Mint:Gold);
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
            if(bass)
            {
                for(int i=0;i<9;i++)f.Box(.264f+i*.079f,0,-.145f,.012f,.136f,.013f,Gold);
                f.Disc(.055f,-.078f,-.094f,.179f,.105f,.035f,Ivory);
                f.Box(.047f,0,-.132f,.077f,.193f,.037f,Ink);
                for(int i=0;i<2;i++)f.Disc(-.20f+i*.098f,-.17f,-.121f,.032f,.032f,.02f,Gold);
            }
            else
            {
                f.Box(0,0,-.117f,.044f,.164f,.078f,Ivory);
                for(int i=-1;i<=1;i+=2)
                {
                    V3 p=new(-.075f,.105f*i,-.122f);
                    f.Rod(p+new V3(-.052f,-.014f,0),p+new V3(.048f,.014f,0),.012f,Black);
                    f.Disc(p.x-.054f,p.y-.014f,p.z,.019f,.023f,.01f,Ink);
                }
            }
            if(Level>=2)Inlay(f,length,bass);
            instrument=Bake(f,root,bass?"Electric bass":"Violin");
            if(!bass)
            {
                f=new Furnishing();
                f.Rod(V3.zero,V3.up*.935f,.017f,Gold);
                f.Rod(V3.right*.038f,V3.up*.935f+V3.right*.038f,.008f,Ivory);
                f.Box(.016f,.036f,0,.076f,.107f,.052f,Black);
                f.Box(.016f,.914f,0,.066f,.044f,.041f,Gold);
                bow=Bake(f,instrument,"Violin bow");
            }
        }

        void HoldStrings(bool bass,float beat,float grip)
        {
            float sway=Sin(beat*PI*.5f);
            float tilt=bass?23+5*sway:-12+3*sway;
            var live=bass?new V3(-.213f,1.03f+.035f*sway,-.216f):new V3(-.21f,1.562f+.033f*sway,-.20f);
            instrument.localPosition=V3.Lerp(new V3(0,Part==5 ? .60f:.51f,.027f),live,grip);
            instrument.localRotation=Quaternion.Euler(0,0,Lerp(80,tilt,grip));
            if(Part==2)
            {
                float draw=.489f+.234f*Sin(beat*PI*.5f+.31f);
                bow.localPosition=V3.Lerp(new V3(-.231f,.338f,StringFace),new V3(-.038f,-draw,StringFace-.013f),grip);
                bow.localRotation=Quaternion.Euler(0,0,Lerp(-80,0,grip));
            }
        }

        internal void StringTargets(PerformancePhrase phrase,float grip,out V3 picking,out V3 stopping)
        {
            bool bass=Part==5;
            float beat=phrase.Beat;
            HoldStrings(bass,beat,grip);
            float note=Sin(beat*PI*.5f);
            stopping=instrument.TransformPoint(new V3((bass ? .735f:.591f)+.098f*note,.01f,StringFace-.012f));
            picking=bass ? instrument.TransformPoint(new V3(-.071f,.0315f*Cos(PI*beat),StringFace-.005f))
                         : bow.TransformPoint(new V3(.017f,.062f,-.026f));
            if(grip>=1)Pressed+=2;
        }
    }
}
