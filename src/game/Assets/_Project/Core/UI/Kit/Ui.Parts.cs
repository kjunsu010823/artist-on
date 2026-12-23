using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    public static partial class Ui
    {
        public static readonly string[] RankNames = { "입문", "실무", "숙련", "전문" };

        public static RectTransform Place(Component part, float x, float y, float w, float h) =>
            Place((RectTransform)part.transform, x, y, w, h);

        /// <summary>Label과 같고 자리까지 정한다. 한 줄 글자에 쓴다.</summary>
        public static Text Line(Transform parent, string copy, int size, Color color, float x, float y, float w, float h,
            bool bold = false, TextAnchor align = TextAnchor.MiddleLeft, Font font = null)
        {
            var text = Label(parent, copy, size, color, bold, align, font);
            Place(text.rectTransform, x, y, w, h);
            return text;
        }

        public static Image Icon(Transform parent, string name, float size, Color color, float x, float y)
        {
            var image = Icon(parent, name, size, color);
            Place(image.rectTransform, x, y, size, size);
            return image;
        }

        /// <summary>긴 제목이 다른 글자와 겹치지 않게 자리에 들어갈 때까지 글자를 줄인다.</summary>
        public static Text Shrink(Text text, int smallest)
        {
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = smallest;
            text.resizeTextMaxSize = text.fontSize;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        // Financial figures must remain on one line when their value changes.
        public static void FitAmount(Text text,int size)
        {
            text.resizeTextForBestFit=false;
            text.horizontalOverflow=HorizontalWrapMode.Overflow;
            text.verticalOverflow=VerticalWrapMode.Overflow;
            text.fontSize=size;
            float width=text.rectTransform.rect.width-2;
            if(width<=0)return;
            while(text.fontSize>12 && text.preferredWidth>width)text.fontSize--;
        }

        /// <summary>0~100 막대. 보이는 선보다 누르는 자리가 넓다. 끄는 동안 값을 계속 알려 준다.</summary>
        public static Slider Slider(Transform parent, string name, int value, UnityAction<int> changed)
        {
            const float knob = 36;
            var root = Node(parent, name);
            root.gameObject.AddComponent<Image>().color = Color.clear;
            RectTransform Across(Component part, float height)
            {
                var rect = (RectTransform)part.transform;
                rect.anchorMin = new Vector2(0, .5f);
                rect.anchorMax = new Vector2(1, .5f);
                rect.offsetMin = new Vector2(knob / 2, -height / 2);
                rect.offsetMax = new Vector2(-knob / 2, height / 2);
                return rect;
            }
            var track = Across(Shape(root, "Track", Shapes.Fill(6), Theme.Track), 12);
            var fill = Fill(Shape(track, "Value", Shapes.Fill(6), Theme.Teal).rectTransform);
            var handle = Shape(Across(Node(root, "Knob area"), knob), "Knob", Shapes.Circle, Theme.Ink, Image.Type.Simple).rectTransform;
            handle.sizeDelta = new Vector2(knob, 0);
            var slider = root.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.maxValue = 100;
            slider.wholeNumbers = true;
            slider.value = value;
            slider.onValueChanged.AddListener(v => changed(Mathf.RoundToInt(v)));
            return slider;
        }

        /// <summary>글꼴이 모두 그릴 수 있는 문구에만 Display를 쓴다. 이름과 제목처럼 바뀌는 글자에 쓴다.</summary>
        public static Font DisplayFor(string copy)
        {
            foreach (char c in copy ?? "")
                if (!char.IsWhiteSpace(c) && !Theme.Display.HasCharacter(c)) return Theme.Bold;
            return Theme.Display;
        }

        /// <summary>카드나 목록 한 줄을 통째로 누르게 만든다. 먼저 만든 글자와 그림이 그 위에 남는다.</summary>
        public static Button Touch(RectTransform node, UnityAction click)
        {
            var hit = node.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var button = node.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            if (click == null) return button;
            button.onClick.AddListener(() => Clicked?.Invoke(button));
            button.onClick.AddListener(click);
            return button;
        }

        /// <summary>스스로 움직이는 조각을 별도 캔버스로 떼어 화면 전체가 다시 계산되지 않게 한다.</summary>
        public static RectTransform Isolate(RectTransform node)
        {
            node.gameObject.AddComponent<Canvas>();
            return node;
        }

        /// <summary>알약. 상태 한 마디를 쓰고 누르지 않는다. 폭은 글자에 맞춘다.</summary>
        public static RectTransform Chip(Transform parent, string copy, Color color, string icon = null)
        {
            var root = Node(parent, "Chip " + copy);
            Fill(Shape(root, "Face", Shapes.Fill(20), Theme.Alpha(Theme.Bg, .82f)).rectTransform);
            Fill(Shape(root, "Line", Shapes.Ring(20, 1.5f), color == Theme.Ink || color == Theme.Muted ? Theme.LineStrong : color).rectTransform);
            float x = 14;
            if (icon != null)
            {
                Icon(root, icon, 20, color, x, 10);
                x += 26;
            }
            var text = Line(root, copy, Theme.Caption, color, x, 0, 0, 40, true);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            float width = Mathf.Ceil(text.preferredWidth) + 1;
            text.rectTransform.sizeDelta = new Vector2(width, 40);
            root.sizeDelta = new Vector2(x + width + 14, 40);
            return root;
        }

        /// <summary>랭크 4칸. 입문 1칸 ~ 전문 4칸. 크기 92×8.</summary>
        public static RectTransform Ranks(Transform parent, int rank)
        {
            var root = Node(parent, "Rank " + RankNames[Mathf.Clamp(rank, 0, 3)]);
            root.sizeDelta = new Vector2(92, 8);
            for (int i = 0; i < 4; i++)
            {
                Place(Shape(root, "Step", Shapes.Fill(4), i <= rank ? Theme.Teal : Theme.Track), i * 24, 0, 20, 8);
                if (i > rank) Place(Shape(root, "Line", Shapes.Ring(4, 1), Theme.LineStrong), i * 24, 0, 20, 8);
            }
            return root;
        }

        /// <summary>초상. 그림이 없으면 실루엣을 그린다.</summary>
        public static RectTransform Portrait(Transform parent, Texture texture, float radius = 12)
        {
            var root = Node(parent, "Portrait");
            var picture = Fill(Node(root, "Picture")).gameObject.AddComponent<Picture>();
            picture.Texture = texture;
            picture.Radius = radius;
            picture.raycastTarget = false;
            if (texture != null) return root;
            picture.color = Theme.Hex(0x343A50);
            var icon = Icon(root, "user", 56, Theme.Disabled).rectTransform;
            icon.anchorMin = new Vector2(.5f, .5f) - new Vector2(.28f, .28f);
            icon.anchorMax = new Vector2(.5f, .5f) + new Vector2(.28f, .28f);
            icon.offsetMin = icon.offsetMax = Vector2.zero;
            icon.GetComponent<Image>().preserveAspect = true;
            return root;
        }

        /// <summary>LP. 가운데 라벨만 장르 색이다.</summary>
        public static RectTransform Record(Transform parent, float size, Color label)
        {
            var root = Node(parent, "Record");
            root.sizeDelta = new Vector2(size, size);
            Fill(Shape(root, "Vinyl", Shapes.Vinyl, Color.white, Image.Type.Simple).rectTransform);
            float inset = size * .31f;
            Fill(Shape(root, "Center", Shapes.Circle, label, Image.Type.Simple).rectTransform, inset, inset, inset, inset);
            return root;
        }

        /// <summary>0~1만큼 차는 원. 앞의 밝은 원을 돌려준다.</summary>
        public static Image Dial(Transform parent, float size, float value, Color color)
        {
            var track = Shape(parent, "Dial", Shapes.Dial, Theme.Raised, Image.Type.Simple);
            track.rectTransform.sizeDelta = new Vector2(size, size);
            var fill = Shape(track.transform, "Value", Shapes.Dial, color, Image.Type.Filled);
            Fill(fill.rectTransform);
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = true;
            fill.fillAmount = value;
            return fill;
        }

        /// <summary>해금 전 곡의 임시 커버. 장르 색과 음표만 그린다.</summary>
        public static RectTransform Cover(Transform parent, Color genre)
        {
            var root = Node(parent, "Cover");
            Fill(Shape(root, "Shadow", Shapes.Shadow(14), new Color(0, 0, 0, .6f)).rectTransform, -14, -8, -14, -22);
            var face = Shape(root, "Face", Shapes.Fill(14), Color.white);
            Fill(face.rectTransform);
            var gradient = face.gameObject.AddComponent<VerticalGradient>();
            gradient.Top = Color.Lerp(genre, Color.black, .12f);
            gradient.Bottom = Color.Lerp(genre, Color.black, .72f);
            var icon = Icon(root, "music", 100, Color.Lerp(genre, Color.white, .75f)).rectTransform;
            icon.anchorMin = new Vector2(.3f, .3f);
            icon.anchorMax = new Vector2(.7f, .7f);
            icon.offsetMin = icon.offsetMax = Vector2.zero;
            return root;
        }
    }
}
