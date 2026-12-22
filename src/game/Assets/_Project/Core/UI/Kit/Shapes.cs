using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>둥근 사각형을 코드로 만들어 둔다. 흰색 9-slice라 색은 Image.color로 정한다.</summary>
    public static class Shapes
    {
        private const int Scale = 2; // 1유닛 = 텍스처 2픽셀. 2340×1080에서 1유닛은 화면 1.66픽셀이다.
        private static readonly Dictionary<string, Sprite> cache = new();

        public static Sprite Fill(int radius) => Get("f" + radius, radius, (d, _, _) => Edge(d));
        public static Sprite Ring(int radius, float width) =>
            Get($"r{radius}:{width}", radius, (d, _, _) => Mathf.Min(Edge(d), Edge(-d - width)));

        /// <summary>점선 외곽선. Image.Type.Tiled로 쓴다.</summary>
        public static Sprite Dashed(int radius, float width) => Get($"d{radius}:{width}", radius, (d, x, y) =>
            Mathf.Min(Edge(d), Edge(-d - width)) * (Mathf.Repeat(x + y, 16) < 9 ? 1 : 0), 16);

        public static Sprite Shadow(int radius)
        {
            const int blur = 16;
            return Get("s" + radius, radius + blur, (d, _, _) =>
            {
                float t = Mathf.Clamp01(-(d + 2) / (blur * 1.6f));
                return t * t * (3 - 2 * t);
            });
        }

        /// <summary>색을 입히는 원. 큰 원을 9-slice로 만들면 텍스처가 커지므로 한 장을 늘려 쓴다.</summary>
        public static Sprite Circle => Round("circle", 256, r => (1, Soft(.99f - r)));

        // A solid five-point star allows fractional horizontal UI fills.
        public static Sprite RatingStar => Get("rating-star",32,(_,x,y)=>
        {
            const float step=Mathf.PI/5;
            var p=new Vector2(x-32,y-32);
            float angle=Mathf.Repeat(Mathf.Atan2(p.x,p.y),Mathf.PI*2);
            int sector=Mathf.FloorToInt(angle/step);
            float phase=angle-sector*step;
            float a=sector%2==0?30:14, b=sector%2==0?14:30;
            float edge=a*b*Mathf.Sin(step)/(b*Mathf.Sin(step-phase)+a*Mathf.Sin(phase));
            return Edge(p.magnitude-edge);
        },0);

        /// <summary>진행 원. 두께는 지름의 4%.</summary>
        public static Sprite Dial => Round("dial", 512, r => (1, Mathf.Min(Soft(.99f - r), Soft(r - .91f))));

        /// <summary>LP의 검은 면과 홈. 색을 입히지 않는다.</summary>
        public static Sprite Vinyl => Round("vinyl", 512, r =>
        {
            float light = Mathf.Max(Groove(r, .45f), Mathf.Max(Groove(r, .60f), Groove(r, .78f)));
            return (Mathf.Lerp(.045f, .12f, light), Soft(.99f - r));
        });

        private static float Soft(float distance) => Mathf.Clamp01(.5f + distance * 200);
        private static float Groove(float r, float at) => r < at ? Mathf.Clamp01(1 - (at - r) / .13f) : 0;

        private static Sprite Round(string key, int size, System.Func<float, (float light, float alpha)> pixel)
        {
            if (cache.TryGetValue(key, out var found) && found != null) return found;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x + .5f - size / 2f, y + .5f - size / 2f).magnitude / (size / 2f);
                    var (light, alpha) = pixel(r);
                    byte c = (byte)(light * 255);
                    pixels[y * size + x] = new Color32(c, c, (byte)Mathf.Min(255, light < 1 ? c * 1.3f : 255), (byte)(alpha * 255));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
                { name = "Shape " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one / 2, 100);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return cache[key] = sprite;
        }

        private static float Edge(float distance) => Mathf.Clamp01(.5f - distance * Scale);

        private static Sprite Get(string key, int radius, System.Func<float, float, float, float> alpha, int middle = 2)
        {
            if (cache.TryGetValue(key, out var found) && found != null) return found;
            int units = radius * 2 + middle, size = units * Scale;
            var pixels = new Color32[size * size];
            float half = units / 2f, inner = half - radius;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float px = (x + .5f) / Scale, py = (y + .5f) / Scale;
                    float qx = Mathf.Abs(px - half) - inner, qy = Mathf.Abs(py - half) - inner;
                    float d = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0) - radius;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(d, px, py)) * 255));
                }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "Shape " + key, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float b = radius * Scale;
            var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one / 2, 100 * Scale, 0,
                SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return cache[key] = sprite;
        }
    }
}
