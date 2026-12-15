using System;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Positions use the 898 x 1752 practice painting, measured from its top left.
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
        private RawImage background;
        private Vector3[] bones;
        private int frame;
        private float clock, idle, baseline, centerX, scale, facing, breath;
        private const float InkWidth = 898f, InkHeight = 1752f;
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
            if (clip?.points == null || skin?.uv?.Length != clip.points.Length * 2)
            {
                Debug.LogError($"Incompatible practice walk and skin for {id}.");
                return;
            }
            background = GetComponentInParent<RawImage>(true);
            bones = new Vector3[clip.frames[0].t.Length / 3];
        }

        internal void Begin(bool far, bool pair)
        {
            if (skin == null || background == null) return;
            baseline = pair ? (far ? 969 : 1310) : 1180;
            centerX = pair ? (far ? 493 : 426) : 449;
            scale = far ? .199f : .222f;
            idle = far ? 1.55f : 1.12f;
            clock = far ? TravelTime + idle + 1.3f : 0;
            gameObject.SetActive(true);
            Sample();
        }

        private float TravelTime => (clip.frames.Length - 1f) / clip.fps;

        private void Update()
        {
            clock = Mathf.Repeat(clock + Time.unscaledDeltaTime, 2 * (TravelTime + idle));
            Sample();
        }

        private void Sample()
        {
            // Turn only once the feet have closed. A short hold separates the two passes.
            float pass = TravelTime + idle;
            float phase = clock % pass;
            facing = clock < pass ? 1 : -1;
            frame = Mathf.Min(clip.frames.Length - 1, Mathf.RoundToInt(phase * clip.fps));
            breath = phase > TravelTime ? Mathf.Sin((phase - TravelTime) / idle * Mathf.PI) : 0;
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
            if (skin == null || !background) return;
            Rect rect = rectTransform.rect;
            Rect uv = background.uvRect;
            float sx = rect.width / (InkWidth * uv.width);
            float sy = rect.height / (InkHeight * uv.height);
            Pose pose = clip.frames[frame];
            float x = centerX + facing * (pose.x - clip.frames[^1].x * .5f) * scale;
            float cx = rect.xMin + (x - uv.x * InkWidth) * sx;
            float cy = rect.yMin + (InkHeight * (1 - uv.y) - baseline) * sy;
            sx *= scale;
            sy *= scale;
            Shadow(vh, cx, cy, sx * 355, sy * 56);

            for (int i = 0; i < bones.Length; i++)
            {
                int j = i * 3;
                bones[i] = new Vector3(pose.t[j], pose.t[j + 1], pose.t[j + 2]);
            }
            for (int i = 0; i < clip.points.Length; i++)
            {
                Point p = clip.points[i];
                Vector3 a = bones[p.a], b = bones[p.b];
                float angle = BlendAngle(a.z, b.z, p.w);
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
                float px = a.x + p.w * (b.x - a.x) + c * p.x - s * p.y;
                float py = a.y + p.w * (b.y - a.y) + s * p.x + c * p.y;
                // Ease the shoulders at rest without moving the feet.
                py += breath * Mathf.Clamp01((880 - py) / 360) * 6;
                byte shade = (byte)(p.shade * 255f);
                vh.AddVert(new Vector3(cx + facing * (px - pivotX) * sx, cy + (1525 - py) * sy, 0),
                    new Color32(shade, shade, shade, 255), new Vector2(skin.uv[2*i], skin.uv[2*i+1]));
            }
            int[] t = clip.triangles;
            for (int i = 0; i < t.Length; i += 3)
                vh.AddTriangle(4 + t[i], 4 + t[i+1], 4 + t[i+2]);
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
