using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class RoomStation
    {
        const int Walnut=0x5B2E24, ChairTrim=0x9C552F, BrassEdge=0xF2AD4E;
        const float PitchX=.056f,PitchZ=.063f,KeyRow=-.376f,ScreenZ=-.708f;
        const float ScreenWidth=.830f,ScreenHeight=.389f;
        const float BaseHeight=.027f,KeyHeight=.014f;
        internal float DeskHeight=>OtherStudios.WorkshopTop-Seat.y;
        Transform mug,laptop;

        // 의자, 조명, 컴퓨터는 좌석에 고정하고 컵은 배정된 멤버에 따라 별도로 표시한다.
        void BuildLaptop()
        {
            float h=DeskHeight;
            var f=new Furnishing();
            WorkChair(f);
            TaskLight(f,h);
            Bake(f,"Workroom.ChairAndLight");
            f=new Furnishing();
            f.Box(0,BaseHeight*.5f,-.477f,ScreenWidth+.032f,BaseHeight,.511f,0x413137);
            for(int j=-1;j<=1;j++)
                for(int i=-6;i<=6;i++)
                    f.Box(i*PitchX,BaseHeight+KeyHeight*.5f,KeyRow+j*PitchZ,.049f,KeyHeight,.054f,0x2D2023);
            f.Box(0,.032f,-.593f,.275f,.009f,.11f,0x69483D);
            // 모니터는 카메라 반대쪽을 향한다. 키보드와 양손의 건반 접촉점은 컴퓨터의 로컬 좌표를 공유한다.
            const float top=ScreenHeight+.024f, edge=ScreenWidth*.5f-.016f;
            f.Box(0,top-ScreenHeight*.5f,ScreenZ,ScreenWidth,ScreenHeight,.041f,0x3D2727);
            f.Box(0,.048f+(ScreenHeight-.021f)*.5f,ScreenZ-.018f,ScreenWidth-.017f,ScreenHeight-.021f,.014f,0xB47445);
            var shadow=Furnishing.ColorOf(0x422B2B);
            var light=Furnishing.ColorOf(0x845137);
            float z=ScreenZ-.027f;
            f.Quad(new(-edge,.047f,z),new(-edge,top-.008f,z),new(edge,top-.008f,z),new(edge,.047f,z),
                shadow,light,light,shadow);
            f.Box(0,.036f,z,ScreenWidth-.038f,.021f,.017f,0x302026);
            laptop=Bake(f,"Workroom.Laptop");
            laptop.localPosition=Vector3.up*h;

            f=new Furnishing();
            const float x=.795f,cz=-.612f;
            f.Disc(x,h+.024f,cz,.141f,.028f,.139f,Walnut);
            f.Disc(x,h+.041f,cz,.122f,.015f,.12f,0xCF8046);
            Vector3 arc=new(x+.064f,h+.192f,cz);
            for(int i=1;i<=6;i++)
            {
                float a=i*PI/6f;
                Vector3 p=new(x+.064f+.079f*Sin(a),h+.142f+.05f*Cos(a),cz);
                f.Rod(arc,p,.014f,0xFFC987);
                arc=p;
            }
            f.Rod(new(x,h+.052f,cz),new(x,h+.219f,cz),.083f,0xE8AC77);
            f.Disc(x,h+.219f,cz,.091f,.014f,.09f,0xFFE2AB);
            f.Disc(x,h+.227f,cz,.074f,.008f,.077f,Walnut);
            mug=Bake(f,"Workroom.Coffee");
            mug.gameObject.SetActive(false);
        }

        static void WorkChair(Furnishing f)
        {
            // 좌석 앞 가장자리와 의자 다리는 모두 캐릭터 무릎 뒤에 있어 정면 투영에서 바짓가랑이를 자르지 않는다.
            for(int side=-1;side<=1;side+=2)
            {
                for(int i=0;i<2;i++)
                {
                    float z=.105f+i*.368f;
                    f.Rod(new(side*.453f,.015f,z),new(side*.397f,.526f,z),.04f,i==0?ChairTrim:Walnut);
                }
                f.Rod(new(side*.41f,.492f,.465f),new(side*.542f,1.356f,.476f),.045f,ChairTrim);
            }
            f.Box(0,.527f,.30f,1.015f,.068f,.482f,Walnut);
            f.Box(0,.561f,.30f,1.025f,.027f,.483f,ChairTrim);
            f.Box(0,.619f,.30f,1.052f,.095f,.482f,0x42252A);
            f.Disc(0,.662f,.31f,.538f,.058f,.236f,0x573137);
            f.Box(0,1.143f,.47f,1.113f,.494f,.089f,Walnut);
            f.Disc(0,1.37f,.465f,.587f,.142f,.059f,ChairTrim);
            f.Disc(0,1.364f,.441f,.561f,.123f,.062f,0x5E3330);
            for(int i=-2;i<=2;i++)
                f.Box(.215f*i,1.175f,.414f,.205f,.454f-.013f*Abs(i),.075f,0x5C3532);
        }

        static void TaskLight(Furnishing f,float h)
        {
            const float x=-1.03f,z=-.54f,shade=OtherStudios.WorkshopLamp;
            f.Disc(x,h+.027f,z,.139f,.041f,.135f,Walnut);
            f.Disc(x,h+.053f,z,.125f,.032f,.119f,0xCD8434);
            f.Rod(new(x,h+.045f,z),new(x,h+.623f,z),.014f,BrassEdge);
            Vector3 previous=new(x,h+.623f,z);
            for(int i=1;i<=9;i++)
            {
                float a=i*PI/9;
                Vector3 next=new(Lerp(x,shade,.5f-.5f*Cos(a)),h+.623f+.218f*Sin(a)+.157f*i/9,z);
                f.Rod(previous,next,.014f,BrassEdge);
                previous=next;
            }
            f.Rod(new(shade,h+.716f,z),previous,.037f,0xBD7231);
            f.Disc(shade,h+.682f,z,.164f,.104f,.155f,0x994A23);
            f.Disc(shade,h+.634f,z,.181f,.048f,.175f,0xC5782D);
            f.Disc(shade,h+.607f,z,.184f,.025f,.18f,BrassEdge);
            f.Disc(shade,h+.589f,z,.165f,.025f,.157f,0xFFE495);
            f.Disc(shade,h+.576f,z,.061f,.034f,.059f,0xFFFAE0);
        }
    }
}
