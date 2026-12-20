using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // One vertex-colour draw per musician. Coordinates are those of the original
    // 1024 x 1536 drawings, viewed from the audience, with the origin at top left.
    internal sealed partial class PerformanceRig
    {
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly List<Vector3> points = new(2048);
        readonly List<Color32> colours = new(2048);
        readonly List<int> indices = new(4096);
        const int Sides = 16;
        static readonly Vector2[] Circle = UnitCircle();
        float z;
        static Vector2[] UnitCircle()
        {
            var dirs = new Vector2[Sides];
            for (int i = 0; i < Sides; i++)
            {
                float angle = 2 * Mathf.PI * i / Sides;
                dirs[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return dirs;
        }

        public PerformanceRig(Transform parent, Material ink, float scale)
        {
            mesh = new Mesh { name = "Performance rig" };
            mesh.MarkDynamic();
            renderer = AgencyWorld.Shape(parent, "Session", mesh, ink);
            renderer.transform.localScale = new Vector3(scale, scale, 1);
        }

        internal void Dispose() => Object.Destroy(mesh);

        void Begin(float foot)
        {
            renderer.enabled = true;
            points.Clear();
            colours.Clear();
            indices.Clear();
            bottom = foot;
            z = -.013f;
        }

        void Submit()
        {
            mesh.Clear();
            mesh.SetVertices(points);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0, false);
            mesh.bounds = new Bounds(new Vector3(0, 733, 0), new Vector3(1376, 1760, .6f));
        }

        float bottom;
        void Vertex(Vector2 p, int rgb)
        {
            points.Add(new Vector3(p.x - 512, bottom - p.y, z));
            colours.Add(new Color32((byte)(rgb>>16), (byte)(rgb>>8), (byte)rgb, 255));
        }

        void Face(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        // Later layers are nearer the orthographic camera. No sorting-order
        // dependency on other characters or furniture in front of the booth.
        void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int rgb)
        {
            int i = points.Count;
            z -= .00058f;
            Vertex(a, rgb); Vertex(b, rgb); Vertex(c, rgb); Vertex(d, rgb);
            if ((b.x-a.x)*(c.y-a.y) > (b.y-a.y)*(c.x-a.x))
            {
                Face(i, i+1, i+2);
                Face(i+2, i+3, i);
            }
            else
            {
                Face(i, i+2, i+1);
                Face(i+2, i, i+3);
            }
        }

        void Box(float x, float y, float width, float height, int rgb) =>
            Quad(new(x,y), new(x+width,y), new(x+width,y+height), new(x,y+height), rgb);

        void Bar(Vector2 a, Vector2 b, float width, int rgb)
        {
            Vector2 side = Vector2.Perpendicular(b-a).normalized * (width * .5f);
            Quad(a-side, b-side, b+side, a+side, rgb);
        }

        void Oval(Vector2 centre, float rx, float ry, int rgb)
        {
            z -= .00058f;
            int i = points.Count;
            for (int k = 0; k < Sides; k++)
            {
                Vertex(centre + new Vector2(Circle[k].x*rx, Circle[k].y*ry), rgb);
                if (k >= 2) Face(i, i+k-1, i+k);
            }
        }

        void Pill(Vector2 a, Vector2 b, float width, int rgb)
        {
            Bar(a,b,width,rgb);
            Oval(a,width/2,width/2,rgb);
            Oval(b,width/2,width/2,rgb);
        }
    }
}
