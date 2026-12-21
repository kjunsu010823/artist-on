using UnityEngine;
using static UnityEngine.Mathf;

namespace MusicTycoon.ArtistOn
{
    // 전체 화면 카메라의 내려다보는 각도는 4도뿐이다. 책상, 종이, 키보드, 펜 끝은 같은 완만한 경사에 놓여 가까이서도 겹치지 않는다.
    internal static class PlanningDesk
    {
        internal const float LampX=.01f;
        const float Front=-1.37f, Back=.12f, Edge=4.83f;
        internal const float KeyRow=-.28f, TypeHeight=.049f, TypeTravel=.038f;
        internal const float PageZ=-.59f, PageWidth=.94f, PageDepth=.88f;
        const float LaptopZ=-.35f, LaptopDepth=.72f, LaptopWidth=.806f;
        const int Wood=0x703A2B, Dark=0x44252A, Gold=0xE39C52, Paper=0xFFE5BB;
        internal static float Top(float z)=>1.022f+.142f*z;
        internal static Vector3 Place(float x,float z,float h=0)=>new(x,Top(z)+h,z);
        static float X(int id)=>WorldPerformer.Seat(0,id).x;

        static void Layer(Furnishing f,float x,float z,float width,float depth,int tint,float h=0,float skew=0)
        {
            float l=x-width*.5f,r=x+width*.5f,a=z-depth*.5f,b=z+depth*.5f;
            var c=Furnishing.ColorOf(tint);
            f.Quad(Place(l-skew,a,h),Place(l+skew,b,h),Place(r+skew,b,h),Place(r-skew,a,h),c,c,c,c);
        }

        internal static void Build(Transform room,int level)
        {
            Backdrop(room,level);
            var f=new Furnishing();
            f.Box(0,.009f,.08f,10.25f,.016f,3.87f,0x713D32);
            f.Box(0,.018f,-1.80f,10.03f,.004f,.057f,0xCB864D);
            f.Box(0,.019f,-1.68f,10.03f,.004f,.028f,0xD99958);
            for(int i=0;i<4;i++)Chair(f,WorldPerformer.Seat(0,i));
            Chair(f,new Vector3(-.79f,.025f,.58f));
            foreach(int side in new[]{-1,1})
            {
                float x=side*3.23f;
                foreach(float z in new[]{Front+.22f,Back-.11f})
                {
                    Vector3 foot=new(x+.056f*side,.02f,z);
                    f.Rod(foot,new Vector3(x,Top(z)-.08f,z),.068f,Wood);
                    f.Rod(foot,foot+Vector3.up*.079f,.07f,Gold);
                    f.Box(x,Top(z)-.162f,z,.19f,.17f,.17f,Wood);
                    f.Box(x,Top(z)-.205f,z,.195f,.023f,.18f,Gold);
                }
            }
            f.Box(0,Top(Front)-.134f,Front+.23f,6.55f,.108f,.08f,Dark);
            f.Box(0,Top(Front)-.109f,Front+.18f,6.46f,.044f,.043f,Wood);
            // 둥근 가장자리는 단계적으로 좁아지고 테이블 중앙에는 따뜻한 반사광을 적용한다.
            const int strips=32;
            for(int i=0;i<strips;i++)
            {
                float a=Lerp(Front,Back,i/(float)strips),b=Lerp(Front,Back,(i+1f)/strips);
                float Span(float z)
                {
                    float t=Max(0,.25f-Min(z-Front,Back-z));
                    return Edge-.25f+Sqrt(Max(0,.0625f-t*t));
                }
                float l=Span(a),r=Span(b);
                float grain=.867f+.024f*Sin(i*14.54f);
                Color rim=Color.Lerp(Furnishing.ColorOf(0x6C3527),Furnishing.ColorOf(0xCE7C49),grain*.79f);
                Color gold=Color.Lerp(Furnishing.ColorOf(0xF2A057),Furnishing.ColorOf(0xFFD086),.43f+.13f*Cos(i*1.4f));
                for(int side=-1;side<=1;side+=2)
                {
                    float x0=side<0?-l:0,x1=side<0?-r:0,x2=side<0?0:r,x3=side<0?0:l;
                    Color c1=side<0?rim:gold,c2=side<0?gold:rim;
                    f.Quad(Place(x0,a),Place(x1,b),Place(x2,b),Place(x3,a),c1,c1,c2,c2);
                    Vector3 p=Place(side*l,a),q=Place(side*r,b);
                    Lip(side<0?q:p,side<0?p:q);
                }
            }
            Lip(Place(-Edge+.25f,Front),Place(Edge-.25f,Front));
            void Lip(Vector3 a,Vector3 b)
            {
                Color upper=Furnishing.ColorOf(0xCD7750),under=Furnishing.ColorOf(0x4D2221);
                var u=Vector3.up;
                f.Quad(a-u*.135f,a,b,b-u*.135f,under,upper,upper,under);
                var line=Furnishing.ColorOf(0xFFC475);
                f.Quad(a-u*.026f-Vector3.forward*.003f,a-u*.006f-Vector3.forward*.003f,
                    b-u*.006f-Vector3.forward*.003f,b-u*.026f-Vector3.forward*.003f,line,line,line,line);
            }
            f.Bake(room,"Office.WritingDesk");
            Workspace(room);
            BankersLamp(room);
        }

