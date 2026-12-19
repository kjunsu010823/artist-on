using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal static class OtherStudios
    {
        const int Walnut = 0x764638, Oak = 0xB36B44, Honey = 0xECA965;
        const int Bronze = 0xA56D43, Brass = 0xF9C672, Cream = 0xFFE3AD;
        const int Ink = 0x262032, Iron = 0x44374A, Ebony = 0x462B2C;
        const int Mint = 0x97EFE2, Peach = 0xFF9883;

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
            Table(room, "Office.WritingDesk", -2.38f, 3.38f, false);
            Seat(room,"Office.Chair",-2.42f,true);

            var laptop = new Furnishing();
            laptop.Box(-2.85f,1.22f,1.90f,1.16f,.075f,.73f,0x936A56);
            laptop.Box(-2.85f,1.26f,1.90f,1.15f,.02f,.71f,0xC2A895);
            laptop.Box(-2.85f,1.61f,2.22f,1.16f,.74f,.07f,Ink);
            laptop.Box(-2.85f,1.61f,2.18f,1.07f,.64f,.02f,0x585D82);
            laptop.Box(-2.85f,1.60f,2.16f,.52f,.47f,.03f,0xEFD7AE);
            laptop.Box(-2.85f,1.70f,2.14f,.34f,.04f,.02f,0xA97758);
            laptop.Box(-2.85f,1.28f,1.98f,.89f,.02f,.29f,Iron);
            laptop.Bake(room,"Office.ContractLaptop");

            var lamp = new Furnishing();
            lamp.Disc(-1.34f,1.24f,2f,.32f,.06f,.23f,Bronze);
            lamp.Disc(-1.34f,1.28f,2f,.21f,.04f,.16f,Brass);
            lamp.Rod(new Vector3(-1.34f,1.27f,2f),new Vector3(-1.34f,2f,2f),.047f,Bronze);
            lamp.Disc(-1.34f,2.04f,2f,.50f,.23f,.31f,0x246349);
            lamp.Disc(-1.34f,1.939f,2f,.49f,.055f,.317f,Brass);
            lamp.Disc(-1.34f,1.91f,2f,.45f,.084f,.29f,0xFFF4B3);
            lamp.Disc(-1.51f,2.15f,1.77f,.16f,.034f,.044f,0x8EB872);
            lamp.Bake(room,"Office.BankersLamp");

            if (level < 2) return;
            var board = new Furnishing();
            board.Box(-2.69f,2.99f,2.70f,2.56f,1.39f,.15f,Walnut);
            board.Box(-2.69f,2.99f,2.616f,2.39f,1.22f,.05f,0xB77A51);
            for (int i=0; i<3; ++i)
            {
                float x = -3.40f + .71f*i, y = i==1 ? 3.08f : 2.91f;
                board.Box(x,y,2.565f,.55f,i==2 ? .46f : .70f,.06f,i==1 ? 0xFFECB7 : 0xEFCCA4);
                board.Disc(x,y+.17f,2.52f,.062f,.062f,.035f,i==1 ? 0xB64A38 : 0x63453F);
            }
            board.Bake(room,"Office.Pinboard");
            var files = new Furnishing();
            Drawers(files,-4.56f,.80f);
            Books(files,-4.87f,1.18f,4);
            files.Bake(room,"Office.FileCabinet");

            if (level < 3) return;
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

            var award = new Furnishing();
            award.Box(.93f,2.84f,2.688f,1.83f,1.80f,.15f,Brass);
            award.Box(.93f,2.84f,2.61f,1.69f,1.66f,.05f,Ebony);
            award.Disc(.93f,2.86f,2.56f,.686f,.686f,.068f,0xF0A43C);
            award.Disc(.93f,2.86f,2.52f,.57f,.57f,.043f,Brass);
            award.Disc(.93f,2.86f,2.47f,.233f,.233f,.032f,Ebony);
            award.Disc(.93f,2.86f,2.44f,.05f,.05f,.02f,Cream);
            award.Bake(room,"Office.GoldRecord");
            Plant(room,"Office.Fig",2.53f,1.94f);
        }

        static void Workroom(Transform room, int level)
        {
            Table(room,"Workroom.Bench",.27f,5.88f,true);
            Seat(room,"Workroom.Stool",.27f,false);
            Monitor(room,"Workroom.Arrangement",level>=3 ? -.72f : .27f,1.93f,false);
            var keys = new Furnishing();
            keys.Box(.22f,1.235f,1.61f,1.97f,.11f,.44f,Iron);
            keys.Box(.22f,1.30f,1.59f,1.80f,.025f,.31f,0xC7C5BD);
            for (int i=0; i<10; ++i)
                if (i!=2 && i!=6 && i!=9) keys.Box(-.56f+i*.17f,1.33f,1.65f,.087f,.04f,.17f,Ink);
            keys.Bake(room,"Workroom.MidiKeys");

            if (level<2) return;
            Speakers(room,"Workroom.Speakers",.27f,2.36f,Mint);
            Mixer(room,"Workroom.Sampler",-1.41f,.95f,4,true);
            var phones = new Furnishing();
            phones.Box(-3.71f,2.36f,2.45f,.18f,.25f,.66f,Bronze);
            for (int i=0; i<8; ++i)
                phones.Rod(BandPoint(i),BandPoint(i+1),.058f,Ink);
            for (int side=-1; side<=1; side+=2)
            {
                float x=-3.71f+side*.37f;
                phones.Box(x,2.04f,2.13f,.087f,.34f,.13f,Brass);
                phones.Disc(x,1.77f,2.13f,.185f,.26f,.18f,Ink);
                phones.Disc(x,1.77f,1.997f,.11f,.17f,.076f,0x546976);
            }
            phones.Bake(room,"Workroom.Headphones");

            if (level<3) return;
            Monitor(room,"Workroom.Synthesis",1.26f,1.93f,false);
            var shelf = new Furnishing();
            shelf.Box(-3.60f,2.98f,2.36f,4.14f,.14f,.83f,Walnut);
            shelf.Box(-3.60f,2.89f,2.30f,3.70f,.05f,.49f,0xFFF3B5);
            shelf.Box(-4.15f,3.24f,2.37f,1.94f,.38f,.54f,Ink);
            shelf.Box(-2.47f,3.26f,2.37f,1.24f,.42f,.52f,0xD5A97D);
            for (int i=0; i<4; ++i)
                shelf.Disc(-2.92f+.30f*i,3.25f,2.09f,.095f,.095f,.063f,Iron);
            shelf.Box(-4.28f,3.24f,2.09f,1.23f,.082f,.04f,Mint);
            shelf.Disc(-3.39f,3.24f,2.08f,.083f,.083f,.046f,Peach);
            shelf.Bake(room,"Workroom.RackShelf");
            var store = new Furnishing();
            Drawers(store,-4.98f,1.50f);
            Drawers(store,-3.46f,1.50f);
            store.Bake(room,"Workroom.Storage");
        }

        static Vector3 BandPoint(int i)
        {
            float angle=i*Mathf.PI/8f;
            return new Vector3(-3.71f+.37f*Mathf.Cos(angle),2.14f+.37f*Mathf.Sin(angle),2.13f);
        }

        static void Recording(Transform room, int level)
        {
            // Keep the front of the booth open for the performer at (-3.343, .196, 1.645).
            var booth = new Furnishing();
            booth.Box(-3.34f,.098f,1.77f,4.12f,.196f,1.92f,Walnut);
            booth.Box(-3.34f,.143f,.807f,4.12f,.051f,.043f,Bronze);
            booth.Box(-3.34f,1.81f,2.68f,4.09f,3.34f,.17f,Ebony);
            Panel(booth,-3.34f,1.84f,2.58f,3.80f,3.02f,0x43334D,level>=3 ? 0xA06359 : 0x745578);
            foreach (float x in new[] {-5.32f,-1.36f})
            {
                booth.Box(x,1.81f,1.76f,.13f,3.35f,1.91f,Walnut);
                booth.Box(x,1.81f,.795f,.052f,3.35f,.031f,Brass);
                booth.Box(x,1.81f,2.41f,.21f,3.35f,.27f,Bronze);
            }
            booth.Box(-3.34f,3.45f,1.76f,4.10f,.15f,1.91f,Walnut);
            booth.Box(-3.34f,3.44f,.80f,4.10f,.05f,.046f,Brass);
            booth.Box(-3.34f,3.33f,2.43f,1.59f,.074f,.19f,Cream);
            GlassGleam(booth,-5.12f,2.55f,.20f);
            GlassGleam(booth,-4.79f,2.55f,.066f);
            GlassGleam(booth,-2.21f,2.55f,.17f);
            booth.Bake(room,"Recording.VocalBooth");

            var mic = new Furnishing();
            mic.Disc(-1.92f,.254f,1.50f,.31f,.058f,.28f,Ink);
            mic.Rod(new Vector3(-1.92f,.25f,1.50f),new Vector3(-1.92f,2.42f,1.50f),.043f,Iron);
            mic.Rod(new Vector3(-1.92f,2.31f,1.50f),new Vector3(-2.57f,2.57f,1.41f),.043f,Ink);
            mic.Rod(new Vector3(-2.57f,2.57f,1.41f),new Vector3(-2.57f,2.32f,1.41f),.084f,Bronze);
            mic.Disc(-2.57f,2.27f,1.41f,.121f,.19f,.12f,0xF4D4A3);
            mic.Rod(new Vector3(-2.57f,2.44f,1.41f),new Vector3(-2.80f,2.23f,1.30f),.022f,Iron);
            mic.Disc(-2.81f,2.18f,1.30f,.069f,.22f,.18f,Ink);
            mic.Bake(room,"Recording.CondenserMic");

            Table(room,"Recording.Desk",1.60f,4.95f,true);
            Monitor(room,"Recording.Takes",.94f,1.69f,true);
            if(level < 2) return;
            Speakers(room,"Recording.Speakers",1.60f,1.99f,Brass);
            if(level==2)
            {
                Mixer(room,"Recording.MiniMixer",2.46f,1.15f,5,false);
                return;
            }
            Mixer(room,"Recording.Console",1.60f,3.16f,12,false);
            var acoustic = new Furnishing();
            for(int i=0; i<3; ++i)
            {
                acoustic.Box(-5.98f+i*.19f,2.08f,2.56f,.114f,4.16f,.32f,Oak);
                acoustic.Box(-1.16f+i*.19f,2.08f,2.56f,.114f,4.16f,.32f,Oak);
            }
            acoustic.Bake(room,"Recording.Diffusers");
            var tally = new Furnishing();
            tally.Disc(-3.34f,3.82f,2.63f,.226f,.226f,.129f,Ink);
            tally.Disc(-3.34f,3.82f,2.49f,.173f,.173f,.102f,0xFC473A);
            tally.Disc(-3.38f,3.88f,2.397f,.057f,.041f,.026f,0xFFD4AA);
            tally.Bake(room,"Recording.Tally");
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
                sofa.Box(seat,.645f,1.73f,1.61f,.31f,1.13f,0x848858);
                sofa.Disc(seat,.778f,1.71f,.805f,.118f,.597f,0xA9A66B);
                sofa.Disc(seat,.682f,1.17f,.81f,.166f,.12f,0x90955C);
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

            Plant(room,"Lounge.Fig",-.41f,2.49f);
            var records = new Furnishing();
            records.Box(1.82f,.653f,2.18f,1.99f,1.25f,1.01f,Walnut);
            for(int i=0;i<10;i++)
                records.Box(1.019f+.177f*i,.666f,1.657f,.118f,1.08f,.051f,Oak);
            records.Box(1.82f,1.33f,2.18f,2.11f,.14f,1.14f,Honey);
            records.Box(1.68f,2.50f,2.42f,2.33f,.121f,.68f,Oak);
            records.Box(1.68f,2.403f,2.44f,1.96f,.061f,.39f,Cream);
            for(int i=0; i<3; ++i)
            {
                float x=.93f+i*.75f;
                records.Box(x,2.92f,2.58f,.695f,.716f,.095f,i==1 ? 0x4C6870 : i==0 ? 0xC26849 : 0xA98260);
                records.Disc(x,2.89f,2.52f,.24f,.24f,.028f,i==1 ? Mint : Cream);
            }
            records.Bake(room,"Lounge.VinylShelf");
            var deck = new Furnishing();
            deck.Box(1.82f,1.51f,2.12f,1.71f,.22f,.96f,Ink);
            deck.Disc(1.65f,1.636f,2.12f,.438f,.069f,.438f,Iron);
            deck.Disc(1.65f,1.686f,2.12f,.155f,.036f,.155f,Peach);
            deck.Rod(new Vector3(2.42f,1.65f,2.39f),new Vector3(1.94f,1.703f,1.99f),.032f,Brass);
            deck.Box(2.41f,1.526f,1.63f,.172f,.068f,.054f,Peach);
            deck.Bake(room,"Lounge.Turntable");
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

        static void Table(Transform room, string name, float x, float width, bool studio)
        {
            var f=new Furnishing();
            float z=studio ? 1.71f : 1.93f;
            for(int side=-1;side<=1;side+=2)
            {
                float leg=x+side*(width*.5f-.26f);
                for(int row=-1;row<=1;row+=2)
                {
                    float depth=z+row*.387f;
                    var foot=new Vector3(leg+.11f*side,.018f,depth);
                    f.Rod(foot,new Vector3(leg,1.06f,depth),.084f,Walnut);
                    f.Box(foot.x,.081f,foot.z,.167f,.153f,.167f,Bronze);
                }
            }
            f.Box(x,.99f,z,width-.37f,.19f,.91f,Ebony);
            f.Box(x,1.11f,z,width,.14f,1.08f,Oak);
            f.Box(x,1.147f,z-.541f,width,.037f,.032f,Honey);
            f.Bake(room,name);
        }

        static void Panel(Furnishing f,float x,float y,float z,float width,float height,int low,int high)
        {
            var a=Furnishing.ColorOf(low);
            var b=Furnishing.ColorOf(high);
            float l=x-width*.5f, r=x+width*.5f, d=y-height*.5f, u=y+height*.5f;
            f.Quad(new Vector3(l,d,z),new Vector3(l,u,z),new Vector3(r,u,z),new Vector3(r,d,z),a,b,b,a);
        }

        static void Monitor(Transform room,string name,float x,float width,bool recording)
        {
            var f=new Furnishing();
            f.Box(x,1.216f,2.01f,.72f,.072f,.36f,Iron);
            f.Box(x,1.405f,2.08f,.16f,.35f,.13f,Ink);
            f.Box(x,2.044f,2.03f,width,1.107f,.15f,Ink);
            Panel(f,x,2.045f,1.94f,width-.13f,.956f,recording ? 0x332D52 : 0x2E425E,
                  recording ? 0x8F536C : 0x589EA9);
            int accent=recording ? Peach : Mint;
            f.Box(x,2.415f,1.929f,width-.14f,.155f,.02f,recording ? 0x5C404F : 0x365361);
            f.Box(x-width*.5f+.29f,2.42f,1.918f,.294f,.055f,.015f,accent);
            for(int i=0; i<17; ++i)
            {
                float h=.06f+.44f*Mathf.Abs(Mathf.Sin(i*1.24f+x)*Mathf.Cos(i*.41f));
                f.Box(x+(i-8)*(width-.29f)/17,1.995f,1.923f,.049f,h,.023f,accent);
            }
            f.Bake(room,name);
        }

        static void Speakers(Transform room,string name,float center,float offset,int cone)
        {
            for(int side=-1;side<=1;side+=2)
            {
                var f=new Furnishing();
                float x=center+side*offset;
                f.Box(x,1.701f,1.918f,.705f,1.042f,.591f,Ink);
                f.Box(x,1.701f,1.61f,.632f,.966f,.043f,Iron);
                f.Disc(x,1.981f,1.575f,.113f,.113f,.057f,Ebony);
                f.Disc(x,1.556f,1.564f,.259f,.259f,.066f,Ink);
                f.Disc(x,1.556f,1.535f,.207f,.207f,.074f,cone);
                f.Disc(x,1.556f,1.477f,.092f,.092f,.05f,Ink);
                f.Bake(room,name+(side<0 ? ".Left" : ".Right"));
            }
        }

        static void Mixer(Transform room,string name,float x,float width,int channels,bool pads)
        {
            var f=new Furnishing();
            f.Box(x,1.271f,1.463f,width,.182f,.539f,Ink);
            f.Box(x,1.448f,1.64f,width,.174f,.204f,Iron);
            float pitch=(width-.08f)/channels;
            for(int i=0;i<channels;++i)
            {
                float lane=x+pitch*(i-(channels-1)*.5f);
                int tint=i%3==0 ? Peach : i%3==1 ? Brass : Mint;
                f.Box(lane,1.448f,1.521f,pitch*.69f,.111f,.048f,tint);
                if(pads)
                    f.Box(lane,1.32f,1.20f,pitch*.72f,.11f,.086f,tint);
                else
                {
                    f.Box(lane,1.38f,1.365f,.034f,.038f,.305f,Iron);
                    f.Box(lane,1.422f,1.242f+i%4*.064f,pitch*.59f,.068f,.082f,Cream);
                    f.Box(lane,1.277f,1.184f,pitch*.44f,.052f,.04f,tint);
                }
            }
            f.Bake(room,name);
        }

        static void Drawers(Furnishing f,float x,float w)
        {
            f.Box(x,.59f,2.02f,w,1.18f,1.02f,Walnut);
            for(int i=0;i<3;++i)
            {
                float y=.212f+i*.375f;
                f.Box(x,y,1.494f,w-.055f,.345f,.096f,Oak);
                f.Box(x,y+.022f,1.421f,.24f,.058f,.065f,Brass);
            }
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
