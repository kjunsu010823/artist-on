using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // A single unlit, non-interactive mesh for the unused half of the roof.
    // It shares the vertex-colour material with activity badges.
    internal sealed class WorldTrim
    {
        readonly List<Vector3> points = new();
        readonly List<Color32> colours = new();
        readonly List<int> indices = new();

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int hex)
        {
            int i = points.Count;
            var colour = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
            points.Add(a); points.Add(b); points.Add(c); points.Add(d);
            for (int j = 0; j < 4; j++) colours.Add(colour);
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        void Band(float x, float y, float z, float width, float h, int tint) =>
            Quad(new(x,y,z), new(x,y+h,z), new(x+width,y+h,z), new(x+width,y,z), tint);

        Mesh Build(string label)
        {
            var mesh = new Mesh {name = label};
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            mesh.UploadMeshData(true);
            return mesh;
        }

        public static Mesh ThirdFloorPlate()
        {
            // The elevator prefab has a baked 2F LED. Cover only the digit,
            // keeping the original plaque, lettering and indicator lights.
            var m = new WorldTrim();
            const int led = 0xFFFCE0;
            m.Band(-.608f,3.421f,-.413f,.389f,.533f,0x1E282F);
            for (int i = 0; i < 3; i++) m.Band(-.572f,3.451f+i*.199f,-.421f,.315f,.075f,led);
            m.Band(-.337f,3.45f,-.423f,.08f,.472f,led);
            return m.Build("3F LED");
        }

        public static Mesh Facade()
        {
            var m = new WorldTrim();
            m.Band(-6.25f,-.46f,-3.36f,12.5f,5.06f,0x202136);
            for (int i = 0; i < 5; i++)
            {
                float x = -5.83f + i * 2.4f;
                m.Band(x,.44f,-3.37f,2.06f,3.55f,0x101725);
                m.Band(x+.09f,.54f,-3.38f,1.88f,3.34f,0x2B2F48);
                m.Band(x,1.96f,-3.39f,2.06f,.18f,0x191B2F);
                m.Band(x-.05f,.29f,-3.40f,2.16f,.19f,0x48455D);
            }
            return m.Build("Facade");
        }

        public static Mesh Terrace()
        {
            var m = new WorldTrim();
            m.Quad(new(-6.25f,0,-3.38f), new(-6.25f,0,3.38f),
                new(6.25f,0,3.38f), new(6.25f,0,-3.38f), 0x565064);
            m.Band(-6.25f,-.46f,-3.38f,12.5f,.46f,0x242033);
            m.Band(-6.25f,-.16f,-3.39f,12.5f,.12f,0x635066);
            // A continuous rail sits behind the plants and the strings of lights.
            for (int i = 0; i <= 24; i++) m.Band(-6.21f+i*.512f, 0, 2.85f, .085f, 1.12f, 0x1B192E);
            m.Band(-6.25f,1.09f,2.85f,12.5f,.09f,0x151832);
            for (int i = 0; i <= 2; i++)
            {
                float x = -5.83f+i*5.68f;
                m.Band(x, 0, 1.8f, .09f, 2.71f, 0x262038);
                if (i == 2) break;
                for (int j = 0; j < 12; j++)
                {
                    float x1 = x + j * 5.68f / 12, x2 = x + (j+1) * 5.68f / 12;
                    float y1 = 1.96f + .017f*(j-6)*(j-6), y2 = 1.96f + .017f*(j-5)*(j-5);
                    m.Quad(new(x1,y1,1.79f),new(x1,y1+.04f,1.79f),
                        new(x2,y2+.04f,1.79f),new(x2,y2,1.79f),0x292238);
                    if (j % 2 == 0) continue;
                    m.Band(x1-.03f,y1-.13f,1.77f,.07f,.13f,0x201A32);
                    m.Band(x1-.07f,y1-.28f,1.75f,.16f,.17f,0xFDA852);
                    m.Band(x1-.04f,y1-.24f,1.73f,.10f,.11f,0xFFF1B2);
                }
            }
            // Slatted bench
            for (int i = 0; i < 2; i++) m.Band(-1.38f+i*2.25f,0,-.1f,.14f,1.23f,0x211F35);
            for (int i = 0; i < 3; i++)
            {
                m.Band(-1.73f,.69f+i*.2f,-.16f,3.1f,.162f,0x764248);
                m.Band(-1.73f,.81f+i*.2f,-.19f,3.1f,.045f,0xEB9F6D);
            }
            m.Band(-1.8f,.45f,-.36f,3.24f,.13f,0xA55B49);
            for (int i = 0; i < 2; i++)
            {
                float x = -5.62f+i*8.13f;
                for (int j = 0; j < 24; j++)
                {
                    float px = x + j * .115f, top = .72f + .35f * Mathf.Sin(j*3.71f+i);
                    m.Band(px,.28f,.14f-j*.012f,.19f,top,0x173439);
                    m.Band(px,.23f+top,.13f-j*.012f,.19f,.11f,j%2==0?0x427A5C:0x759768);
                }
                m.Band(x-.08f,0,-.2f,3f,.52f,0x3B3443);
                m.Band(x-.11f,.45f,-.23f,3.06f,.11f,0xA75C53);
            }
            return m.Build("Rooftop terrace");
        }
    }
}
