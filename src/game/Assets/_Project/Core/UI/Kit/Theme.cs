using UnityEngine;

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

        public static readonly Color Card = Hex(0x212C41), CardTop = Hex(0x303F59), CardEdge = Hex(0x45516A),
            CardActive = Hex(0x393344), Backdrop = Hex(0x0D1421,.81f);
        public const int CardRadius = 16, Label = 18, CardTitle = 22;
        public const float CompactGap = 8, PressTime = .07f, ReleaseTime = .12f, EnterTime = .20f, GaugeTime = .35f;

        private static Font regular, bold, display;
        public static Font Regular => regular != null ? regular : regular = Load("Regular");
        public static Font Bold => bold != null ? bold : bold = Load("Bold");
        /// <summary>고정 문구와 숫자에만 쓴다. 한글 2,581자뿐이고 가운뎃점이 없다.</summary>
        public static Font Display => display != null ? display : display = Load("Display");

        /// <summary>새 글꼴이 들어오기 전에는 지금 쓰는 글꼴로 그린다.</summary>
        private static Font Load(string name)
        {
            var font = Resources.Load<Font>("Fonts/" + name);
            return font != null ? font : Resources.Load<Font>("HubTypography/Korean");
        }

        /// <summary>장르의 색. 코드(BALLAD · RNB)와 서버가 주는 이름을 모두 받는다.</summary>
        public static Color Genre(string code) => code switch { "BALLAD" or "발라드" => Ballad, "RNB" or "R&B" => Rnb, _ => Teal };

        public static Color Alpha(Color color, float a) => new(color.r, color.g, color.b, a);

        public static Color Hex(int rgb, float a = 1) =>
            new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);
    }
}
