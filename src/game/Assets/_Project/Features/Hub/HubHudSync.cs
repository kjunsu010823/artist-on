using System.Collections;
using MusicTycoon.Core.Net;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    [DisallowMultipleComponent]
    public sealed class HubHudSync : MonoBehaviour
    {
        private const float PollInterval = 15;
        private float nextRefresh;
        private bool fetching;
        private bool paused;

        private void OnEnable()
        {
            HubReadClient.SessionChanged += RefreshSoon;
            RefreshSoon();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= RefreshSoon;
            StopAllCoroutines();
            fetching = false;
        }

        public void RefreshSoon() => nextRefresh = 0;

        private void OnApplicationPause(bool isPaused)
        {
            paused = isPaused;
            if (!paused) RefreshSoon();
        }

        private void Update()
        {
            if (!paused && !fetching && (GameSession.HasAgency || HubReadClient.IsPreviewSession)
                && Time.unscaledTime >= nextRefresh)
                StartCoroutine(Refresh());
        }

        private IEnumerator Refresh()
        {
            fetching = true;
            nextRefresh = Time.unscaledTime + PollInterval;
            try
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (!HubReadClient.HasSession) yield return HubReadClient.ConnectPreview();
#endif
                if (HubReadClient.HasSession)
                {
                    nextRefresh = Time.unscaledTime + PollInterval;
                    yield return HubReadClient.GetHud(snapshot => HubHudState.Set(snapshot), _ => HubHudState.Set(null));
                }
            }
            finally { fetching = false; }
        }
    }
}
