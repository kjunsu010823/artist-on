using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal static class OtherStudios
    {
        const int Walnut = 0x764638, Oak = 0xB36B44, Honey = 0xECA965;
        const int Bronze = 0xA56D43, Brass = 0xF9C672, Cream = 0xFFE3AD;
        const int Ink = 0x262032, Ebony = 0x462B2C;
        const int Mint = 0x97EFE2;

        internal static void Furnish(Transform room, int id, int level)
        {
            if (level < 1 || room == null) return;
            switch (id)
            {
                case 0: Office(room, level); break;
                case 1: Workroom(room, level); break;
                case 3: Recording(room, level); break;
                case 4: Lounge(room, level); break;
            }
        }

        static void Office(Transform room, int level)
        {
            PlanningDesk.Build(room, level);
            if (level < 2) return;
            var shelves = new Furnishing();
            shelves.Box(-5.54f,1.88f,2.57f,1.08f,3.74f,.16f,Ebony);
            foreach (float x in new[] {-6.03f,-5.05f})
                shelves.Box(x,1.88f,2.12f,.10f,3.74f,.91f,Oak);
            for (int i=0; i<=3; ++i)
                shelves.Box(-5.54f,1.14f+i*.85f,2.14f,.89f,.08f,.89f,Oak);
            shelves.Box(-5.54f,.55f,2.08f,.87f,1.10f,.77f,Walnut);
            shelves.Box(-5.54f,.84f,1.66f,.23f,.05f,.08f,Brass);
            Books(shelves,-5.93f,1.18f,5);
            Books(shelves,-5.77f,2.03f,4);
            shelves.Box(-5.54f,3.63f,1.99f,.86f,.046f,.53f,Cream);
            shelves.Bake(room,"Office.Archive");

            if (level < 3) return;
            var award = new Furnishing();
            award.Box(1.98f,2.84f,2.688f,1.42f,1.42f,.15f,Brass);
            award.Box(1.98f,2.84f,2.61f,1.27f,1.28f,.05f,Ebony);
            award.Disc(1.98f,2.86f,2.56f,.55f,.55f,.068f,0xF0A43C);
            award.Disc(1.98f,2.86f,2.52f,.46f,.46f,.043f,Brass);
            award.Disc(1.98f,2.86f,2.47f,.233f,.233f,.032f,Ebony);
            award.Disc(1.98f,2.86f,2.44f,.05f,.05f,.02f,Cream);
            award.Bake(room,"Office.GoldRecord");
            Plant(room,"Office.Fig",5.42f,1.94f);
        }

        internal const float WorkshopTop=.979f, WorkshopLamp=-.79f;

        static void Workroom(Transform room, int level)
        {
            var f=new Furnishing();
            Panel(f,-4.85f,2.22f,2.83f,2.58f,3.94f,0x382829,0x542D21);
            for(int i=0;i<16;++i)
            {
                float x=-6.052f+.16f*i;
                f.Box(x,2.22f,2.74f,.127f,3.94f,.15f,i%3==0?0x985035:0x80432F);
                Panel(f,x-.046f,2.22f,2.66f,.018f,3.94f,0x783E26,0xC67444);
            }
            for(int i=-1;i<=1;++i)
            {
                f.Box(i*2,4.05f,2.45f,.28f,.18f,.26f,Ebony);
                f.Box(i*2,3.95f,2.41f,.205f,.043f,.24f,0xFFF1B5);
            }
            for(int side=-1;side<=1;side+=2)
                f.Box(4.3f+side*.72f,2.57f,2.55f,.038f,2.72f,.08f,Ebony);
            f.Box(4.3f,3.11f,2.55f,2.87f,.043f,.08f,Ebony);

            // 네 좌석은 하나의 테이블 상판을 공유한다. 모든 다리는 무릎을 피하며 뒤쪽 가장자리에는 의자와 캐릭터를 배치한다.
            const float h=WorkshopTop;
            f.Box(0,h-.067f,-.50f,10.95f,.134f,.90f,0xA2532C);
            f.Box(0,h-.147f,-.50f,10.78f,.029f,.82f,0x5E3024);
            Panel(f,0,h-.022f,-.953f,10.95f,.035f,0xCE7031,0xF7B765);
            for(int i=-2;i<=2;++i)
            {
                float x=Mathf.Abs(i)==2?i*2.475f:i*2.4f;
                f.Box(x,.416f,-.50f,.194f,.832f,.747f,Walnut);
                Panel(f,x,.412f,-.876f,.187f,.815f,0x8F482A,0x612D20);
                Panel(f,x-.059f,.416f,-.88f,.033f,.813f,0xAE6037,0x7B3927);
                if(level>=2)
                {
                    f.Box(x,.047f,-.50f,.211f,.094f,.773f,Ebony);
                    f.Box(x,.096f,-.50f,.215f,.017f,.778f,Brass);
                }
            }
            if(level>=3)
            {
                Panel(f,0,h-.105f,-.955f,10.90f,.013f,Bronze,Brass);
                for(int i=-1;i<=1;i++)f.Box(i*2,3.984f,2.42f,.295f,.027f,.362f,Brass);
            }
            WorkshopIvy(f,-1,level);
            WorkshopIvy(f,1,level);
            f.Bake(room,"Workroom.SharedDesk");
        }

        static void WorkshopIvy(Furnishing f,int side,int level)
        {
            float x=side*5.17f;
            const float h=WorkshopTop,z=-.58f;
            f.Rod(new(x,h,z),new(x,h+.042f,z),.186f,Walnut);
            f.Rod(new(x,h+.042f,z),new(x,h+.269f,z),.135f,0xCA884B);
            f.Rod(new(x,h+.243f,z),new(x,h+.293f,z),.158f,Brass);

            // 동일 메시의 두 가지 색상 잎은 중앙 잎맥으로 빛을 향하는 면과 뒤쪽 면을 구분한다.
            void Leaf(Vector3 p,float dx,float dy,float width,bool bright)
            {
                var axis=new Vector3(side*dx,dy,0);
                var ridge=p+axis*.43f+Vector3.back*.013f;
                var edge=new Vector3(axis.y,-axis.x,0).normalized*width;
                var a=Furnishing.ColorOf(bright?0xC3BE51:0x81903C);
                var b=Furnishing.ColorOf(bright?0x718237:0x465B2A);
                var c=Furnishing.ColorOf(0x394526);
                f.Quad(p,ridge-edge,p+axis,ridge,b,a,b,a);
                f.Quad(p,ridge,p+axis,ridge+edge,c,b,c,c);
            }

            for(int i=-3;i<=3;i++)
            {
                float dx=i*.082f;
                var stem=new Vector3(x+side*.36f*dx,h+.27f,z-.09f-.017f*i);
                Leaf(stem,dx,.25f-.034f*i*i,.091f,(i+side)%3!=0);
                if(i%2!=0)Leaf(stem+Vector3.back*.093f,dx*.81f,-.14f,.076f,true);
            }
            for(int trail=0;trail<2;trail++)
            {
                float reach=trail==0?.337f:.225f;
                int count=(trail==0?4:2)+level;
                var vine=new Vector3(x+side*.10f,h+.32f,-.99f-.035f*trail);
                for(int i=0;i<count;i++)
                {
                    var next=new Vector3(x+side*(reach+.028f*Mathf.Sin(i*1.73f+side)),h+.256f-i*.117f,vine.z);
                    f.Rod(vine,next,.012f,0x72712D);
                    Leaf(next+Vector3.back*.015f,((i+trail)%2==0?.13f:-.085f),-.167f,.065f,(i+trail)%3!=1);
                    vine=next;
                }
            }
        }

        // C안의 유리 프레임, 뒷벽, 콘솔은 동일한 물리 크기를 사용한다. 악기를 바꿔도 녹음실 위치는 바뀌지 않는다.
        static void Recording(Transform room,int level)
        {
            var booth=new Furnishing();
            var seat=WorldPerformer.Seat(3,0);
            float cx=seat.x;
            const float half=2.48f, front=-.32f, rear=2.69f;
            booth.Box(cx,seat.y*.5f,1.19f,half*2,seat.y,3.04f,Walnut);
            booth.Box(cx,seat.y-.028f,front-.018f,half*2,.034f,.041f,Honey);
            booth.Box(cx,1.93f,rear,half*2,3.52f,.18f,Ebony);
            Panel(booth,cx,1.93f,2.594f,4.82f,3.49f,0x682C29,0x8A3728);
            booth.Box(cx,3.72f,1.19f,half*2+.15f,.16f,3.16f,Walnut);
            booth.Box(cx,3.664f,front-.081f,half*2,.033f,.031f,Brass);
            booth.Box(cx,3.547f,1.50f,.44f,.055f,.21f,Cream);
            for(int side=-1;side<=1;side+=2)
            {
                float x=cx+side*half;
                booth.Box(x,1.88f,1.19f,.16f,3.58f,3.16f,Walnut);
                booth.Box(x-side*.058f,1.88f,front-.089f,.031f,3.58f,.03f,Brass);
                float mid=cx+side*1.54f;
                if(level==1)
                {
                    booth.Box(mid,.32f,2.22f,.89f,.075f,.38f,Ebony);
                    booth.Box(mid,.58f,2.25f,.087f,.5f,.13f,Ink);
                }
                if(level<3)
                {
                    float y=level==1?1.76f:2.06f,h=level==1?2.34f:1.79f;
                    booth.Box(mid,y,2.40f,1.12f,h,.17f,level==1?Ebony:Walnut);
                    Panel(booth,mid,y,2.305f,1.00f,h-.13f,level==1?0x613839:0x813922,level==1?0xA9623D:0xD47435);
                    if(level==2)booth.Box(mid,2.887f,2.252f,.27f,.035f,.079f,Brass);
                }
                else
                    for(int i=0;i<9;++i)
                    {
                        float u=cx+side*(1.08f+i*.139f);
                        booth.Box(u,1.926f,2.41f,.095f,3.37f,.18f,i%3==0?Bronze:Oak);
                        Panel(booth,u-.026f,1.926f,2.306f,.022f,3.37f,0xA55429,0xF6B658);
                    }
            }
            // 반사는 유리 가장자리에만 두어 스틱, 활, 마이크의 전체 실루엣이 보이게 한다.
            GlassGleam(booth,cx-2.31f,front-.06f,.066f);
            GlassGleam(booth,cx-2.17f,front-.06f,.023f);
            GlassGleam(booth,cx+1.77f,front-.06f,.043f);
            const float door=.247f;
            booth.Box(door,1.65f,2.61f,1.73f,3.30f,.23f,Ebony);
            booth.Box(door,1.62f,2.475f,1.54f,3.23f,.072f,0x874932);
            booth.Box(door,2.09f,2.422f,.532f,1.19f,.048f,Oak);
            Panel(booth,door,2.09f,2.392f,.473f,1.128f,0x583333,0x251827);
            booth.Box(door,2.398f,2.374f,.167f,.033f,.017f,Brass);
            booth.Disc(door+.56f,1.35f,2.34f,.084f,.084f,.052f,Bronze);
            booth.Box(door+.47f,1.352f,2.286f,.246f,.036f,.037f,Brass);
            booth.Box(door,3.617f,2.61f,1.33f,.545f,.16f,Ink);
            booth.Bake(room,"Recording.VocalBooth");
            RecordingConsole.Build(room,level,door);
        }

        static void GlassGleam(Furnishing f,float x,float z,float width)
        {
            var upper=Furnishing.ColorOf(0xBF98A3);
            var lower=Furnishing.ColorOf(0x61495F);
            f.Quad(new Vector3(x,1.96f,z),new Vector3(x+.47f,3.32f,z),
                   new Vector3(x+.47f+width,3.32f,z),new Vector3(x+width,1.96f,z),
                   lower,upper,upper,lower);
        }

        static void Lounge(Transform room,int level)
        {
            var lamp = new Furnishing();
            lamp.Disc(-5.55f,.085f,1.97f,.39f,.085f,.30f,Bronze);
            lamp.Rod(new Vector3(-5.55f,.10f,1.97f),new Vector3(-5.55f,2.97f,1.97f),.055f,Ebony);
            for(int i=0;i<8;i++)
                lamp.Rod(ArchPoint(i),ArchPoint(i+1),.044f,Bronze);
            lamp.Disc(-4.66f,3.21f,1.97f,.54f,.286f,.495f,0xF9B46B);
            lamp.Rod(new Vector3(-4.66f,3.005f,1.97f),new Vector3(-4.66f,3.169f,1.97f),.567f,0xFFC66B);
            lamp.Disc(-4.66f,2.97f,1.97f,.60f,.084f,.56f,0xFFF4B8);
            lamp.Bake(room,"Lounge.ArcLamp");

            var sofa = new Furnishing();
            for(int side=-1; side<=1; side+=2)
            {
                float x=-2.86f+side*1.87f;
                sofa.Box(x,.225f,1.44f,.17f,.45f,.18f,Walnut);
                sofa.Box(x,.225f,2.45f,.17f,.45f,.18f,Walnut);
                sofa.Box(x,.66f,1.92f,.51f,.68f,1.44f,0x5C6247);
                sofa.Rod(new Vector3(x,1.02f,1.21f),new Vector3(x,1.02f,2.63f),.26f,0x89905F);
                sofa.Disc(x,.85f,1.205f,.262f,.446f,.12f,0x757C52);
                float seat=-2.86f+side*.825f;
                sofa.Box(seat,1.12f,2.29f,1.606f,.98f,.58f,0x838958);
                sofa.Box(seat,1.648f,2.29f,1.127f,.38f,.58f,0x8E945E);
                for(int edge=-1;edge<=1;edge+=2)
                {
                    float end=seat+edge*.554f;
                    sofa.Rod(new Vector3(end,1.59f,2.002f),new Vector3(end,1.59f,2.582f),.252f,0x9DA363);
                }
                Panel(sofa,seat,1.22f,1.999f,1.60f,.79f,0x636C45,0x909660);
                Panel(sofa,seat,1.718f,1.999f,1.155f,.243f,0x909660,0xA3A466);
            }
            sofa.Box(-2.86f,.408f,1.91f,4.12f,.209f,1.45f,0x505845);
            sofa.Bake(room,"Lounge.MossSofa");
            if (level < 2) return;

            var rug = new Furnishing();
            rug.Disc(.26f,.019f,-.54f,3.21f,.019f,1.73f,0xBE7758);
            rug.Disc(.26f,.032f,-.54f,3.06f,.020f,1.61f,0xF0C08C);
            rug.Disc(.26f,.045f,-.54f,2.86f,.012f,1.47f,0xE4A97C);
            rug.Bake(room,"Lounge.WovenRug");

            var tea = new Furnishing();
            for(int i=0;i<3;i++)
            {
                float x=Mathf.Cos(i*2*Mathf.PI/3), z=Mathf.Sin(i*2*Mathf.PI/3);
                tea.Rod(new Vector3(.05f+x*.43f,.043f,1.44f+z*.43f),
                        new Vector3(.05f+x*.30f,.84f,1.44f+z*.30f),.053f,Walnut);
            }
            tea.Rod(new Vector3(.05f,.815f,1.44f),new Vector3(.05f,.936f,1.44f),.585f,Oak);
            tea.Disc(.04f,.968f,1.45f,.298f,.043f,.267f,0xE6BD86);
            tea.Disc(.24f,1.17f,1.45f,.125f,.119f,.045f,Cream);
            tea.Disc(.24f,1.17f,1.412f,.067f,.063f,.027f,Walnut);
            tea.Rod(new Vector3(.04f,.991f,1.45f),new Vector3(.04f,1.324f,1.45f),.181f,Cream);
            tea.Disc(.04f,1.33f,1.45f,.155f,.011f,.155f,Ebony);
            tea.Bake(room,"Lounge.Teatable");
            if (level < 3) return;

            // Keep the tallest leaves between the ottoman and turntable users.
            Plant(room,"Lounge.Fig",.29f,2.49f);
            var records = new Furnishing();
            records.Box(1.82f,.653f,2.18f,1.99f,1.25f,1.01f,Walnut);
            for(int i=0;i<10;i++)
                records.Box(1.019f+.177f*i,.666f,1.657f,.118f,1.08f,.051f,Oak);
            records.Box(1.82f,1.33f,2.18f,2.11f,.14f,1.14f,Honey);
            // Leave a strip of plain wall behind the standing listener's stamina bar.
            const float shelf=3.02f;
            records.Box(1.68f,shelf,2.42f,2.33f,.121f,.68f,Oak);
            records.Box(1.68f,shelf-.097f,2.44f,1.96f,.061f,.39f,Cream);
            for(int i=0; i<3; ++i)
            {
                float x=.93f+i*.75f;
                records.Box(x,shelf+.42f,2.58f,.695f,.716f,.095f,i==1 ? 0x4C6870 : i==0 ? 0xC26849 : 0xA98260);
                records.Disc(x,shelf+.39f,2.52f,.24f,.24f,.028f,i==1 ? Mint : Cream);
            }
            records.Bake(room,"Lounge.VinylShelf");
        }

        static Vector3 ArchPoint(int i)
        {
            float angle=i*Mathf.PI/8;
            return new Vector3(-5.105f-.445f*Mathf.Cos(angle),2.97f+.62f*Mathf.Sin(angle),1.97f);
        }

        static void Seat(Transform room,string name,float x,bool back)
        {
            var f=new Furnishing();
            for(int side=-1;side<=1;side+=2)
            {
                float inset=x+side*.325f;
                for(int row=-1;row<=1;row+=2)
                    f.Rod(new Vector3(x+side*.42f,.012f,.88f+row*.31f),
                          new Vector3(inset,.67f,.88f+row*.225f),.053f,Walnut);
                if(back)
                    f.Rod(new Vector3(inset,.62f,.66f),new Vector3(x+.37f*side,1.39f,.535f),.045f,Walnut);
            }
            f.Rod(new Vector3(x,.573f,.88f),new Vector3(x,.682f,.88f),.448f,Walnut);
            f.Disc(x,.706f,.88f,.484f,.146f,.421f,back ? Honey : 0xD29B74);
            if(back)
            {
                f.Box(x,1.303f,.499f,.892f,.32f,.097f,Walnut);
                f.Box(x,1.426f,.445f,.849f,.03f,.032f,Oak);
            }
            f.Bake(room,name);
        }

        static void Panel(Furnishing f,float x,float y,float z,float width,float height,int low,int high)
        {
            var a=Furnishing.ColorOf(low);
            var b=Furnishing.ColorOf(high);
            float l=x-width*.5f, r=x+width*.5f, d=y-height*.5f, u=y+height*.5f;
            f.Quad(new Vector3(l,d,z),new Vector3(l,u,z),new Vector3(r,u,z),new Vector3(r,d,z),a,b,b,a);
        }

        static void Books(Furnishing f,float x,float y,int count)
        {
            for(int i=0;i<count;++i)
            {
                float h=.465f+(i*2%3)*.068f;
                f.Box(x+.146f*i+.068f,y+h*.5f,1.98f,.139f,h,.447f,i%3==0 ? 0x5E735E : i%3==1 ? Honey : 0xC88658);
            }
        }

        static void Plant(Transform room,string name,float x,float z)
        {
            var f=new Furnishing();
            f.Rod(new Vector3(x,0,z),new Vector3(x,.582f,z),.29f,0xD8AA7C);
            f.Rod(new Vector3(x,.56f,z),new Vector3(x,.674f,z),.31f,Cream);
            f.Disc(x,.672f,z,.282f,.033f,.282f,Ebony);
            f.Rod(new Vector3(x,.62f,z),new Vector3(x,2.42f,z),.045f,Walnut);
            for(int i=0;i<8;i++)
            {
                float y=1.19f+i*.17f;
                float dx=(i%2==0 ? -1 : 1)*(.45f-.005f*i*i);
                var tip=new Vector3(x+dx,y+.18f,z-(i%3)*.086f);
                f.Rod(new Vector3(x,y-.29f,z),tip,.027f,0x5D5D36);
                f.Disc(tip.x,tip.y,tip.z,.267f,.199f,.137f,i%3==0 ? 0x96A45D : i%3==1 ? 0x587747 : 0x416149);
            }
            f.Bake(room,name);
        }
    }
}
