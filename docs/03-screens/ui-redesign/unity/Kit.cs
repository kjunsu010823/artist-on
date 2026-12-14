using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    /// <summary>색, 글자 크기, 간격. 화면 코드에는 숫자 색을 쓰지 않는다.</summary>
    public static class Theme
    {
        public static readonly Color Bg = Hex(0x0F1117), Surface = Hex(0x1A1D27, .94f), Raised = Hex(0x242836),
            Line = Hex(0x2A2E3D), LineStrong = Hex(0x4A5068), Track = Hex(0x0B0D12),
            Ink = Hex(0xF2F0EA), Muted = Hex(0xA9ADBD), Disabled = Hex(0x8A8FA3),
            Amber = Hex(0xF5B544), AmberInk = Hex(0x1A1406), AmberTop = Hex(0xFFCB6B), AmberBottom = Hex(0xF0A92E), AmberDeep = Hex(0xA8701A),
            Teal = Hex(0x4FD1C5), TealInk = Hex(0x0B2522), Coral = Hex(0xFF9B8F), Alert = Hex(0xE5484D),
            Ballad = Hex(0xE8A0B4), Rnb = Hex(0x9DB0FF);

        public const int Caption = 20, Body = 24, Title = 26, Heading = 32;
        public const float Gap = 12, Pad = 20, Hud = 84, ButtonHeight = 72, MinTouch = 82, MinTouchWidth = 76; // 48dp, 45dp (450dpi)

        private static Font regular, bold, display;
        public static Font Regular => regular != null ? regular : regular = Resources.Load<Font>("Fonts/Regular");
        public static Font Bold => bold != null ? bold : bold = Resources.Load<Font>("Fonts/Bold");
        /// <summary>고정 문구와 숫자에만 쓴다. 한글 2,581자뿐이고 가운뎃점이 없다.</summary>
        public static Font Display => display != null ? display : display = Resources.Load<Font>("Fonts/Display");

        public static Color Hex(int rgb, float a = 1) =>
            new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    }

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

    /// <summary>위에서 아래로 색을 바꾼다. 텍스처가 필요 없다.</summary>
    public sealed class VerticalGradient : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;

        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var rect = graphic.rectTransform.rect;
            UIVertex v = default;
            for (int i = 0; i < mesh.currentVertCount; i++)
            {
                mesh.PopulateUIVertex(ref v, i);
                v.color = (Color)v.color * Color.Lerp(Bottom, Top, Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y));
                mesh.SetUIVertex(v, i);
            }
        }
    }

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

    /// <summary>누르면 면이 4유닛 내려간다.</summary>
    public sealed class Press : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public RectTransform Face;
        public float Depth = 5;

        public void OnPointerDown(PointerEventData e) { if (GetComponent<Button>().interactable) Move(-4); }
        public void OnPointerUp(PointerEventData e) => Move(0);
        public void OnPointerExit(PointerEventData e) => Move(0);

        private void Move(float y)
        {
            Face.offsetMin = new Vector2(0, Depth + y);
            Face.offsetMax = new Vector2(0, y);
        }
    }

    public enum ButtonKind { Primary, Secondary, Sound, Blocked, Quiet }

    /// <summary>부품 공장. 만들기만 하고 배치는 부른 쪽이 한다.</summary>
    public static class Ui
    {
        public static RectTransform Node(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
            node.transform.SetParent(parent, false);
            return (RectTransform)node.transform;
        }

        public static RectTransform Fill(RectTransform node, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            node.anchorMin = Vector2.zero;
            node.anchorMax = Vector2.one;
            node.offsetMin = new Vector2(left, bottom);
            node.offsetMax = new Vector2(-right, -top);
            return node;
        }

        public static RectTransform Place(RectTransform node, float x, float y, float w, float h)
        {
            node.anchorMin = node.anchorMax = node.pivot = new Vector2(0, 1);
            node.anchoredPosition = new Vector2(x, -y);
            node.sizeDelta = new Vector2(Mathf.Max(0, w), Mathf.Max(0, h));
            return node;
        }

        public static Image Shape(Transform parent, string name, Sprite sprite, Color color, Image.Type type = Image.Type.Sliced)
        {
            var image = Node(parent, name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = type;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>면 + 외곽선. 고른 카드는 앰버 외곽선.</summary>
        public static RectTransform Card(Transform parent, string name, bool selected = false, int radius = 18)
        {
            var root = Node(parent, name);
            Fill(Shape(root, "Shadow", Shapes.Shadow(radius), new Color(0, 0, 0, .45f)).rectTransform, -12, -8, -12, -18);
            Fill(Shape(root, "Face", Shapes.Fill(radius), Theme.Surface).rectTransform);
            Fill(Shape(root, "Line", Shapes.Ring(radius, selected ? 2.5f : 1.5f), selected ? Theme.Amber : Theme.Line).rectTransform);
            return root;
        }

        public static Text Label(Transform parent, string copy, int size, Color color, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft, Font font = null)
        {
            var text = Node(parent, "Label").gameObject.AddComponent<Text>();
            text.font = font != null ? font : bold ? Theme.Bold : Theme.Regular;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.text = copy;
            text.raycastTarget = text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        public static Image Icon(Transform parent, string name, float size, Color color)
        {
            var image = Shape(parent, "Icon " + name, Resources.Load<Sprite>("Icons/ic_" + name), color, Image.Type.Simple);
            image.rectTransform.sizeDelta = new Vector2(size, size);
            return image;
        }

        public static Image Bar(Transform parent, float value, Color color, int height = 12)
        {
            var track = Shape(parent, "Bar", Shapes.Fill(height / 2), Theme.Track);
            var fill = Shape(track.transform, "Value", Shapes.Fill(height / 2), color);
            Fill(fill.rectTransform);
            fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(value, .02f, 1), 1);
            return track;
        }

        /// <summary>글자를 먼저, 값을 뒤에 둔다. SetCaption과 자동 테스트가 첫 Text를 읽는다.</summary>
        public static Button Button(Transform parent, string name, ButtonKind kind, string caption, string icon = null,
            string value = null, UnityAction click = null, float width = 0, float height = Theme.ButtonHeight)
        {
            bool primary = kind == ButtonKind.Primary;
            var root = Node(parent, name);
            var hit = root.gameObject.AddComponent<Image>();
            hit.sprite = Shapes.Fill(14);
            hit.type = Image.Type.Sliced;
            hit.color = primary ? Theme.AmberDeep : Color.clear;
            float extra = Mathf.Max(0, Theme.MinTouch - height) / 2;
            float wide = width > 0 ? Mathf.Max(0, Theme.MinTouchWidth - width) / 2 : 0;
            hit.raycastPadding = new Vector4(-wide, -extra, -wide, -extra);
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.interactable = kind != ButtonKind.Blocked;
            if (click != null) button.onClick.AddListener(click);

            float depth = primary ? 5 : 0;
            var face = Fill(Node(root, "Face"), 0, 0, 0, depth);
            var press = root.gameObject.AddComponent<Press>();
            press.Face = face;
            press.Depth = depth;
            Color ink = kind switch
            {
                ButtonKind.Primary => Theme.AmberInk, ButtonKind.Sound => Theme.Teal, ButtonKind.Blocked => Theme.Disabled,
                ButtonKind.Quiet => Theme.Muted, _ => Theme.Ink
            };
            if (primary)
            {
                var surface = Shape(face, "Surface", Shapes.Fill(14), Color.white);
                Fill(surface.rectTransform);
                var gradient = surface.gameObject.AddComponent<VerticalGradient>();
                gradient.Top = Theme.AmberTop;
                gradient.Bottom = Theme.AmberBottom;
            }
            else if (kind != ButtonKind.Quiet)
            {
                Color fill = kind == ButtonKind.Sound ? new Color(.31f, .82f, .77f, .12f) : kind == ButtonKind.Blocked
                    ? new Color(.1f, .11f, .15f, .6f) : Theme.Raised;
                Fill(Shape(face, "Surface", Shapes.Fill(14), fill).rectTransform);
                bool dashed = kind == ButtonKind.Blocked;
                Fill(Shape(face, "Line", dashed ? Shapes.Dashed(14, 2) : Shapes.Ring(14, 2), kind == ButtonKind.Sound ? Theme.Teal : Theme.LineStrong,
                    dashed ? Image.Type.Tiled : Image.Type.Sliced).rectTransform);
            }

            var row = Fill(Node(face, "Row"), caption == null ? 0 : 14, 0, caption == null ? 0 : 14, 0).gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 10;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = false;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            if (icon != null)
            {
                var image = Icon(row.transform, icon, 26, ink);
                var size = image.gameObject.AddComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 26;
            }
            if (!string.IsNullOrEmpty(caption)) Line(Label(row.transform, caption, 24, ink, true, TextAnchor.MiddleCenter));
            if (value != null) Line(Label(row.transform, value, Theme.Caption, ink, true, TextAnchor.MiddleCenter));
            return button;

            static void Line(Text text)
            {
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.rectTransform.sizeDelta = new Vector2(0, 36);
            }
        }
    }
}
