using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    // Physical room coordinates. Contacts include raised floors, rugs and booth.
    internal sealed class WorldPerformer
    {
        static readonly Vector3[,] Seats =
        {
            { new(1.60f,.067f,.42f), new(-3.62f,.033f,.67f), new(-1.46f,.034f,.83f), new(4.12f,.034f,-2.12f) },
            { new(-1.54f,.063f,-.68f), new(1.42f,.063f,-.52f), new(-3.67f,.063f,-1.81f), new(3.65f,.063f,-1.81f) },
            { new(-1.25f,.028f,-.25f), new(-3.85f,.028f,-2.42f), new(.68f,.028f,-1.45f), new(2.78f,.028f,-1.45f) },
            { new(-3.343f,.196f,1.645f), new(1.656f,.065f,-.572f), new(-1.51f,.028f,-1.93f), new(4.87f,.028f,-2.41f) },
            { new(.68f,.057f,-.28f), new(-3.72f,.028f,-.35f), new(-1.52f,.057f,.21f), new(2.54f,.057f,-.08f) }
        };
        internal static Vector3 Seat(int room, int number) => Seats[room, number];

        static readonly string[] Cast = { "Haram", "Sage", "Plum", "Navy" };
        static readonly string[] Activities = { "calendar", "briefcase", "music", "mic", "headphones" };
        // Transparent gap underneath each pair of shoes, measured on 1024x1536 originals.
        static readonly float[] Feet = { 14f/1536, 29f/1536, 28f/1536, 18f/1536 };
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        const int Rows = 12;
        const float Height = 2.69f;
        readonly Transform root, tag;
        readonly Mesh body, disc, icon;
        readonly MeshRenderer artist, action;
        readonly MaterialPropertyBlock texture = new();
        readonly Vector3[] points = new Vector3[2 * (Rows + 1)];
        int identity = -1, room = -1;
        float offset;
        internal int ArtistId { get; private set; }
        internal int Room => room;
        internal Vector3 SeatPosition => root.localPosition;

        // Compare taps with the performer as projected into the rendered texture.
        // Small distant figures get a minimum target; neighbours resolve by distance.
        internal float TapDistance(Camera lens, Vector2 viewport, Vector2 frame)
        {
            if (!root.gameObject.activeSelf || !artist.enabled) return float.PositiveInfinity;
            Vector2 centre = lens.WorldToViewportPoint(root.position + Vector3.up * (Height * .5f));
            Vector2 delta = Vector2.Scale(viewport - centre, frame);
            float scale = frame.y / (2 * lens.orthographicSize);
            float radius = Mathf.Max(19, scale * .95f);
            float halfHeight = Mathf.Max(23, scale * 1.47f);
            bool onFigure = Mathf.Abs(delta.x) <= radius && Mathf.Abs(delta.y) <= halfHeight;
            Vector2 marker = lens.WorldToViewportPoint(tag.position);
            bool onBadge = tag.gameObject.activeSelf &&
                Vector2.Distance(Vector2.Scale(viewport - marker, frame), Vector2.zero) <= Mathf.Max(10, scale * .32f);
            return onFigure || onBadge ? delta.sqrMagnitude : float.PositiveInfinity;
        }

        public WorldPerformer(Transform scene, int index)
        {
            root = new GameObject("Performer " + (index + 1)).transform;
            root.SetParent(scene, false);
            root.gameObject.SetActive(false);
            var cut = Resources.Load<Material>(AgencyWorld.Art + "Artist");
            var matte = Resources.Load<Material>(AgencyWorld.Art + "Emblem");
            var shadow = Resources.Load<Mesh>(AgencyWorld.Art + "50-Shadow-Blend");
            AgencyWorld.Shape(root, "Foot contact", shadow, Resources.Load<Material>(AgencyWorld.Art + "50-Shadow-Blend"));
            body = Strip();
            artist = AgencyWorld.Shape(root, "Cartoon", body, cut);
            disc = Badge();
            tag = AgencyWorld.Shape(root, "Activity", disc, matte).transform;
            icon = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            action = AgencyWorld.Shape(tag, "Symbol", icon, cut);
            action.transform.localPosition = Vector3.back * .008f;
            action.transform.localScale = Vector3.one * .28f;
        }

        static Mesh Strip()
        {
            var mesh = new Mesh { name = "Standing artist" };
            mesh.MarkDynamic();
            var vertices = new Vector3[(Rows + 1) * 2];
            var uv = new Vector2[vertices.Length];
            var colors = new Color32[vertices.Length];
            var triangles = new int[Rows * 6];
            for (int i = 0; i <= Rows; i++)
            {
                int v = 2 * i, t = 6 * i;
                uv[v] = new Vector2(0, (float)i / Rows);
                uv[v+1] = new Vector2(1, (float)i / Rows);
                colors[v] = colors[v+1] = new Color32(255, 255, 255, 255);
                if (i == Rows) break;
                triangles[t] = v; triangles[t+1] = v+2; triangles[t+2] = v+1;
                triangles[t+3] = v+1; triangles[t+4] = v+2; triangles[t+5] = v+3;
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(new Vector3(0, 1.32f, 0), new Vector3(2.16f, 3, .06f));
            return mesh;
        }

        static Mesh Badge()
        {
            const int sides = 24;
            var v = new Vector3[sides * 2 + 1];
            var c = new Color32[v.Length];
            var ix = new int[sides * 9];
            c[0] = new Color32(35, 45, 59, 255);
            for (int i = 0; i < sides; ++i)
            {
                float a = -2f * Mathf.PI * i / sides;
                var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                int inner = 1 + i, next = 1 + (i + 1) % sides, t = i * 9;
                v[inner] = dir * .195f;
                v[inner+sides] = dir * .229f;
                c[inner] = c[0];
                c[inner+sides] = new Color32(246, 207, 148, 255);
                ix[t] = 0; ix[t+1] = inner; ix[t+2] = next;
                ix[t+3] = inner; ix[t+4] = inner+sides; ix[t+5] = next+sides;
                ix[t+6] = inner; ix[t+7] = next+sides; ix[t+8] = next;
            }
            return new Mesh { name = "Activity badge", vertices = v, colors32 = c, triangles = ix };
        }

        void TextureFor(MeshRenderer r, string resource)
        {
            var art = Resources.Load<Texture2D>(resource);
            if (!art)
            {
                var sprite = Resources.Load<Sprite>(resource);
                if (sprite) art = sprite.texture;
            }
            r.enabled = art != null;
            texture.SetTexture(MainTex, art);
            r.SetPropertyBlock(texture);
        }

        public void Assign(int id, string name, int place, Vector3 floor)
        {
            ArtistId = id;
            int key = name switch
            {
                "윤하람" or "하람" => 0, "세이지" => 1, "플럼" => 2, "네이비" => 3,
                _ => Mathf.Clamp(id, 0, Cast.Length - 1)
            };
            if (identity != key)
            {
                identity = key;
                offset = key * 1.71f;
                TextureFor(artist, "Cartoons/" + Cast[identity]);
            }
            if (room != place)
            {
                room = place;
                TextureFor(action, "Icons/ic_" + Activities[room]);
            }
            root.localPosition = floor;
            root.gameObject.SetActive(true);
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Pose(float time, Quaternion facing, bool idle)
        {
            if (!root.gameObject.activeSelf) return;
            root.localRotation = facing;
            bool performing = room == 2 || room == 3;
            float rhythm = time * (room == 4 ? 1.1f : performing ? 3.55f : 2.03f) + offset;
            float breath = Mathf.Sin(1.86f * time + offset);
            float sway = Mathf.Sin(rhythm) * (performing ? .042f : .018f);
            float lift = .012f * breath + (performing ? .014f * Mathf.Cos(rhythm * 2) : 0);
            for (int i = 0; i <= Rows; i++)
            {
                float y = (float)i / Rows;
                // Anchor the shoes, lean from the waist, move the face as one piece.
                float shoulder = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.12f, .62f, y));
                float x = shoulder * sway;
                float h = (y - Feet[identity]) * Height + shoulder * lift;
                points[i*2] = new Vector3(x - Height / 3f, h, 0);
                points[i*2+1] = new Vector3(x + Height / 3f, h, 0);
            }
            body.SetVertices(points, 0, points.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
            if (tag.gameObject.activeSelf == idle) tag.gameObject.SetActive(!idle);
            if (!idle) tag.localPosition = new Vector3(.44f, 2.81f + .045f * breath, -.065f);
        }

        internal void Dispose()
        {
            Object.Destroy(body);
            Object.Destroy(disc);
        }
    }
}
