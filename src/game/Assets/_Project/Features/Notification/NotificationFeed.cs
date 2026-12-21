using System;
using System.Collections.Generic;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using static MusicTycoon.Features.Notification.NotificationApi;

namespace MusicTycoon.Features.Notification
{
    // One feed belongs to the persistent hub. Only it fetches the first page and writes read receipts.
    [DisallowMultipleComponent]
    internal sealed class NotificationFeed : MonoBehaviour
    {
        private const float PollSeconds = 5f;
        private readonly List<Entry> entries = new();
        private readonly Queue<Entry> pending = new();
        private NotificationView view;
        private NotificationToast toast;
        private HubHudSync hud;
        private Func<bool> blocked;
        private long owner, newest, unread, next;
        private float pollAt, checkOverlayAt, studioQuietUntil;
        private int screenVersion;
        private bool initial, loading, writing, paused, ready;

        private static bool Connected => GameSession.HasAgency && HubReadClient.HasSession &&
            !HubReadClient.IsPreviewSession;

        internal void Initialize(RectTransform safeArea, HubWidgets ui, Func<bool> overlayVisible)
        {
            hud = GetComponent<HubHudSync>();
            blocked = overlayVisible;
            toast = new NotificationToast(safeArea, ui, Select);
            SessionChanged();
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += SessionChanged;
            Production.ProductionEvents.Released += SongReleased;
        }

        /// <summary>The song is out, so "its recording is done" is old news, even when the next poll brings it.</summary>
        private void SongReleased(Production.ProductionApi.ReleaseResult _)
        {
            studioQuietUntil = Time.unscaledTime + PollSeconds + 3; // no production is shorter than 10 s
            for (int i = pending.Count; i > 0; i--)
            {
                var entry = pending.Dequeue();
                if (entry.type != "PRODUCTION_DONE") pending.Enqueue(entry);
            }
            if (toast.Current?.type == "PRODUCTION_DONE") toast.Hide();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= SessionChanged;
            Production.ProductionEvents.Released -= SongReleased;
            StopAllCoroutines();
            toast?.Hide();
            pending.Clear();
            loading = writing = false;
        }

        private void SessionChanged()
        {
            StopAllCoroutines();
            loading = writing = ready = false;
            pollAt = 0;
            entries.Clear();
            next = unread = 0;
            if (owner != GameSession.UserId || !GameSession.IsLoggedIn)
            {
                // On token renewal keep the watermark for this player, not a prior user's rows.
                owner = GameSession.UserId;
                initial = true;
                newest = 0;
                pending.Clear();
                toast.Hide();
            }
            if (view != null)
            {
                view.Draw(null, 0, false, null, true);
                Refresh();
            }
        }

        private void OnApplicationPause(bool suspended)
        {
            paused = suspended;
            if (!paused) pollAt = 0;
        }

        private void Update()
        {
            if (paused || !Connected) return;
            if (!loading && !writing && Time.unscaledTime >= pollAt)
                Load(0, false);
            UpdateToast();
        }

        private void UpdateToast()
        {
            // The mail sheet covers the HUD with a nested canvas, outside the modal detector.
            // Keep both an interrupted toast and later arrivals in their original order.
            if (UIRouter.Top?.Id == "Mail")
            {
                if (toast.Current != null)
                {
                    int queued = pending.Count;
                    pending.Enqueue(toast.Current);
                    for (int i = 0; i < queued; i++) pending.Enqueue(pending.Dequeue());
                    toast.Hide();
                }
                return;
            }
            if (toast.Current != null) toast.Update();
            if (toast.Current == null && pending.Count > 0 && !writing && view == null &&
                Time.unscaledTime >= checkOverlayAt)
            {
                checkOverlayAt = Time.unscaledTime + .25f;
                if (blocked()) return;
                var entry = pending.Dequeue();
                // The studio itself already shows that its song is done; a toast there only covers the result.
                var current = UIRouter.Current;
                if (entry.type == "PRODUCTION_DONE" && current != null &&
                    current.TryGetComponent(out Production.ProductionScreen _)) return;
                toast.Show(entry);
            }
        }

        internal void Show(NotificationView screen)
        {
            screenVersion++;
            view = screen;
            toast.Hide();
            pending.Clear();
            if (!ready) view.Draw(null, 0, false, null, true);
            if (writing) view.Wait("읽음 상태를 저장하고 있어요.");
            else if (ready && screen.BrowsingHistory && Connected)
            {
                // Returning from a linked screen should not send an older page back to row one.
                view.Draw(entries, unread, next > 0, null, false);
                pollAt = 0;
            }
            else Refresh();
        }

        internal void Hide(NotificationView screen)
        {
            if (view != screen) return;
            screenVersion++;
            view = null;
            if (loading)
            {
                StopAllCoroutines();
                loading = false;
            }
        }