        static void Chair(Furnishing f,Vector3 at)
        {
            float x=at.x,z=at.z;
            for(int s=-1;s<=1;s+=2)
            {
                f.Rod(new(x+s*.428f,.022f,z+.08f),new(x+s*.355f,.566f,z+.12f),.042f,Wood);
                f.Rod(new(x+s*.363f,.55f,z+.26f),new(x+s*.447f,1.23f,z+.38f),.053f,Wood);
            }
            f.Box(x,.566f,z+.23f,.93f,.094f,.57f,Dark);
            f.Disc(x,.629f,z+.14f,.497f,.082f,.40f,0x9E5541);
            f.Box(x,1.01f,z+.44f,.916f,.551f,.10f,Dark);
            f.Disc(x,1.276f,z+.42f,.462f,.176f,.092f,Gold);
            f.Disc(x,1.255f,z+.38f,.452f,.169f,.094f,Wood);
            f.Box(x,1.041f,z+.375f,.823f,.49f,.098f,0x58303B);
            f.Disc(x,1.226f,z+.329f,.413f,.145f,.063f,0x763A3B);
        }

        static void Backdrop(Transform room,int level)
        {
            var f=new Furnishing();
            f.Box(0,.79f,2.72f,12.3f,1.45f,.15f,0x774131);
            for(int i=0;i<45;i++)f.Box(-6.06f+.273f*i,.76f,2.63f,.019f,1.29f,.042f,0x5F302B);
            f.Box(0,1.48f,2.59f,12.24f,.097f,.14f,Wood);
            f.Box(0,1.529f,2.58f,12.24f,.022f,.14f,Gold);
            float board=level==3 ? -.78f : -.30f;
            float w=level==3?3.42f:4.28f;
            f.Box(board,3.09f,2.68f,w+.13f,1.21f,.16f,0x683826);
            f.Box(board,3.09f,2.578f,w+.056f,1.14f,.071f,0xCE8452);
            f.Box(board,3.09f,2.531f,w,1.08f,.045f,0x945137);
            f.Box(board,3.08f,2.499f,w-.09f,1.004f,.041f,0xAF6A44);
            if(level>=2)
                for(int i=0;i<3;i++)
                {
                    float x=board-w*.5f+.345f+i*.49f;
                    float y=i==1 ? 3.21f:3.13f;
                    f.Box(x,y,2.452f,.396f,i==2?.30f:.46f,.034f,i==1?0xDEAF79:0xF0D19B);
                    f.Disc(x,y+.115f,2.416f,.037f,.037f,.026f,i==1?0x6D8D76:0xA74731);
                }
            for(int i=-1;i<2;i++)
            {
                float x=board+1.51f*i;
                f.Box(x,4.11f,2.10f,.29f,.162f,.23f,Dark);
                f.Box(x,4.025f,2.08f,.32f,.043f,.24f,0xFFDE98);
            }
            // 왼쪽 아치형 스탠드 조명과 창문은 캐릭터 뒤에 둔다.
            f.Rod(new(-4.786f,.025f,1.56f),new(-4.786f,2.92f,1.56f),.029f,Wood);
            f.Rod(new(-4.786f,2.92f,1.56f),new(-4.42f,3.263f,1.56f),.031f,Gold);
            f.Rod(new(-4.42f,3.263f,1.56f),new(-4.16f,3.145f,1.56f),.031f,Gold);
            f.Disc(-4.16f,3.002f,1.55f,.329f,.201f,.305f,Dark);
            f.Disc(-4.16f,2.924f,1.50f,.356f,.061f,.325f,Gold);
            f.Disc(-4.16f,2.898f,1.47f,.295f,.058f,.303f,0xFFFFC4);
            f.Disc(-4.786f,.060f,1.55f,.256f,.060f,.256f,Wood);
            if(level>=2)
            {
                f.Disc(-5.32f,3.767f,2.06f,.25f,.14f,.18f,0x73683E);
                for(int i=0;i<12;i++)
                {
                    float x=-5.39f+.18f*Cos(2.4f*i)+.018f*i;
                    float y=3.88f+.13f*Sin(3.61f*i)-.0041f*i*i;
                    f.Disc(x,y,1.54f-.032f*i,.115f,.076f,.081f,i%3==0?0xB69A49:i%3==1?0x64703A:0x7B7B38);
                }
            }
            f.Bake(room,"Office.Pinboard");
        }

