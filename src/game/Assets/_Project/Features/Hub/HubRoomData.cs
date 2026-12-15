using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    // The HUD has activity names, but no member IDs, booth counts or recording slots.
    internal sealed class HubRoomData
    {
        private const int PollSeconds = 15;
        private readonly AgencyHub owner;
        private readonly HubRoomView view;
        private HubRoomId? room;
        private Coroutine loading;
        private int version, revision;
        private double pollAt, expiresAt, checkedHudAt;

        internal HubRoomData(AgencyHub owner, HubRoomView view)
        {
            this.owner = owner;
            this.view = view;
        }

        private bool CanRead => Application.isPlaying && owner != null && owner.isActiveAndEnabled &&
            UIRouter.Top == null && GameSession.IsLoggedIn && GameSession.HasAgency &&
            !HubReadClient.IsPreviewSession;

        internal void Enter(HubRoomId id)
        {
            Leave();
            if (!CanRead) return;
            room = id;
            version = GameSession.Version;
            view.BeginLoad();
            loading = owner.StartCoroutine(Read(id, revision));
        }

        internal void Leave()
        {
            revision++;
            room = null;
            if (loading != null && owner != null) owner.StopCoroutine(loading);
            loading = null;
        }

        internal void Tick()
        {
            if (!room.HasValue) return;
            if (!CanRead) { Leave(); return; }
            if (version != GameSession.Version) { Enter(room.Value); return; }
            if (loading != null) return;

            double now = Time.realtimeSinceStartupAsDouble;
            // Training reads list artists on jobs but only the HUD gives their end times.
            if (room == HubRoomId.Lounge && HubHudState.Current is HubHudSnapshot hud &&
                hud.Activities != null && checkedHudAt != hud.ReceivedAt)
            {
                checkedHudAt = hud.ReceivedAt;
                foreach (var job in hud.Activities)
                    if (job?.kind == "GIG" && !job.done && hud.ReceivedAt + job.remainingSeconds > now)
                        expiresAt = Math.Min(expiresAt, hud.ReceivedAt + job.remainingSeconds);
            }

            if (now >= expiresAt)
            {
                // Do not mark an artist or booth free until the server confirms it.
                owner.GetComponent<HubHudSync>()?.RefreshSoon();
                Enter(room.Value);
            }
            else if (now >= pollAt)
                loading = owner.StartCoroutine(Read(room.Value, revision));
        }

        private bool Current(int request) => request == revision && version == GameSession.Version && CanRead;

        private IEnumerator Read(HubRoomId id, int request)
        {
            HubRecruitCandidate[] candidates = null;
            TrainingApi.Board training = null;
            ProductionApi.Current recording = null;
            GigApi.Board gigs = null;
            bool noProduction = false;
            double recordedAt = 0;
            if (id == HubRoomId.Office)
                yield return HubReadClient.GetRecruitCandidates(data => candidates = data, _ => { });
            else if (id == HubRoomId.Studio)
            {
                yield return ProductionApi.GetCurrent(data => recording = data,
                    error => noProduction = error?.code == "NO_PRODUCTION");
                if (!Current(request)) yield break;
                recordedAt = Time.realtimeSinceStartupAsDouble;
                if (noProduction || Valid(recording))
                    yield return GigApi.Get(data => gigs = data, _ => { });
            }
            else
                yield return TrainingApi.Get(data => training = data, _ => { });

            if (!Current(request)) yield break;
            loading = null;
            double now = Time.realtimeSinceStartupAsDouble;
            pollAt = now + PollSeconds;
            expiresAt = double.PositiveInfinity;
            checkedHudAt = -1;
            if (candidates != null)
                view.ApplyCandidates(candidates.Length);
            else if (gigs?.Valid == true)
            {
                // Publish both reads together so a failed request never implies an empty studio.
                if (recording?.status == "IN_PROGRESS") expiresAt = recordedAt + recording.secondsLeft;
                foreach (var job in gigs.active)
                    if (job.usesBooth) expiresAt = Math.Min(expiresAt, now + Math.Max(1, job.remainingSeconds));
                view.ApplyRecording(recording);
                view.ApplyGigs(gigs);
            }
            else if (Valid(training))
            {
                foreach (var item in training.active)
                    expiresAt = Math.Min(expiresAt, now + Math.Max(1, item.remainingSeconds));
                view.ApplyTraining(training);
            }
            else view.Fail();
        }

        private static bool Valid(TrainingApi.Board data) =>
            data?.artists != null && data.active != null && data.seatCapacity > 0 &&
            !Array.Exists(data.artists, a => a == null || a.id <= 0 || string.IsNullOrWhiteSpace(a.name) ||
                string.IsNullOrEmpty(a.status)) &&
            !Array.Exists(data.active, a => a == null || a.artistId <= 0 || a.remainingSeconds < 0 ||
                string.IsNullOrWhiteSpace(a.artistName));

        private static bool Valid(ProductionApi.Current data) =>
            data != null && data.id > 0 && data.slots is { Length: > 0 } &&
            ((data.status == "DONE" && data.secondsLeft == 0) ||
                (data.status == "IN_PROGRESS" && data.secondsLeft > 0)) &&
            !Array.Exists(data.slots, s => s == null || s.artistId <= 0 || string.IsNullOrWhiteSpace(s.artistName));
    }
}
