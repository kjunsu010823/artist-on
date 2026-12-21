using UnityEngine;
using V3=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class SessionGear
    {
        // 스탠드, 고무링, 팝 필터는 바닥에 고정한다. 보컬이 숨을 쉴 때 입에서 팝 필터까지의 거리만 바꾼다.
        void BuildRecordingMic()
        {
            var f=new Furnishing();
            const float x=.797f, depth=-.32f;
            int metal=Level==3 ? Gold : Level==2 ? 0xD2CAD0 : 0x938BA1;
            int grill=Level==3 ? 0x775138 : 0x544B5E;
            V3 At(float y)=>new(x,y,depth);
            void Tube(float low,float high,float radius,int colour)=>f.Rod(At(low),At(high),radius,colour);
            Tube(.004f,.053f,.204f,Black);
            Tube(.053f,.068f,.152f,Slate);
            Tube(.068f,1.055f,.028f,Ink);
            Tube(1.04f,1.099f,.043f,metal);
            Tube(1.098f,1.544f,.022f,Slate);
            Tube(1.493f,1.551f,.037f,Ink);
            Tube(1.551f,1.606f,.05f,metal);
            Tube(1.606f,1.812f,.079f,grill);
            Tube(1.646f,1.80f,.083f,metal);
            Tube(1.80f,1.992f,.089f,grill);
            f.Disc(x,1.988f,depth,.089f,.051f,.089f,metal);
            for(int k=0;k<6;k++)
            {
                float y=1.818f+k*.031f;
                Tube(y,y+.012f,.091f,metal);
            }
            f.Box(x-.037f,1.901f,depth-.084f,.018f,.201f,.014f,metal);
            f.Disc(x,1.727f,depth-.085f,.021f,.022f,.008f,Ink);
            f.Disc(x,1.727f,depth-.092f,.011f,.012f,.004f,Gold);
            for(int s=-1;s<=1;s+=2)
            {
                var upper=new V3(x+s*.144f,1.743f,depth-.044f);
                f.Rod(At(1.554f),upper,.014f,Ink);
                f.Rod(upper,new V3(x-s*.076f,1.601f,depth-.095f),.009f,metal);
            }
            f.Rod(new(x-.151f,1.742f,depth-.104f),new(x+.151f,1.742f,depth-.104f),.011f,metal);
            // 구부러진 스탠드와 이중 필터 망이다. 턱선과 입 모양이 보일 공간을 확보한다.
            const float filter=x-.194f;
            var bend=new V3(filter,1.603f,depth+.095f);
            f.Rod(At(1.497f),bend,.012f,Ink);
            f.Rod(bend,new(filter,1.729f,depth+.095f),.012f,Ink);
            f.Disc(filter,1.864f,depth+.095f,.077f,.195f,.08f,Ink);
            f.Disc(filter-.004f,1.864f,depth+.063f,.070f,.178f,.066f,metal);
            f.Disc(filter-.008f,1.864f,depth+.046f,.062f,.167f,.065f,0x3B303D);
            V3 cable=At(1.574f);
            for(int k=1;k<=8;k++)
            {
                float u=k/8f;
                V3 p=At(1.574f*(1-u)+.019f*u)+new V3(.173f*Sin(u*PI)+.13f*u*u*u,0,.02f);
                f.Rod(cable,p,.011f,Black);
                cable=p;
            }
            capsule=Bake(f,root,"Booth · suspended condenser and pop screen");
        }

        // 녹음실에서는 전자 드럼을 사용한다. 패드 표면, 타격점, 하이햇 축은 연습실과 동일하여 같은 손목 및 드럼 스틱 계산을 재사용한다.
        void BuildPads(Furnishing f)
        {
            int accent=Level==3 ? Gold : Level==2 ? Mint : Steel;
            f.Rod(new(-.687f,.713f,-.394f),new(.687f,.713f,-.394f),.039f,Ink);
            f.Box(0,.239f,-.384f,.162f,.40f,.125f,Black);
            f.Rod(new(0,.306f,-.408f),new(0,.306f,-.474f),.181f,Slate);
            f.Rod(new(0,.306f,-.474f),new(0,.306f,-.489f),.151f,Ink);
            f.Box(0,.046f,-.378f,.284f,.077f,.196f,Black);
            for(int s=-1;s<=1;s+=2)
            {
                V3 pad=Head(s),cymbal=Brass(s);
                float x=s*.661f;
                f.Rod(new(x,.03f,-.394f),new(x,.845f,-.394f),.041f,Black);
                f.Rod(new(x,.03f,-.584f),new(x,.03f,-.109f),.045f,Slate);
                f.Rod(new(x,.814f,-.394f),cymbal,.018f,Steel);
                f.Rod(new(x,.684f,-.394f),new(x,.761f,-.394f),.055f,Slate);
                f.Rod(new(x,.79f,-.394f),pad-V3.up*.078f,.026f,Steel);
                f.Rod(pad-V3.up*.127f,pad-V3.up*.045f,.254f,Black);
                f.Rod(pad-V3.up*.101f,pad-V3.up*.086f,.262f,accent);
                f.Rod(pad-V3.up*.067f,pad-V3.up*.008f,.277f,Slate);
                f.Rod(pad-V3.up*.014f,pad,.242f,0xECDACE);
                for(int k=-1;k<=1;k++)
                    f.Box(pad.x+.157f*k,pad.y-.071f,pad.z-.26f+.05f*Abs(k),.033f,.064f,.03f,Ink);
                var rubber=new Furnishing();
                rubber.Disc(0,0,0,.219f,.051f,.202f,Black);
                rubber.Disc(0,.016f,0,.164f,.038f,.146f,Slate);
                rubber.Disc(0,.043f,0,.052f,.035f,.057f,accent);
                rubber.Rod(V3.up*.055f,V3.up*.101f,.017f,Ink);
                cymbals[(s+1)/2]=Bake(rubber,root,s>0?"Electronic hi-hat":"Electronic crash");
            }
            f.Box(-.744f,.752f,-.454f,.257f,.201f,.117f,Black);
            f.Box(-.744f,.782f,-.517f,.185f,.077f,.019f,accent);
            for(int i=-1;i<=1;i++)f.Disc(-.749f+.067f*i,.694f,-.519f,.022f,.022f,.015f,i==1?Red:Steel);
            Bake(f,root,"Booth · mesh heads and trigger rack");
        }

        internal void MonitorContact(V3 hand,V3 cup)
        {
            Pressed++;
            CheckContact(hand,cup);
        }
    }
}
