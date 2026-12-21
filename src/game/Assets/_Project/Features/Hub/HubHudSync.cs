using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Facilities;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    [DisallowMultipleComponent]
    public sealed class HubHudSync : MonoBehaviour
    {
        private const float PollInterval = 15;
        // While the HUD read fails (lost connection or maintenance) check more often, so the hub clears soon after the
        // server is back (QA-D-008).
        private const float RetryInterval = 5;
        private float nextRefresh;
        private bool fetching;
        private bool paused;
        private bool loadFacilities;
        private int readRevision;
        private long latestUnread;

        // A HUD request already in flight must not undo a more recent read receipt.
        internal void ApplyNotificationCount(long count)
        {
            readRevision++;
            latestUnread = count;
            if (HubHudState.Current is not HubHudSnapshot hud)
            {
                RefreshSoon();
                return;
            }
            if (count != hud.Notifications)
                HubHudState.Publish(hud.With(count), HubHudState.ConnectionLost, HubHudState.Maintenance);
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += RefreshFacilities;
            RefreshFacilities();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= RefreshFacilities;
            StopAllCoroutines();
            fetching = false;
        }

        public void RefreshSoon() => nextRefresh = 0;

        public void RefreshFacilities()
        {
            loadFacilities = true;
            RefreshSoon();
        }

        private void OnApplicationPause(bool isPaused)
        {
            paused = isPaused;
            if (!paused) RefreshFacilities();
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
                    int revision = readRevision;
                    yield return HubReadClient.GetHud(snapshot =>
                    {
                        if (revision != readRevision) snapshot = snapshot.With(latestUnread);
                        HubHudState.Set(snapshot);
                    }, (ApiError error) =>
                    {
                        HubHudState.Publish(HubHudState.Current, true, error.code == "MAINTENANCE" ? error.message : null);
                        nextRefresh = Time.unscaledTime + RetryInterval;
                    });
                    if (loadFacilities && GameSession.HasAgency && !HubReadClient.IsPreviewSession)
                    {
                        loadFacilities = false;
                        yield return FacilitiesApi.Get(data =>
                        {
                            if (data != null && data.Valid) data.ApplyLevels();
                            else loadFacilities = true;
                        }, _ => loadFacilities = true);
                    }
                }
            }
            finally { fetching = false; }
        }
    }
}
