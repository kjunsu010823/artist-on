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
        // Keep the title and back action with their screen, including while a child route covers it.
        internal sealed class Entry
        {
            internal readonly string Id;
            internal GameObject View;
            internal string Title;
            internal Action OnBack;

            internal Entry(string id) => Id = id;
        }

        private readonly Stack<Entry> screens = new();
        internal static Entry Top => activeRouter != null && activeRouter.screens.TryPeek(out var top) ? top : null;
        internal static GameObject Current => Top?.View;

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

        // A notification is a round trip even when its destination is under the inbox.
        internal static bool OpenLinked(string screenId)
        {
            if (activeRouter == null || string.IsNullOrWhiteSpace(screenId)) return false;
            if (Top?.Id == screenId && Current != null) return true;
            return activeRouter.OpenScreen(screenId, keepOrigin: true);
        }

        private bool OpenScreen(string screenId, bool keepOrigin = false)
        {
            foreach (ScreenRoute route in routes)
            {
                if (route == null || route.id != screenId || route.prefab == null)
                    continue;

                // The persistent HUD can reopen Settings from its own Showcase.
                // Return to that instance without activating the intervening screens.
                if (!keepOrigin)
                {
                    foreach (var existing in screens)
                    {
                        if (existing.Id != screenId || existing.View == null) continue;
                        while (screens.Peek().View != existing.View) PopScreen();
                        existing.View.SetActive(true);
                        return true;
                    }
                }

                if (screens.TryPeek(out var current) && current.View != null)
                    current.View.SetActive(false);

                Transform parent = screenRoot != null ? screenRoot : transform;
                // Awake/OnEnable can call AgencyHub.SetTitle before Instantiate returns.
                var entry = new Entry(screenId);
                screens.Push(entry);
                try
                {
                    entry.View = Instantiate(route.prefab, parent, false);
                    entry.View.SetActive(true);
                }
                catch
                {
                    screens.Pop();
                    if (current?.View != null) current.View.SetActive(true);
                    throw;
                }
                return true;
            }

            return false;
        }

        private void PopScreen()
        {
            var current = screens.Peek();
            if (current.View != null)
            {
                current.View.SetActive(false);
                Destroy(current.View);
            }
            screens.Pop();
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
            if (activeRouter.screens.TryPeek(out var previous) && previous.View != null)
                previous.View.SetActive(true);

            return true;
        }
    }
}
