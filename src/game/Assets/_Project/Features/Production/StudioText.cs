using System.Globalization;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;

namespace MusicTycoon.Features.Production
{
    /// <summary>Wording and artwork shared by the four production views.</summary>
    internal static class StudioText
    {
        internal static string Money(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        internal static string Clock(int seconds) => seconds >= 3600
            ? $"{seconds / 3600:00}:{seconds / 60 % 60:00}:{seconds % 60:00}" : $"{seconds / 60:00}:{seconds % 60:00}";

        internal static string Duration(long seconds) => seconds < 60 ? $"{seconds}초"
            : seconds % 60 == 0 ? $"{seconds / 60}분" : $"{seconds / 60}분 {seconds % 60}초";

        internal static string Rank(int rank) => Ui.RankNames[Mathf.Clamp(rank, 0, 3)];

        /// <summary>A song keeps its title secret until it is unlocked.</summary>
        internal static string Song(ProductionApi.Target target) => target.allUnlocked ? target.title
            : (target.flagship ? "대표곡" : target.unlockOrder switch { 1 => "첫 번째 곡", 2 => "두 번째 곡", _ => "다음 곡" }) + " ???";

        internal static string Icon(string session) => session switch
        {
            "보컬" => "mic", "피아노" => "piano", "스트링" => "strings", "드럼" => "drum", "베이스" => "bass", _ => "synth"
        };

        internal static string People(int count) => count switch { 1 => "한", 2 => "두", 3 => "세", _ => "네" } + " 사람";

        internal static bool EndsWithConsonant(string word)
        {
            char last = string.IsNullOrEmpty(word) ? ' ' : word[word.Length - 1];
            return last >= '가' && last <= '힣' && (last - '가') % 28 != 0;
        }

        /// <summary>이/가, 을/를, 이에요/예요: the form after a final consonant comes first.</summary>
        internal static string With(string word, string consonant, string vowel) =>
            word + (EndsWithConsonant(word) ? consonant : vowel);

        /// <summary>Replace with Portraits.Find once the shared list is in. Null draws a silhouette.</summary>
        internal static Texture Face(string artist) => artist switch
        {
            "하람" => Resources.Load<Texture2D>("Portraits/haram"),
            "세이지" => Resources.Load<Texture2D>("Portraits/sage"),
            "플럼" => Resources.Load<Texture2D>("Portraits/plum"),
            "네이비" => Resources.Load<Texture2D>("Portraits/navy"),
            _ => null
        };
    }
}
