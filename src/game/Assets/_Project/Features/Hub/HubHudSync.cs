using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Facilities;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    // A read is either queued, being handled by the sync coroutine, or dormant.
    // Events during an in-flight request queue one fresh snapshot, even on failure.
    internal sealed class HudReadRequest
    {
        private double due = double.PositiveInfinity;
        private int retries;

        internal bool Pending => !double.IsPositiveInfinity(due);

        internal void Request()
        {
            retries = 0;
            due = 0;
        }

        internal bool Take(double now)
        {
            if (now < due) return false;
            due = double.PositiveInfinity;
            return true;
        }

        internal void Failed(double now)
        {
            if (Pending || retries >= 2) return;
            due = now + (++retries == 1 ? 1 : 4);
        }
    }

    [DisallowMultipleComponent]
    public sealed class HubHudSync : MonoBehaviour
    {
        private readonly HudReadRequest hudRead = new(), facilitiesRead = new();
        private bool fetching;
        private bool paused;
        private bool offline;
        private int readRevision;
        private long latestUnread;

        // A HUD request already in flight must not undo a more recent read receipt.
        internal void ApplyNotificationCount(long count)
        {
            readRevision++;
            latestUnread = count;
            if (HubHudState.Current is not HubHudSnapshot hud) return;
            if (count != hud.Notifications)
                HubHudState.Publish(hud.With(count), HubHudState.ConnectionLost);
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += SessionChanged;
            ApiClient.Answered += Answered;
            SessionChanged();
        }

        private void SessionChanged()
        {
            offline = false;
            // ConnectPreview itself binds a session within the current read.
            if (!fetching || !HubReadClient.IsPreviewSession) RefreshFacilities();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= SessionChanged;
            ApiClient.Answered -= Answered;
            StopAllCoroutines();
            fetching = false;
        }

        public void RefreshSoon() => hudRead.Request();

        public void RefreshFacilities()
        {
            facilitiesRead.Request();
            RefreshSoon();
        }

        private void Answered(string method, string path, long status, double elapsed, string code)
        {
            // Other game traffic can tell us that the connection has returned.
            // A failing HUD endpoint alone must not generate a retry on each notification poll.
            if (!GameSession.HasAgency || path is "api/v1/hub/hud" or "api/v1/facilities") return;
            if (status == 0) offline = true;
            else if (offline && status >= 200 && status < 300)
            {
                offline = false;
                RefreshFacilities();
            }
        }

        private void OnApplicationPause(bool isPaused)
        {
            if (paused == isPaused) return;
            paused = isPaused;
            if (!paused)
            {
                offline = false;
                RefreshFacilities();
            }
        }

        private void Update()
        {
            if (paused || fetching || !(GameSession.HasAgency || HubReadClient.IsPreviewSession)) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (hudRead.Take(now)) StartCoroutine(Refresh(true));
            else if (!hudRead.Pending && !HubReadClient.IsPreviewSession && facilitiesRead.Take(now))
                StartCoroutine(Refresh(false));
        }

        private IEnumerator Refresh(bool hud)
        {
            fetching = true;
            try
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if (!HubReadClient.HasSession) yield return HubReadClient.ConnectPreview();
#endif
                if (!HubReadClient.HasSession)
                {
                    hudRead.Failed(Time.realtimeSinceStartupAsDouble);
                    yield break;
                }
                if (!hud)
                {
                    yield return FacilitiesApi.Get(data =>
                    {
                        if (data != null && data.Valid) data.ApplyLevels();
                        else facilitiesRead.Failed(Time.realtimeSinceStartupAsDouble);
                    }, _ => facilitiesRead.Failed(Time.realtimeSinceStartupAsDouble));
                    yield break;
                }

                int revision = readRevision;
                bool success = false;
                yield return HubReadClient.GetHud(snapshot =>
                {
                    success = true;
                    offline = false;
                    if (hudRead.Pending) return; // A newer action superseded this read.
                    if (revision != readRevision) snapshot = snapshot.With(latestUnread);
                    HubHudState.Set(snapshot);
                }, _ => { });
                if (!success && !hudRead.Pending)
                {
                    hudRead.Failed(Time.realtimeSinceStartupAsDouble);
                    HubHudState.Publish(HubHudState.Current, true);
                }
            }
            finally { fetching = false; }
        }
    }
}