        internal void Refresh()
        {
            if (writing) return;
            if (!Connected)
            {
                view.Draw(null, 0, false, "로그인하면 알림을 확인할 수 있어요.", true);
                return;
            }
            Load(0, true);
        }

        internal void More()
        {
            if (!writing && next > 0) Load(next, true);
        }

        private void Load(long before, bool requested)
        {
            if (loading) StopAllCoroutines();
            loading = true;
            if (requested) view.Wait("알림을 불러오고 있어요.");
            StartCoroutine(NotificationApi.Get(before,
                data => Received(data, before, requested),
                error => Failed(error, requested)));
        }

        private void Received(Page data, long before, bool requested)
        {
            if (data == null || !data.Valid)
            {
                Failed(null, requested);
                return;
            }
            loading = false;
            pollAt = Time.unscaledTime + PollSeconds;
            var rows = data.notifications;
            if (before == 0)
            {
                // The first successful snapshot is history. Only subsequent arrivals get a toast.
                for (int i = rows.Length - 1; i >= 0; i--)
                {
                    var row = rows[i];
                    if (initial || row.notificationId <= newest) continue;
                    if (HubHudState.NeedsReconciliation(row.type, HubHudState.Current?.Activities))
                        hud.RefreshSoon();
                    if (view == null && !row.read &&
                        !(row.type == "PRODUCTION_DONE" && Time.unscaledTime < studioQuietUntil))
                        pending.Enqueue(row);
                }
                initial = false;
                foreach (var row in rows) newest = Math.Max(newest, row.notificationId);
                // Preserve older loaded pages, scroll position and touch targets on quiet polls.
                if (!requested && ready)
                {
                    if (unread == data.unreadCount && SameHead(rows)) return;
                    if (view != null && view.BrowsingHistory)
                    {
                        // Do not reset an older page under the user's finger.
                        hud.ApplyNotificationCount(data.unreadCount);
                        view.NotifyChanges(data.unreadCount);
                        return;
                    }
                }
                entries.Clear();
            }
            entries.AddRange(rows);
            next = data.nextBeforeId;
            ready = true;
            unread = data.unreadCount;
            hud.ApplyNotificationCount(unread);
            view?.Draw(entries, unread, next > 0, null, before == 0);
        }

        private bool SameHead(Entry[] rows)
        {
            if (rows.Length > entries.Count || rows.Length == 0 && entries.Count > 0) return false;
            for (int i = 0; i < rows.Length; i++)
                if (entries[i].notificationId != rows[i].notificationId || entries[i].read != rows[i].read)
                    return false;
            return true;
        }

        internal void ReadAll() => Read(null);

        internal void Select(Entry item)
        {
            if (item == null || writing || !Connected) return;
            if (item.read) Navigate(item);
            else Read(item);
        }

        private void Read(Entry item)
        {
            if (writing || !Connected) return;
            if (loading) StopAllCoroutines();
            loading = false;
            writing = true;
            bool fromToast = toast.Current != null;
            toast.Hide();
            var origin = UIRouter.Current;
            int version = screenVersion;
            bool StillHere() => version == screenVersion && ReferenceEquals(UIRouter.Current, origin) && !blocked();
            view?.Wait("읽음 상태를 저장하고 있어요.");
            void Done(ReadResult result)
            {
                if (result == null || !result.Valid) { Error(null); return; }
                writing = false;
                pollAt = 0;
                foreach (var row in entries)
                    if (item == null || row.notificationId == item.notificationId) row.read = true;
                if (item == null) pending.Clear();
                unread = result.unreadCount;
                hud.ApplyNotificationCount(unread);
                view?.Draw(entries, unread, next > 0, item == null ? "모든 알림을 읽었어요." : null, false);
                // A late response must not interrupt navigation, a sign-out, or a modal.
                if (item != null && StillHere()) Navigate(item);
            }

            void Error(ApiError error)
            {
                Failed(error, true);
                if (fromToast && StillHere()) UIRouter.Open("Notification");
            }
            StartCoroutine(item == null ? NotificationApi.ReadAll(Done, Error) :
                NotificationApi.Read(item.notificationId, Done, Error));
        }

        private void Navigate(Entry item)
        {
            string route = NotificationDisplay.Target(item);
            if (route == null)
            {
                if (view == null) UIRouter.Open("Notification");
                return;
            }
            if (!UIRouter.OpenLinked(route))
                view?.Draw(entries, unread, next > 0, "연결된 화면을 열 수 없어요.", false);
        }

        private void Failed(ApiError error, bool requested)
        {
            loading = writing = false;
            pollAt = Time.unscaledTime + PollSeconds;
            if (requested || !ready)
                view?.Draw(ready ? entries : null, unread, next > 0,
                    error?.message ?? "알림을 확인할 수 없어요. 다시 시도해 주세요.", false);
        }
    }
}
