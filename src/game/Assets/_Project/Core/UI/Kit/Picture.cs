using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>모서리가 둥근 그림. 가득 채우고 위쪽을 남긴다. Mask를 쓰지 않아 추가 드로우콜이 없다.</summary>
    [RequireComponent(typeof(CanvasRenderer))] // Graphic을 직접 상속하면 자동으로 붙지 않는다
    public sealed class Picture : MaskableGraphic
    {
        public Texture Texture;
        public float Radius = 12, FocusY = .92f; // 1 = 그림의 맨 위
        public bool RoundTop = true, RoundBottom = true;
        public override Texture mainTexture => Texture != null ? Texture : s_WhiteTexture;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var r = GetPixelAdjustedRect();
            if (r.width <= 0 || r.height <= 0) return;
            float picture = Texture != null ? (float)Texture.width / Texture.height : 1, box = r.width / r.height;
            var uv = new Rect(0, 0, 1, 1);
            if (picture > box) { uv.width = box / picture; uv.x = (1 - uv.width) / 2; }
            else { uv.height = picture / box; uv.y = (1 - uv.height) * FocusY; }

            Vector2 Uv(Vector2 p) => new(uv.x + uv.width * (p.x - r.xMin) / r.width, uv.y + uv.height * (p.y - r.yMin) / r.height);
            mesh.AddVert(r.center, color, Uv(r.center));
            const int steps = 8;
            for (int corner = 0; corner < 4; corner++)
            {
                bool up = corner < 2, right = corner == 0 || corner == 3;
                float radius = (up ? RoundTop : RoundBottom) ? Mathf.Min(Radius, r.width / 2, r.height / 2) : 0;
                var c = new Vector2(right ? r.xMax - radius : r.xMin + radius, up ? r.yMax - radius : r.yMin + radius);
                for (int i = 0; i <= steps; i++)
                {
                    float a = (corner * 90 + 90f * i / steps) * Mathf.Deg2Rad;
                    var p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                    mesh.AddVert(p, color, Uv(p));
                }
            }
            int n = mesh.currentVertCount - 1;
            for (int i = 0; i < n; i++) mesh.AddTriangle(0, 1 + (i + 1) % n, 1 + i);
        }
    }
}
