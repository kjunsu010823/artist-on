#if ARTIST_ON_AI
namespace MusicTycoon.ArtistOn
{
    // AI build only (docs/07-tech/ai-manager.md 15.2 AI-7). Read access for the AI panel; the app's own files stay as they are.
    public sealed partial class ArtistOnApp
    {
        internal Agency AiAgency => a;
        internal string AiPage => page.ToString();

        /// <summary>Opens the screen an answer points to. Unknown names do nothing.</summary>
        internal void AiOpen(string target)
        {
            if (target == "Puzzle") { Go(Page.PuzzleRoster); return; }
            if (System.Enum.TryParse(target, out Page p) && p != Page.Title && p != Page.Start && p != Page.Idle) Go(p);
        }
    }
}
#endif