        static void BankersLamp(Transform room)
        {
            var f=new Furnishing();
            const float z=-.88f;
            float y=Top(z);
            f.Disc(LampX,y+.048f,z,.22f,.049f,.18f,Wood);
            f.Disc(LampX,y+.076f,z,.19f,.049f,.16f,Gold);
            f.Disc(LampX,y+.113f,z,.115f,.052f,.118f,0xB56A36);
            f.Rod(new(LampX,y+.092f,z),new(LampX,1.56f,z),.034f,Gold);
            f.Rod(new(LampX-.33f,1.49f,z),new(LampX+.33f,1.49f,z),.034f,Gold);
            f.Disc(LampX,1.452f,z,.337f,.058f,.20f,0xFFF6AB);
            f.Disc(LampX,1.524f,z,.367f,.134f,.21f,0x19553F);
            f.Box(LampX,1.511f,z-.122f,.658f,.151f,.184f,0x22624B);
            f.Box(LampX,1.443f,z-.132f,.687f,.022f,.197f,Gold);
            f.Box(LampX-.111f,1.57f,z-.22f,.282f,.014f,.01f,0x8AC57F);
            f.Bake(room,"Office.BankersLamp");
        }

        static void Workspace(Transform room)
        {
            var f=new Furnishing();
            // 종이, 제본 구멍, 메모지는 같은 테이블 평면에 놓으며 목록을 카메라에 보여 주지 않는다.
            float x=X(2);
            Layer(f,x,PageZ-.035f,PageWidth+.088f,PageDepth+.047f,0xAA5832,.009f);
            Layer(f,x,PageZ-.021f,PageWidth+.042f,PageDepth+.025f,0xFFDBA1,.022f);
            Layer(f,x,PageZ,PageWidth,PageDepth,Paper,.032f);
            for(int i=-1;i<=1;i++)
                Layer(f,x,PageZ+i*.139f,.56f,.023f,0xBB866B,.039f);
            for(int i=-1;i<=1;i+=2)
            {
                Layer(f,-.838f+i*.247f,-.515f,.474f,.659f,0x985333,.015f);
                Layer(f,-.838f+i*.244f,-.511f,.447f,.609f,Paper,.026f);
                for(int j=0;j<3;j++)Layer(f,-.823f+i*.255f,-.378f-.10f*j,.329f,.022f,0xD09C76,.031f);
            }
            Layer(f,.671f,-.952f,.262f,.205f,0xFDCD65,.014f,.037f);
            Layer(f,.997f,-1.047f,.29f,.224f,0xEB8961,.012f,-.013f);
            foreach(float cup in new[]{-3.115f,1.485f,3.18f})
            {
                const float z=-.698f;
                float y=Top(z);
                f.Rod(new(cup,y+.014f,z),new(cup,y+.231f,z),.104f,0xE9BB8A);
                f.Disc(cup,y+.234f,z,.108f,.025f,.115f,Paper);
                f.Disc(cup,y+.246f,z,.084f,.017f,.093f,Wood);
                f.Disc(cup+.10f,y+.128f,z+.04f,.074f,.079f,.031f,0xEABE8C);
                f.Disc(cup+.11f,y+.126f,z+.018f,.037f,.045f,.017f,Wood);
            }
            f.Bake(room,"Office.Schedule");
            f=new Furnishing();
            // 좌석 중앙선을 기준으로 바닥 받침, 키보드, 화면 힌지가 평행하도록 유지한다.
            float laptop=X(1);
            float hinge=LaptopZ-LaptopDepth*.5f;
            Layer(f,laptop,LaptopZ,LaptopWidth,LaptopDepth,0x323040,.015f);
            Layer(f,laptop,LaptopZ,LaptopWidth-.024f,LaptopDepth-.024f,0xB59B89,.035f);
            Layer(f,laptop,KeyRow,.724f,.273f,0x554551,.046f);
            for(int i=-4;i<=4;i++)Layer(f,laptop+.079f*i,KeyRow,.065f,.092f,0x85707A,TypeHeight);
            f.Box(laptop,Top(hinge)+.043f,hinge,.814f,.05f,.053f,0x42394C);
            f.Bake(room,"Office.ContractKeyboard");
            f=new Furnishing();
            f.Box(0,.214f,0,LaptopWidth,.428f,.041f,0x342939);
            f.Box(0,.214f,-.025f,LaptopWidth-.034f,.396f,.021f,0x625462);
            f.Box(0,.409f,-.038f,LaptopWidth-.048f,.011f,.008f,0xCAAA94);
            for(int j=-1;j<2;j++)f.Box(j*.04f,.214f,-.041f,.017f,.10f-.051f*Abs(j),.009f,0xDBB88B);
            var lid=f.Bake(room,"Office.ContractLaptop").transform;
            lid.localPosition=Place(laptop,hinge,.039f);
            lid.localRotation=Quaternion.Euler(-19,0,0);
        }
    }

