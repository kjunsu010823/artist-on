using UnityEngine;

namespace MusicTycoon.Features.Recruit
{
    // Reveal the face around its centre without changing the layout anchors or its final hit box.
    internal sealed class RecruitFlip : MonoBehaviour
    {
        private RectTransform card;
        private float started;
        private Vector2 origin;

        internal void Begin(RectTransform target, float delay)
        {
            card = target;
            origin = card.anchoredPosition;
            started = Time.unscaledTime + delay;
            Update();
        }

        private void Update()
        {
            float t = Mathf.Clamp01((Time.unscaledTime - started) / .25f);
            float angle = 90 * (1 - t) * (1 - t);
            card.localRotation = Quaternion.Euler(0, angle, 0);
            card.anchoredPosition = origin + Vector2.right * ((.5f - card.pivot.x) * card.rect.width *
                (1 - Mathf.Cos(angle * Mathf.Deg2Rad)));
            if (t >= 1) enabled = false;
        }
    }
}
