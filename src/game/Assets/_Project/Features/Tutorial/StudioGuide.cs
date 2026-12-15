using MusicTycoon.Features.Production;
using UnityEngine;

namespace MusicTycoon.Features.Tutorial
{
    /// <summary>Steps 4 to 7 of the first release. The production screen names its own targets; this picks the one for now.</summary>
    internal sealed class StudioGuide
    {
        private readonly ProductionScreen studio;
        internal bool HasProgress => studio != null && studio.HasProgress;
        internal bool HasBoard => studio != null && studio.HasBoard;

        internal StudioGuide(GameObject screen) => studio = screen.GetComponentInChildren<ProductionScreen>(true);

        /// <summary>FirstReleaseTutorial calls this when it leaves the studio. Nothing is attached to the screen any more.</summary>
        internal void Detach() { }

        internal void Show(TutorialOverlay overlay)
        {
            var primary = studio != null ? studio.GuidePrimary : null;
            if (HasProgress)
            {
                if (primary != null) overlay.Show(7, "녹음이 끝났어요. 발매를 눌러 첫 곡을 공개하세요.", primary);
                else overlay.Show(6, "녹음 중이에요. 끝나면 직접 발매할 수 있어요.", studio.GuideClock);
            }
            else if (!HasBoard)
                overlay.Show(4, primary != null ? "녹음실 정보를 다시 불러와 주세요." : "녹음실 정보를 확인하고 있어요.", primary);
            else if (primary != null)
                overlay.Show(6, "한 명으로도 충분해요. 제작을 눌러 녹음을 시작하세요.", primary);
            else if (!studio.GenreChosen)
                overlay.Show(4, "첫 곡의 장르를 눌러 선택하세요.", studio.GuideGenre);
            else if (studio.GuideArtist != null)
                overlay.Show(5, "아티스트를 눌러 보컬 슬롯에 배치하세요.", studio.GuideArtist);
            else
                overlay.Show(5, "보컬의 ‘아티스트 투입’을 눌러 주세요.", studio.GuideVocalSlot);
        }
    }
}
