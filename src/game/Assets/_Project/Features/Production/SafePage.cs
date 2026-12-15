using MusicTycoon.Features.Hub;
using UnityEngine;

namespace MusicTycoon.Features
{
    /// <summary>Keeps a page inside the device safe area, below the Hub HUD when asked.</summary>
    [DisallowMultipleComponent]
    public sealed class SafePage : MonoBehaviour
    {
        public bool BelowHud;
        private Rect lastSafe;
        private Vector2 lastSize;

        private void LateUpdate() => Fit();

        /// <summary>Called once while building so the first frame already has its final size.</summary>
        internal void Fit()
        {
            var rect = (RectTransform)transform;
            var canvas = GetComponentInParent<Canvas>().rootCanvas;
            Vector2 size = ((RectTransform)canvas.transform).rect.size;
            if (Screen.safeArea == lastSafe && size == lastSize) return;
            lastSafe = Screen.safeArea;
            lastSize = size;
            if (Screen.width < 1 || Screen.height < 1) return;
            rect.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            rect.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            float top = BelowHud ? HubWidgets.HudHeight(size.x >= size.y) : 0;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = new Vector2(0, -top);
        }
    }
}
