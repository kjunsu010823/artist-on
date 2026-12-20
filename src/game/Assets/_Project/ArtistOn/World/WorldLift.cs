using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    internal sealed partial class WorldTrim
    {
        // Same 4.8 x 6.76 bay and 5.06 storey pitch as the wings. The slab,
        // recessed doors and fittings form a single static draw per landing.
        public static Mesh LiftLanding(int floor)
        {
            var m = new WorldTrim();
            m.Lobby();
            m.Door(-1.064f, -.36f);
            m.Door(.024f, .36f);
            m.FloorSign(floor);
            m.CallStation(floor);
            return m.Build("Lift landing " + floor + "F");
        }

        // Bake warm light and cool reflected metal into vertex colours instead
        // of adding lights, reflection probes or an extra texture to the diorama.
        void Shade(float x, float y, float z, float w, float h, int low, int high, bool across = false)
        {
            Band(x, y, z, w, h, low);
            var end = new Color32((byte)(high >> 16), (byte)(high >> 8), (byte)high, 255);
            colours[colours.Count - 2] = end;
            colours[colours.Count - (across ? 1 : 3)] = end;
        }

        void Slab(float y, float depth, int top, int edge)
        {
            const float l = -2.4f, r = 2.4f, front = -3.38f;
            Quad(new(l,y,front), new(l,y,-front), new(r,y,-front), new(r,y,front), top);
            Shade(l,y-depth,front,4.8f,depth,0x161522,edge);
            Band(l,y-.07f,front-.01f,4.8f,.05f,0x695052);
        }

        void Lobby()
        {
            Slab(0,.46f,0x584646,0x322633);
            Slab(4.60f,.36f,0x3D3443,0x342735);
            // The sill is proud of the tiled landing. Close the recess with
            // narrow returns so there is no daylight below the doors.
            Quad(new(-1.27f,.05f,-.84f),new(-1.27f,.05f,.16f),
                new(1.27f,.05f,.16f),new(1.27f,.05f,-.84f),0xA88765);
            Band(-1.27f,0,-.84f,2.54f,.05f,0x362D32);
            for (int i = 0; i < 2; i++)
            {
                float z = -.40f - i*.26f;
                Quad(new(-1.11f,.056f,z),new(-1.11f,.056f,z+.12f),
                    new(1.11f,.056f,z+.12f),new(1.11f,.056f,z),0x36333A);
            }
            for (int i = 1; i < 4; i++)
            {
                float x = -2.4f + 1.2f*i;
                Quad(new(x,.006f,-3.38f),new(x,.006f,-.84f),
                    new(x+.035f,.006f,-.84f),new(x+.035f,.006f,-3.38f),0x3C343D);
            }
            Band(-2.4f,0,.16f,4.8f,4.45f,0x201D25);
            Shade(-2.30f,1.07f,.06f,4.6f,2.08f,0x996951,0xC9986B);
            Shade(-2.30f,3.15f,.06f,4.6f,1.15f,0xC9986B,0x573B3E);
            Band(-1.16f,.02f,.0f,2.32f,3.23f,0x191923);
            // Dark skirting, glazed brown tiles, fluted jambs and wall sconces.
            for (int side = -1; side <= 1; side += 2)
            {
                float edge = side < 0 ? -2.4f : 2.22f;
                float wall = side < 0 ? -2.29f : 1.18f;
                float jamb = side < 0 ? -1.28f : 1.08f;
                float light = side*1.78f;
                Band(edge,0,-.34f,.18f,4.40f,0x34252B);
                Band(edge+.048f,.13f,-.36f,.065f,4.10f,0x68403C);
                Band(wall,0,-.07f,1.11f,1.14f,0x362731);
                for (int u = 0; u < 3; u++)
                for (int v = 0; v < 3; v++)
                    Shade(wall+.37f*u,.19f+.30f*v,-.10f,.351f,.281f,0x604140,0x805246);
                Band(wall,1.09f,-.13f,1.11f,.11f,0x42282D);
                Band(wall,1.18f,-.14f,1.11f,.032f,0xC1895D);

                Band(jamb-.048f,.02f,-.38f,.296f,3.27f,0x372730);
                Shade(jamb,.05f,-.42f,.2f,3.18f,0x624439,0xC18B5C,true);
                Band(jamb+.032f,.07f,-.43f,.035f,3.12f,0xEDC384);
                Band(jamb+.12f,.07f,-.43f,.027f,3.12f,0x6B4130);
                Band(light-.27f,2.99f,-.12f,.54f,.34f,0x593A31);
                Shade(light-.225f,3.05f,-.20f,.45f,.22f,0xFAB463,0xFFEFBB);
                Band(light-.285f,3.25f,-.23f,.57f,.075f,0x815336);
                Band(light-.235f,3.03f,-.23f,.47f,.046f,0xBD854E);
            }
            Shade(-1.32f,3.14f,-.46f,2.64f,.16f,0x664537,0xC39161);
            Band(-1.32f,3.265f,-.48f,2.64f,.035f,0xEDC388);
            // Enamel service card with a faded red heading, opposite the buttons.
            Band(-2.056f,1.88f,-.15f,.54f,.68f,0x5A3934);
            Band(-2.012f,1.923f,-.17f,.452f,.592f,0xEDCD99);
            Band(-2.012f,2.397f,-.19f,.452f,.118f,0xAC4330);
            for (int i=0; i<3; i++) Band(-1.953f,2.29f-.082f*i,-.19f,.33f,.031f,0x956D55);
        }

        void Door(float x, float window)
        {
            // Double centre-opening steel leaves. Slightly offset specular
            // streaks keep the join legible when the entire building is visible.
            Shade(x,.052f,-.14f,.37f,3.09f,0x615B5B,0xB4A18C,true);
            Shade(x+.37f,.052f,-.14f,.67f,3.09f,0xB4A18C,0x605758,true);
            Band(x,.052f,-.15f,.033f,3.09f,0xCEB793);
            Band(x+.47f,.052f,-.15f,.04f,3.09f,0xBBA891);
            Band(x+.98f,.052f,-.15f,.06f,3.09f,0x554B4C);
            Shade(x,.052f,-.17f,1.04f,.27f,0x38323C,0x5A5557);
            Band(x,.303f,-.18f,1.04f,.027f,0xAD8D68);
            Shade(x,3.032f,-.17f,1.04f,.104f,0x645552,0x312633);

            // Narrow wired-glass inspection window with a recessed bronze gasket.
            Band(window-.185f,1.58f,-.19f,.37f,1.03f,0x46302D);
            Shade(window-.148f,1.621f,-.205f,.296f,.948f,0xC79A66,0x80573C);
            Shade(window-.113f,1.66f,-.22f,.226f,.864f,0x47404A,0x171D2A);
            for (int i=0; i<4; i++) Band(window-.111f,1.778f+i*.207f,-.231f,.222f,.022f,0x62565A);
            Band(window-.078f,1.70f,-.24f,.035f,.78f,0xA2927E);
        }

        void FloorSign(int floor)
        {
            // Amber numerals behind smoked glass, integrated into each mesh.
            Shade(-.76f,3.35f,-.18f,1.52f,.65f,0x6E4832,0xD2A26A);
            Band(-.715f,3.398f,-.21f,1.43f,.555f,0x291E26);
            const int led = 0xFFD17A;
            if (floor == 1)
            {
                Band(-.266f,3.457f,-.24f,.085f,.435f,led);
                Band(-.36f,3.795f,-.24f,.111f,.068f,led);
                Band(-.36f,3.457f,-.24f,.27f,.067f,led);
            }
            else
            {
                for(int i=0;i<3;i++)
                    if(floor!=4 || i==1)Band(-.416f,3.457f+i*.184f,-.24f,.325f,.068f,led);
                if(floor<=4)Band(-.168f,3.67f,-.24f,.077f,.21f,led);
                if(floor>=4)Band(-.416f,3.67f,-.24f,.077f,.21f,led);
                if(floor!=2)Band(-.168f,3.47f,-.24f,.077f,.21f,led);
                if(floor==2 || floor==6)Band(-.416f,3.47f,-.24f,.077f,.21f,led);
            }
            Band(.066f,3.457f,-.24f,.076f,.436f,led);
            Band(.066f,3.825f,-.24f,.31f,.068f,led);
            Band(.066f,3.641f,-.24f,.245f,.068f,led);
        }

        void CallStation(int floor)
        {
            int buttons = floor == 2 ? 2 : 1;
            float h = .38f + buttons*.322f, y = 1.715f-h/2;
            Band(1.537f,y,-.17f,.476f,h,0x3A2C2C);
            Shade(1.563f,y+.028f,-.20f,.424f,h-.056f,0x916242,0xDDB477,true);
            Band(1.60f,y+.088f,-.22f,.35f,h-.176f,0x372B2B);
            for (int i = 0; i < buttons; i++)
            {
                float cy = y+.35f+i*.322f;
                const float cx = 1.775f;
                Band(cx-.119f,cy-.119f,-.25f,.238f,.238f,0xFBD28B);
                float sign = floor == 1 || i == 1 ? 1 : -1;
                float tip = cy+sign*.078f, bottom = cy-sign*.047f;
                Quad(new(cx-sign*.084f,bottom,-.27f),new(cx-sign*.01f,tip,-.27f),
                    new(cx+sign*.01f,tip,-.27f),new(cx+sign*.084f,bottom,-.27f),0x432728);
            }
        }
    }
}
