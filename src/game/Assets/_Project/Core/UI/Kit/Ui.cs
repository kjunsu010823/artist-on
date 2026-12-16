using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Core.UI.Kit
{
    public enum ButtonKind { Primary, Secondary, Sound, Blocked, Quiet }

    /// <summary>부품 공장. 만들기만 하고 배치는 부른 쪽이 한다. 알약 · 랭크 · 초상 같은 조각은 Ui.Parts.cs에 있다.</summary>
    public static partial class Ui
    {
        /// <summary>버튼이나 누르는 카드가 눌렸다. 효과음과 사용 기록(PlayTracker)이 듣는다.</summary>
        public static event UnityAction<Button> Clicked;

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
            var sprite = Resources.Load<Sprite>("Icons/ic_" + name);
            // 그림이 없는 Image는 흰 네모로 보이므로 감춘다.
            var image = Shape(parent, "Icon " + name, sprite, sprite != null ? color : Color.clear, Image.Type.Simple);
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
            button.onClick.AddListener(() => Clicked?.Invoke(button));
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
            int textSize = 24;
            if (icon != null)
            {
                var image = Icon(row.transform, icon, 26, ink);
                var size = image.gameObject.AddComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = 26;
                // 그림 파일이 없어도 아이콘만 있는 버튼이 빈 네모가 되지 않게 이름의 첫 낱말을 쓴다.
                if (image.sprite == null && string.IsNullOrEmpty(caption))
                {
                    image.gameObject.SetActive(false);
                    caption = name.Split(' ')[0];
                    textSize = 18;
                }
            }
            if (!string.IsNullOrEmpty(caption)) Line(Label(row.transform, caption, textSize, ink, true, TextAnchor.MiddleCenter));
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
