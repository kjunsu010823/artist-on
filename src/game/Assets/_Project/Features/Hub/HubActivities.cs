using System;
using System.Linq;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    // Room signs and list rows use one snapshot clock. A local countdown never settles a job.
    internal sealed class HubActivities
    {
        private readonly RectTransform card;
        private readonly Text idle, more;
        private readonly Row[] rows = new Row[3];
        private readonly Sign[] signs = new Sign[4];
        private readonly RectTransform[] meter = new RectTransform[7];
        private HubActivity[] jobs = Array.Empty<HubActivity>();
        private double receivedAt = -1;
        private long lastTick;
        private bool recording, requested;
        private int artistCount, capacity;
        internal float Height => jobs.Length >= 3 ? 270 : 226;

        internal HubActivities(RectTransform parent, Action<HubRoomId> open)
        {
            card = Ui.Card(parent, "Activities");
            Ui.Line(card, "진행 중", 20, Theme.Muted, 17, 7, 120, 32, true);
            more = Ui.Label(card, "", 20, Theme.Teal, true, TextAnchor.MiddleRight);
            idle = Ui.Label(card, "지금은 모두 쉬고 있어요", 20, Theme.Muted, false, TextAnchor.MiddleCenter);
            Ui.Fill(idle.rectTransform, 8, 15, 8, 0);
            for (int i = 0; i < rows.Length; i++) rows[i] = new Row(card, i, open);
        }

        internal void AddRoom(RectTransform room, HubRoomId id, string name)
        {
            signs[(int)id] = new Sign(room, name, Icon(id));
            if (id != HubRoomId.Studio) return;
            for (int i = 0; i < meter.Length; i++)
                meter[i] = Ui.Shape(room, "Recording meter", Shapes.Fill(3), Theme.Teal).rectTransform;
        }

        internal void ArrangeRoom(HubRoomId id, float w, float h)
        {
            signs[(int)id].Arrange(w, h);
            if (id != HubRoomId.Studio) return;
            for (int i = 0; i < meter.Length; i++)
            {
                Ui.Place(meter[i], w * .5f - 38 + 11 * i, h * .25f, 7, 20);
                meter[i].pivot = new Vector2(.5f, 0);
            }
        }

        internal void Arrange(float x, float y, float w)
        {
            Ui.Place(card, x, y, w, Height);
            Ui.Place(more, w - 96, 7, 78, 32);
            for (int i = 0; i < rows.Length; i++) rows[i].Arrange(i, w);
        }

        internal bool Refresh(HubHudSnapshot? snapshot, bool visible)
        {
            var data = snapshot?.Activities;
            bool rosterChanged = artistCount != (snapshot?.ArtistCount ?? -1) ||
                jobs.Length != (data?.Length ?? 0);
            card.gameObject.SetActive(visible && data != null);
            if ((snapshot?.ReceivedAt ?? -1) != receivedAt)
            {
                receivedAt = snapshot?.ReceivedAt ?? -1;
                requested = false;
                jobs = data?.Where(a => a?.kind is "PRODUCTION" or "TRAINING" or "GIG")
                    .OrderBy(a => a.done ? 0 : a.remainingSeconds).ToArray() ?? Array.Empty<HubActivity>();
                for (int i = 0; i < rows.Length; i++) rows[i].Bind(i < jobs.Length ? jobs[i] : null);
                idle.gameObject.SetActive(jobs.Length == 0);
                more.text = jobs.Length > 3 ? $"+{jobs.Length - 3}" : "";
                artistCount = snapshot?.ArtistCount ?? -1;
                capacity = snapshot?.ArtistCapacity ?? 0;
            }
            lastTick = -1;
            UpdateTimes(Elapsed);
            return rosterChanged;
        }

        private long Elapsed => (long)Math.Max(0, Time.realtimeSinceStartupAsDouble - receivedAt);

        // Ask for authoritative completion once at each countdown boundary.
        internal bool Tick()
        {
            if (recording)
                for (int i = 0; i < meter.Length; i++)
                    meter[i].localScale = new Vector3(1, 1 + .6f * Mathf.Sin(i * 1.7f + Time.unscaledTime * 7), 1);
            if (jobs.Length == 0 || lastTick == Elapsed) return false;
            lastTick = Elapsed;
            UpdateTimes(lastTick);
            if (requested) return false;
            foreach (var job in jobs)
            {
                if (job.done || job.remainingSeconds <= 0 || job.remainingSeconds > lastTick) continue;
                requested = true;
                return true;
            }
            return false;
        }

        private void UpdateTimes(long elapsed)
        {
            int trainees = 0, gigs = 0;
            bool trained = false, paid = false, recorded = false;
            string studio = "";
            recording = false;
            for (int i = 0; i < jobs.Length; i++)
            {
                var job = jobs[i];
                long left = Math.Max(0, job.remainingSeconds - elapsed);
                if (i < rows.Length) rows[i].Show(job, left);
                switch (job.kind)
                {
                    case "PRODUCTION":
                        recorded = job.done;
                        recording = !recorded && left > 0;
                        studio = recording ? "녹음 중 " + TimeLeft(left) : "확인 중";
                        break;
                    case "GIG": gigs++; paid |= job.done; break;
                    case "TRAINING": trainees++; trained |= job.done; break;
                }
            }
            foreach (var bar in meter) bar.gameObject.SetActive(recording);
            signs[(int)HubRoomId.Studio].Set(studio, recorded);
            signs[(int)HubRoomId.Office].Set(capacity > 0 && artistCount >= 0 ? $"명단 {artistCount}/{capacity}" : "");
            signs[(int)HubRoomId.Practice].Set(trainees > 0 ? $"훈련 {trainees}명" : "", trained);
            signs[(int)HubRoomId.Lounge].Set(gigs > 0 ? $"일감 {gigs}명" : "", paid);
        }

        private static string TimeLeft(long s) => s >= 3600 ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" :
            $"{s / 60:00}:{s % 60:00}";

        private static string Icon(HubRoomId id) => id switch
        {
            HubRoomId.Studio => "mic", HubRoomId.Office => "userplus",
            HubRoomId.Lounge => "briefcase", _ => "train"
        };

        private sealed class Row
        {
            private readonly RectTransform root, track, bar;
            private readonly Text title, clock;
            private readonly Image icon;
            private HubRoomId room;

            internal Row(Transform parent, int index, Action<HubRoomId> open)
            {
                root = Ui.Node(parent, "Activity " + index);
                Ui.Touch(root, () => open(room));
                icon = Ui.Icon(root, "mic", 25, Theme.Teal, 15, 22);
                title = Ui.Shrink(Ui.Label(root, "", 22, Theme.Ink, true), 20);
                clock = Ui.Label(root, "", 20, Theme.Muted, false, TextAnchor.MiddleRight);
                track = Ui.Shape(root, "Track", Shapes.Fill(4), Theme.Track).rectTransform;
                bar = Ui.Fill(Ui.Shape(track, "Elapsed", Shapes.Fill(4), Theme.Teal).rectTransform);
            }

            internal void Bind(HubActivity job)
            {
                root.gameObject.SetActive(job != null);
                if (job == null) return;
                room = job.kind switch
                {
                    "PRODUCTION" => HubRoomId.Studio, "GIG" => HubRoomId.Lounge, _ => HubRoomId.Practice
                };
                icon.sprite = Resources.Load<Sprite>("Icons/ic_" + Icon(room));
                string subject = job.kind == "PRODUCTION" ? job.title + " 녹음" :
                    job.artistName + " " + job.title + (job.kind == "TRAINING" && job.title?.EndsWith("훈련") != true ? " 훈련" : "");
                title.text = subject;
            }

            internal void Arrange(int i, float w)
            {
                Ui.Place(root, 0, 39 + i * 76, w, 76);
                Ui.Place(title, 49, 0, w - 135, 50);
                Ui.Place(clock, w - 102, 7, 85, 36);
                Ui.Place(track, 49, 56, w - 66, 8);
            }

            internal void Show(HubActivity job, long left)
            {
                clock.text = job.done ? "완료" : TimeLeft(left);
                clock.color = job.done ? Theme.Amber : Theme.Muted;
                bar.anchorMax = new Vector2(job.done ? 1 : Mathf.Clamp01(1 - left / (float)Math.Max(1, job.totalSeconds)), 1);
            }
        }

        private sealed class Sign
        {
            private readonly RectTransform root;
            private readonly Text label;
            private float width, height;
            private readonly string name;

            internal Sign(Transform room, string name, string icon)
            {
                this.name = name;
                root = Ui.Shape(room, "Room sign", Shapes.Fill(16), Theme.Alpha(Theme.Bg, .91f)).rectTransform;
                Ui.Fill(Ui.Shape(root, "Rim", Shapes.Ring(16, 1.5f), Theme.LineStrong).rectTransform);
                Ui.Icon(root, icon, 22, Theme.Ink, 13, 13);
                label = Ui.Label(root, name, 20, Theme.Ink, true);
                label.supportRichText = true;
                Ui.Fill(label.rectTransform, 42, 0, 9, 0);
            }

            internal void Set(string status, bool done = false)
            {
                string text = done ? name + "  <color=#" + ColorUtility.ToHtmlStringRGB(Theme.Amber) + ">완료</color>" :
                    status.Length > 0 ? name + "  <color=#" + ColorUtility.ToHtmlStringRGB(Theme.Teal) + ">" + status + "</color>" : name;
                if (label.text == text) return;
                label.text = text;
                if (width > 0) Arrange(width, height);
            }

            internal void Arrange(float w, float h)
            {
                width = w;
                height = h;
                float tag = Mathf.Min(w - 6, Mathf.Ceil(label.preferredWidth) + 57);
                Ui.Place(root, 6, h - 55, tag, 48);
            }
        }
    }
}