    internal sealed partial class RoomStation
    {
        Transform readingProp;

        void ResetPlanning()
        {
            if(readingProp!=null)readingProp.gameObject.SetActive(false);
        }

        Transform ReadingProp()
        {
            var f=new Furnishing();
            if(Owner==0)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    f.Box(s*.18f,.01f,0,.353f,.383f,.089f,0xFAD7A3);
                    f.Box(s*.18f,0,-.05f,.372f,.393f,.037f,0x241C2B);
                    f.Box(s*.18f,0,-.074f,.336f,.36f,.017f,0x4B3640);
                    f.Box(s*.18f,-.135f,-.085f,.316f,.012f,.009f,0xC0834E);
                }
                f.Box(0,.003f,-.083f,.047f,.407f,.042f,0x231C26);
                return Bake(f,"Office.BoundBook");
            }
            if(Owner==3)
            {
                f.Box(0,0,0,.687f,.46f,.039f,0x211D30);
                f.Box(0,0,-.026f,.655f,.426f,.019f,0x535265);
                f.Disc(-.263f,.164f,-.04f,.032f,.032f,.012f,0x252239);
                f.Disc(-.263f,.168f,-.051f,.013f,.013f,.009f,0x8C9FAD);
                return Bake(f,"Office.Tablet");
            }
            f.Rod(Vector3.zero,new(-.035f,.074f,.012f),.012f,0x392333);
            f.Rod(new(-.031f,.061f,.01f),new(-.177f,.383f,.058f),.024f,0x92422B);
            f.Rod(new(-.156f,.346f,.05f),new(-.179f,.396f,.06f),.025f,0xFFE391);
            return Bake(f,"Office.Pencil");
        }

        internal void Plan(float t,out Vector3 left,out Vector3 right)
        {
            Vector3 Mark(float x,float z,float h)=>root.parent.TransformPoint(PlanningDesk.Place(Seat.x+x,z,h));
            if(Owner==1)
            {
                Vector3 Key(int side)
                {
                    float tap=.5f+.5f*Sin(t*10.3f+side*1.44f);
                    return Mark(side*(.268f+.020f*Sin(3.4f*t+side)),PlanningDesk.KeyRow,PlanningDesk.TypeHeight+PlanningDesk.TypeTravel*tap);
                }
                left=Key(-1);right=Key(1);
                return;
            }
            if(readingProp==null)readingProp=ReadingProp();
            if(!readingProp.gameObject.activeSelf)readingProp.gameObject.SetActive(true);
            if(Owner==2)
            {
                float stroke=Repeat(t*.487f,1);
                float trace=SmoothStep(0,1,stroke/.78f)-SmoothStep(0,1,(stroke-.78f)/.22f);
                float lift=.049f*Sin(PI*InverseLerp(.78f,1,stroke));
                readingProp.position=Mark(Lerp(-.14f,.14f,trace),PlanningDesk.PageZ+.038f*Sin(PI*12*stroke),.042f+lift);
                left=readingProp.TransformPoint(new Vector3(-.069f,.151f,-.033f));
                right=Mark(.303f,PlanningDesk.PageZ+.167f,.041f);
                return;
            }
            bool book=Owner==0;
            // 책과 화면은 좌석 방향을 바라보고 상하 각도만 유지한다. 왼쪽과 오른쪽 파지점은 물체 중앙선을 기준으로 대칭이다.
            readingProp.position=Mark(0,-.325f,(book?.249f:.297f)+.013f*Sin(t*1.86f+Owner));
            readingProp.localRotation=Quaternion.Euler(-15,0,0);
            Vector3 hold=book ? new Vector3(.345f,-.041f,-.093f) : new Vector3(.325f,-.041f,-.046f);
            right=readingProp.TransformPoint(hold);
            hold.x=-hold.x;
            left=readingProp.TransformPoint(hold);
        }
    }
}
