using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Each artist uses a matching clip, skin and horizontal pivot on the A01 skeleton.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class PracticeWalkerGraphic : MaskableGraphic
    {
        [Serializable] internal struct Point
        {
            public float x, y, w, shade;
            public int a, b;
        }

        [Serializable] internal sealed class Pose
        {
            public float x;
            public float[] t; // Per bone: pivot X, pivot Y and angle in radians.
        }

        [Serializable] internal sealed class Clip
        {
            public int fps;
            public Point[] points;
            public int[] triangles;
            public Pose[] frames;
        }

        [Serializable] private sealed class Skin
        {
            public float[] uv, shadow;
        }

        private Clip clip;
        private float pivotX;
        private Texture2D atlas;
        private Skin skin;
        private const float RestSeconds = 1.2f;
        private const float Floor = 58, BodyFraction = .72f;
        private int lane;
        private int frame;
        private float facing, breath;

        // Most vertices share joint weights. Compute each rotation once per frame.
        private struct Blend
        {
            public int a, b;
            public float w, x, y, cos, sin;
        }

        private int[] joint;
        private Blend[] blends;
        public override Texture mainTexture => atlas;

        internal void Initialize(string id)
        {
            raycastTarget = false;
            // C adds jacket and hair vertices, so its UVs cannot be shared with A.
            var (motionName, skinName, pivot) = id switch
            {
                "Haram" => ("WalkC", "HaramSkinC", 476f),
                "Plum" => ("WalkA", "PlumSkin", 512f),
                _ => throw new ArgumentOutOfRangeException(nameof(id))
            };
            pivotX = pivot;
            atlas = Resources.Load<Texture2D>("PracticeWalk/" + id);
            var motion = Resources.Load<TextAsset>("PracticeWalk/" + motionName);
            var mapping = Resources.Load<TextAsset>("PracticeWalk/" + skinName);
            if (!atlas || !motion || !mapping) return;

            clip = JsonUtility.FromJson<Clip>(motion.text);
            skin = JsonUtility.FromJson<Skin>(mapping.text);
            if (clip?.points == null || clip.frames == null || clip.frames.Length < 2 || clip.fps <= 0 ||
                skin?.uv?.Length != clip.points.Length * 2 || skin.shadow?.Length != 4)
            {
                Debug.LogError($"Incompatible practice walk and skin for {id}.");
                return;
            }
            var groups = new Dictionary<(int, int, float), int>();
            joint = new int[clip.points.Length];
            for (int i = 0; i < joint.Length; i++)
            {
                Point p = clip.points[i];
                var key = (p.a, p.b, p.w);
                if (!groups.TryGetValue(key, out int index))
                    groups.Add(key, index = groups.Count);
                joint[i] = index;
            }
            blends = new Blend[groups.Count];
            foreach (var entry in groups)
            {
                var (a, b, w) = entry.Key;
                blends[entry.Value] = new Blend { a = a * 3, b = b * 3, w = w };
            }
        }

        internal void Begin(int position)
        {
            if (blends == null) return;
            if (gameObject.activeSelf && lane == position) return;
            lane = position;
            gameObject.SetActive(true);
            Update();
            SetVerticesDirty();
        }

        // The room detail lays out by the soles of the shoes, without a building sign.
        internal void FitRoom(float left, float feet, float width, float height)
        {
            float body = height / BodyFraction;
            HubWidgets.Place(rectTransform, left, feet - body, width, body + Floor);
        }

        private void Update()
        {
            // Both 232-frame clips share a clock so two artists never cross or restart on a HUD poll.
            float travel = (clip.frames.Length - 1f) / clip.fps;
            float pass = travel + RestSeconds;
            float time = (float)((Time.unscaledTimeAsDouble + (lane > 0 ? .20 : 0)) % (2 * pass));
            float phase = time % pass;
            float direction = time < pass ? 1 : -1;
            int next = Mathf.Min(clip.frames.Length - 1, Mathf.RoundToInt(phase * clip.fps));
            if (next == frame && facing == direction && phase < travel) return;
            frame = next;
            facing = direction;
            breath = phase > travel ? Mathf.Sin((phase - travel) / RestSeconds * Mathf.PI) : 0;
            SetVerticesDirty();
        }

        private static float BlendAngle(float a, float b, float w)
        {
            float d = b - a;
            if (d > Mathf.PI) d -= 2 * Mathf.PI;
            else if (d < -Mathf.PI) d += 2 * Mathf.PI;
            return a + w * d;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (blends == null) return;
            Rect rect = rectTransform.rect;
            // Reserve the 48-unit room sign plus a shadow margin under the shoes.
            if (rect.height <= Floor || rect.width <= 0) return;
            Pose pose = clip.frames[frame];
            // 3000 covers the full stride and both 355-unit shadow radii. The two lanes
            // keep a 30% center gap while sharing the remaining 70% for parallel travel.
            float scale = Mathf.Min((rect.height - Floor) * BodyFraction / 1525,
                rect.width * (lane == 0 ? 1 : .70f) / 3000);
            float cx = rect.center.x + lane * rect.width * .15f + facing * (pose.x - clip.frames[^1].x * .5f) * scale;
            float cy = rect.yMin + Floor;
            Shadow(vh, cx, cy, scale * 355, scale * 56);

            float[] t = pose.t;
            for (int i = 0; i < blends.Length; i++)
            {
                ref Blend b = ref blends[i];
                float angle = BlendAngle(t[b.a + 2], t[b.b + 2], b.w);
                b.x = Mathf.LerpUnclamped(t[b.a], t[b.b], b.w);
                b.y = Mathf.LerpUnclamped(t[b.a + 1], t[b.b + 1], b.w);
                b.cos = Mathf.Cos(angle);
                b.sin = Mathf.Sin(angle);
            }
            for (int i = 0; i < clip.points.Length; i++)
            {
                Point p = clip.points[i];
                Blend b = blends[joint[i]];
                float px = b.x + b.cos * p.x - b.sin * p.y;
                float py = b.y + b.sin * p.x + b.cos * p.y;
                // Ease the shoulders at rest without moving the feet.
                py += breath * Mathf.Clamp01((880 - py) / 360) * 6;
                byte shade = (byte)(p.shade * 255f);
                vh.AddVert(new Vector3(cx + facing * (px - pivotX) * scale, cy + (1525 - py) * scale, 0),
                    new Color32(shade, shade, shade, 255), new Vector2(skin.uv[2*i], skin.uv[2*i+1]));
            }
            int[] triangles = clip.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
                vh.AddTriangle(4 + triangles[i], 4 + triangles[i+1], 4 + triangles[i+2]);
        }

        private void Shadow(VertexHelper vh, float x, float y, float w, float h)
        {
            float[] uv = skin.shadow;
            var tint = new Color32(50, 24, 24, 205);
            vh.AddVert(new Vector3(x-w, y-h), tint, new Vector2(uv[0], uv[1]));
            vh.AddVert(new Vector3(x-w, y+h), tint, new Vector2(uv[0], uv[3]));
            vh.AddVert(new Vector3(x+w, y+h), tint, new Vector2(uv[2], uv[3]));
            vh.AddVert(new Vector3(x+w, y-h), tint, new Vector2(uv[2], uv[1]));
            vh.AddTriangle(0,1,2);
            vh.AddTriangle(2,3,0);
        }
    }
}
