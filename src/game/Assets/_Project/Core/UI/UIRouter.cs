using System;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.Core.UI
{
    [DisallowMultipleComponent]
    public sealed class UIRouter : MonoBehaviour
    {
        [Serializable]
        private sealed class ScreenRoute
        {
            public string id = string.Empty;
            public GameObject prefab = null;
        }

        [SerializeField] private Transform screenRoot = null;
        [SerializeField] private ScreenRoute[] routes = Array.Empty<ScreenRoute>();

        private static UIRouter activeRouter;
        private readonly Stack<(string id, GameObject view)> screens = new();

        internal static GameObject Current =>
            activeRouter != null && activeRouter.screens.TryPeek(out var top) ? top.view : null;

        private void OnEnable()
        {
            if (activeRouter != null && activeRouter != this)
            {
                Debug.LogError("Only one UIRouter can be active.", this);
                enabled = false;
                return;
            }

            activeRouter = this;
        }

        private void OnDisable()
        {
            if (activeRouter == this)
                activeRouter = null;
        }

        /// <summary>Opens a registered prefab. Returns false if the route is unavailable.</summary>
        public static bool Open(string screenId)
        {
            if (activeRouter == null || string.IsNullOrWhiteSpace(screenId))
                return false;

            return activeRouter.OpenScreen(screenId);
        }

        private bool OpenScreen(string screenId)
        {
            foreach (ScreenRoute route in routes)
            {
                if (route == null || route.id != screenId || route.prefab == null)
                    continue;

                // The persistent HUD can reopen Settings from its own Showcase.
                // Return to that instance without activating the intervening screens.
                foreach (var existing in screens)
                {
                    if (existing.id != screenId || existing.view == null) continue;
                    while (screens.Peek().view != existing.view) PopScreen();
                    existing.view.SetActive(true);
                    return true;
                }

                if (screens.TryPeek(out var current) && current.view != null)
                    current.view.SetActive(false);

                Transform parent = screenRoot != null ? screenRoot : transform;
                GameObject view = Instantiate(route.prefab, parent, false);
                screens.Push((screenId, view));
                view.SetActive(true);
                return true;
            }

            return false;
        }

        private void PopScreen()
        {
            var current = screens.Pop();
            if (current.view != null)
            {
                current.view.SetActive(false);
                Destroy(current.view);
            }
        }

        public static void CloseAll()
        {
            if (activeRouter == null) return;
            while (activeRouter.screens.Count > 0) activeRouter.PopScreen();
        }

        /// <summary>Closes the top screen and restores the previous one, or the Hub.</summary>
        public static bool Close()
        {
            if (activeRouter == null || activeRouter.screens.Count == 0) return false;
            activeRouter.PopScreen();
            if (activeRouter.screens.TryPeek(out var previous) && previous.view != null)
                previous.view.SetActive(true);

            return true;
        }
    }
}
