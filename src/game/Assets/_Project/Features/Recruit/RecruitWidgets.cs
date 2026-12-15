using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.Features.Recruit
{
    internal static class RecruitWidgets
    {
        internal static string Rank(int rank) => Ui.RankNames[Mathf.Clamp(rank, 0, Ui.RankNames.Length - 1)];

        internal static string SessionIcon(string name) => name switch
        {
            "보컬" => "mic", "피아노" => "piano", "스트링" => "strings", "드럼" => "drum",
            "신스패드" or "신스 패드" or "신스" => "synth", "베이스" => "bass", _ => "music"
        };

        internal static RectTransform Grade(Transform parent, string grade)
        {
            var badge = Ui.Node(parent, "Potential");
            bool high = grade is "S" or "A";
            Color face = grade switch { "S" => Theme.Amber, "A" => Theme.Teal, _ => Theme.Surface };
            Color ink = grade switch { "S" => Theme.AmberInk, "A" => Theme.TealInk, _ => Theme.Ink };
            Ui.Fill(Ui.Shape(badge, "Face", Shapes.Fill(9), face).rectTransform);
            if (!high) Ui.Fill(Ui.Shape(badge, "Line", Shapes.Ring(9, 2), Theme.LineStrong).rectTransform);
            Ui.Fill(Ui.Label(badge, "잠재력 " + grade, 20, ink, true, TextAnchor.MiddleCenter).rectTransform);
            return badge;
        }

        internal static void Flip(RectTransform card, float delay = 0)
        {
            if (Application.isPlaying) card.gameObject.AddComponent<RecruitFlip>().Begin(card, delay);
        }
    }
}
