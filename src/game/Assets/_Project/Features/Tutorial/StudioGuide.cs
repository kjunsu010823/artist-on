using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Tutorial
{
    /// <summary>
    /// The shared production screen publishes start and release events only. Observe its existing ScreenKit
    /// layout for the earlier input targets without changing the production prefab or issuing game actions.
    /// </summary>
    internal sealed class StudioGuide
    {
        private readonly ScrollRect list;
        private readonly Button primary;
        private RectTransform genres;
        private bool choseGenre;
        private readonly Vector3[] corners = new Vector3[4];
        internal bool HasProgress { get; private set; }
        internal bool HasBoard { get; private set; }

        internal StudioGuide(GameObject screen)
        {
            list = screen.GetComponentInChildren<ScrollRect>();
            if (list == null || list.viewport == null || list.viewport.parent?.parent == null) return;
            var page = list.viewport.parent.parent;
            if (page.childCount < 3) return;
            var footer = page.GetChild(2);
            if (footer.childCount == 0) return;
            primary = footer.GetChild(footer.childCount - 1).GetComponent<Button>();
        }

        internal void Detach()
        {
            if (genres == null) return;
            foreach (Transform child in genres)
                if (child.TryGetComponent(out Button button)) button.onClick.RemoveListener(ChooseGenre);
            genres = null;
        }

        private void ChooseGenre() => choseGenre = true;

        internal void Show(TutorialOverlay overlay)
        {
            HasBoard = HasProgress = false;
            if (primary == null || !primary.gameObject.activeInHierarchy)
            {
                overlay.Show(4, "녹음실 정보를 확인하고 있어요.", null);
                return;
            }

            // ScreenKit rebuilds the list after every choice. Ignore the outgoing, inactive children.
            RectTransform choices = null, vocal = null, singer = null, timer = null;
            var content = list.content;
            for (int i = 0; i < content.childCount; i++)
            {
                var child = (RectTransform)content.GetChild(i);
                if (!child.gameObject.activeSelf) continue;
                if (child.TryGetComponent(out HorizontalLayoutGroup _))
                {
                    if (child.childCount > 0 && child.GetChild(0).TryGetComponent(out Button _))
                        choices ??= child;
                    else if (vocal == null && child.childCount > 1 && child.GetChild(1).TryGetComponent(out Button _))
                        vocal = child;
                }
                else if (child.TryGetComponent(out Button option) && option.interactable)
                    singer ??= child;
                else if (child.name == "Progress track" && i + 1 < content.childCount)
                    timer = (RectTransform)content.GetChild(i + 1);
            }

            var action = (RectTransform)primary.transform;
            if (timer != null)
            {
                HasProgress = true;
                if (primary.interactable)
                    overlay.Show(7, "녹음이 끝났어요. 발매를 눌러 첫 곡을 공개하세요.", action);
                else
                    Focus(overlay, 6, "녹음 중이에요. 끝나면 직접 발매할 수 있어요.", timer);
                return;
            }
            if (choices == null || vocal == null)
            {
                overlay.Show(4, "녹음실 정보를 다시 불러와 주세요.", action);
                return;
            }
            HasBoard = true;
            if (primary.interactable)
            {
                overlay.Show(6, "한 명으로도 충분해요. 제작을 눌러 녹음을 시작하세요.", action);
                return;
            }

            if (!choseGenre)
            {
                if (genres != choices)
                {
                    Detach();
                    genres = choices;
                    foreach (Transform child in genres)
                        if (child.TryGetComponent(out Button button)) button.onClick.AddListener(ChooseGenre);
                }
                Focus(overlay, 4, "첫 곡의 장르를 눌러 선택하세요.", choices);
            }
            else if (singer != null)
                Focus(overlay, 5, "아티스트를 눌러 보컬 슬롯에 배치하세요.", singer);
            else
                Focus(overlay, 5, "보컬의 ‘아티스트 투입’을 눌러 주세요.", vocal);
        }

        private void Focus(TutorialOverlay overlay, int number, string message, RectTransform target)
        {
            // Keep the target visible on short landscape displays and after a rotation.
            list.StopMovement();
            var area = list.viewport.rect;
            target.GetWorldCorners(corners);
            float top = list.viewport.InverseTransformPoint(corners[2]).y;
            float bottom = list.viewport.InverseTransformPoint(corners[0]).y;
            float delta = top > area.yMax ? area.yMax - top : bottom < area.yMin ? area.yMin - bottom : 0;
            if (Mathf.Abs(delta) > .5f)
                list.content.anchoredPosition += new Vector2(0, delta);
            overlay.Show(number, message, target);
        }
    }
}
