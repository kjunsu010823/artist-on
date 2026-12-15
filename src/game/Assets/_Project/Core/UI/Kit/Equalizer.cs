using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>막대 여러 개를 메시 하나로 그린다. 재생 중일 때만 초당 20번 다시 그린다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class Equalizer : MaskableGraphic
    {
        public int Bars = 14;
        public float Gap = 4, Seed;
        public bool Playing;
        private float next;

        private void Update()
        {
            if (!Playing || Time.unscaledTime < next) return;
            next = Time.unscaledTime + .05f;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = GetPixelAdjustedRect();
            float w = (r.width - Gap * (Bars - 1)) / Bars;
            float t = Playing ? Time.unscaledTime * 3 : 0;
            for (int i = 0; i < Bars; i++)
            {
                float k = Playing ? .22f + .78f * Mathf.PerlinNoise(i * .9f + Seed * 7, t + Seed) : .08f;
                float x = r.xMin + i * (w + Gap), y = r.yMin + r.height * k;
                int v = mesh.currentVertCount;
                mesh.AddVert(new Vector3(x, r.yMin), color, default);
                mesh.AddVert(new Vector3(x, y), color, default);
                mesh.AddVert(new Vector3(x + w, y), color, default);
                mesh.AddVert(new Vector3(x + w, r.yMin), color, default);
                mesh.AddTriangle(v, v + 1, v + 2);
                mesh.AddTriangle(v, v + 2, v + 3);
            }
        }
    }
}
