#if ARTIST_ON_AI || UNITY_EDITOR
namespace MusicTycoon.ArtistOn
{
    // AI build only (docs/07-tech/ai-manager.md 15.2 AI-7). Read access for the AI panel; the app's own files stay as they are.
    public sealed partial class ArtistOnApp
    {
        internal Agency AiAgency => a;
        internal string AiPage => page.ToString();
        internal bool AiAlbumHeader=>page is Page.Studio or Page.Music;
        internal bool AiManualZoom=>page==Page.Home && world && world.IsZoomed && world.SelectedRoom<0;
        // 카드, 조각, 배치 버튼 위에는 별도 캔버스의 터치 영역을 남기지 않는다.
        internal bool AiButtonVisible => loaded && !RewardsOpen && !review && !StaffInfoOpen &&
            !recordingWarning && !Guiding && page is not (Page.PuzzleRoster or Page.Puzzle or Page.Room or Page.Idle or Page.Exchange or Page.Weekly);

        // Same list as link_targets in src/ai/aimanager/games.py. An allowlist, so pages added later
        // (Moment, Live, Receipt, ...) are never opened from an answer.
        static readonly string[] AiTargets = { "Home", "Build", "People", "Office", "Scout", "Auction", "Studio", "Music", "Money", "Mail", "Options" };

        /// <summary>Opens the screen an answer points to. Unknown names do nothing.</summary>
        internal void AiOpen(string target)
        {
            if (target == "Puzzle") { Go(Page.PuzzleRoster); return; }
            if (System.Array.IndexOf(AiTargets, target) >= 0 && System.Enum.TryParse(target, out Page p)) Go(p);
        }
    }
}
#endif
