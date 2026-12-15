using System;
using System.Collections.Generic;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Gig;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Training;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    internal sealed class HubRoomInfo
    {
        private readonly RectTransform panel, line, studio, retry;
        private readonly Image symbol;
        private readonly Text heading, value, booth, message;
        private readonly List<TrainingRow> rows = new();
        private readonly List<RectTransform> portraits = new();
        private readonly HashSet<long> participants = new();
        private HubActivity nextGig;
        private double trainingAt, gigAt;
        private long lastSecond = -1;
        private int visible;

        internal HubRoomInfo(Transform parent, UnityAction onRetry)
        {
            panel = Ui.Card(parent, "Room info");
            line = Ui.Fill(Ui.Node(panel, "Summary"));
            symbol = Ui.Icon(line, "users", 30, Theme.Teal);
            heading = Ui.Label(line, "", 24, Theme.Ink);
            value = Ui.Label(line, "", 24, Theme.Teal, true, TextAnchor.MiddleRight);
            retry = (RectTransform)Ui.Button(line, "Room retry", ButtonKind.Secondary, "다시 확인",
                click: onRetry, height: 76).transform;
            studio = Ui.Fill(Ui.Node(panel, "Booths"));
            var label = Ui.Label(studio, "녹음 부스", 20, Theme.Muted, false, TextAnchor.MiddleRight);
            Ui.Fill(label.rectTransform, 0, 16, 16, 60);
            booth = Ui.Label(studio, "", 24, Theme.Teal, true, TextAnchor.MiddleRight);
            Ui.Fill(booth.rectTransform, 0, 51, 16, 16);
            message = Ui.Label(studio, "", 22, Theme.Ink);
            Ui.Fill(message.rectTransform, 18, 0, 170);
        }

        private void Show(RectTransform content, int count = 0)
        {
            nextGig = null;
            lastSecond = -1;
            visible = count;
            line.gameObject.SetActive(content == line);
            studio.gameObject.SetActive(content == studio);
            retry.gameObject.SetActive(false);
            for (int i = 0; i < rows.Count; i++) rows[i].Root.gameObject.SetActive(i < count);
        }

        internal void Line(string icon, string text, string amount = "", bool full = false)
        {
            Show(line);
            symbol.sprite = Resources.Load<Sprite>("Icons/ic_" + icon);
            heading.text = text;
            value.text = amount;
            value.color = full ? Theme.Coral : Theme.Teal;
        }

        internal void Status(bool preview, bool failed)
        {
            Line(failed ? "alert" : "info", preview ? "미리보기" : failed ? "불러오지 못했어요" : "확인 중…");
            retry.gameObject.SetActive(failed && !preview);
        }

        internal void Lounge(HubHudSnapshot hud)
        {
            Line("briefcase", "진행 중인 일감이 없어요");
            foreach (var job in hud.Activities)
                if (job?.kind == "GIG" && !job.done && (nextGig == null || job.remainingSeconds < nextGig.remainingSeconds))
                    nextGig = job;
            if (nextGig == null) return;
            gigAt = hud.ReceivedAt;
            heading.text = "일감 나간 사람";
            Tick();
        }

        internal void SetParticipants(ProductionApi.Current current)
        {
            participants.Clear();
            int count = 0;
            if (current?.slots != null)
                foreach (var slot in current.slots)
                {
                    if (!participants.Add(slot.artistId)) continue;
                    if (count == portraits.Count) portraits.Add(Ui.Node(studio, "Participant"));
                    var cell = portraits[count];
                    cell.gameObject.SetActive(true);
                    if (cell.name != slot.artistName)
                    {
                        for (int j = cell.childCount - 1; j >= 0; j--)
                        {
                            var child = cell.GetChild(j);
                            child.gameObject.SetActive(false);
                            if (Application.isPlaying) UnityEngine.Object.Destroy(child.gameObject);
                            else UnityEngine.Object.DestroyImmediate(child.gameObject);
                        }
                        cell.name = slot.artistName;
                        var portrait = Ui.Portrait(cell, Portraits.Find(slot.artistName), 14);
                        Ui.Place(portrait, 8, 0, 54, 62);
                        var name = Ui.Label(cell, slot.artistName, 20, Theme.Ink, false, TextAnchor.MiddleCenter);
                        Ui.Place(name.rectTransform, 0, 62, 70, 32);
                    }
                    Ui.Place(cell, 8 + count * 70, 12, 70, 94);
                    if (++count == 4) break;
                }
            for (int i = count; i < portraits.Count; i++) portraits[i].gameObject.SetActive(false);
        }

        internal void Studio(GigApi.Board data, bool busy, bool hasTrack)
        {
            Show(studio);
            booth.text = $"{data.occupiedBooths} / {data.boothCapacity}" + (busy ? " 사용 중" : "");
            message.text = hasTrack ? "" : busy ? "녹음실을 쓰고 있어요" : "새 곡을 만들어 보세요";
        }

        internal void SetTraining(TrainingApi.Board board)
        {
            trainingAt = Time.realtimeSinceStartupAsDouble;
            for (int i = 0; i < board.active.Length; i++)
            {
                if (i == rows.Count) rows.Add(new TrainingRow(panel, i));
                rows[i].Set(board.active[i], board.durationSeconds);
            }
        }

        internal void Practice(int count)
        {
            Show(null, count);
            Tick();
        }

        internal void Tick()
        {
            if (nextGig == null && visible == 0) return;
            long elapsed = (long)Math.Max(0, Time.realtimeSinceStartupAsDouble - (nextGig == null ? trainingAt : gigAt));
            if (elapsed == lastSecond) return;
            lastSecond = elapsed;
            if (nextGig != null)
                value.text = $"{nextGig.artistName} {Clock(nextGig.remainingSeconds - elapsed)}";
            for (int i = 0; i < visible; i++) rows[i].Tick(elapsed);
        }

        private static string Clock(long s) => s <= 0 ? "확인 중" : s >= 3600
            ? $"{s / 3600}:{s / 60 % 60:00}:{s % 60:00}" : $"{s / 60:00}:{s % 60:00}";

        internal void Arrange(float width, float bottom, bool columns)
        {
            bool error = retry.gameObject.activeSelf;
            int lines = columns ? (visible + 1) / 2 : visible;
            float h = visible > 0 ? 82 * lines - 6 : studio.gameObject.activeSelf ? 117 : error ? 82 : 62;
            Ui.Place(panel, 20, bottom - h, width, h);
            Ui.Place(symbol.rectTransform, 16, (h - 30) / 2, 30, 30);
            Ui.Place(heading.rectTransform, 58, 0, width - 70 - (error ? 148 : 0), h);
            Ui.Place(value.rectTransform, 0, 0, width - 16, h);
            Ui.Place(retry, width - 148, 3, 144, 76);
            float cell = columns ? width / 2 : width;
            for (int i = 0; i < visible; i++)
                rows[i].Place(columns ? i % 2 * cell : 0, (columns ? i / 2 : i) * 82, cell);
        }

        private sealed class TrainingRow
        {
            internal readonly RectTransform Root;
            private readonly Text label, time;
            private readonly RectTransform bar;
            private TrainingApi.Active item;
            private int duration;

            internal TrainingRow(RectTransform parent, int index)
            {
                Root = Ui.Node(parent, "Training member " + index);
                HubRoomView.MakeTarget(Root, () => TrainingScreen.OpenFor(item.artistId));
                Ui.Place(Ui.Icon(Root, "train", 32, Theme.Teal).rectTransform, 14, 20, 32, 32);
                label = Ui.Label(Root, "", 24, Theme.Ink, true);
                Ui.Fill(label.rectTransform, 58, 4, 118, 24);
                time = Ui.Label(Root, "", 24, Theme.Teal, true, TextAnchor.MiddleRight);
                Ui.Fill(time.rectTransform, 0, 0, 16);
                var track = Ui.Bar(Root, 0, Theme.Teal, 8).rectTransform;
                Ui.Fill(track, 58, 53, 122, 15);
                bar = (RectTransform)track.GetChild(0);
            }

            internal void Set(TrainingApi.Active active, int seconds)
            {
                item = active;
                duration = Math.Max(1, seconds);
            }

            internal void Place(float x, float y, float w)
            {
                Ui.Place(Root, x, y, w, 76);
                label.fontSize = w < 400 ? 20 : 24;
                label.text = $"{item.artistName} · {item.sessionName}" + (w < 400 ? "" : " 훈련");
            }

            internal void Tick(long elapsed)
            {
                long left = item.remainingSeconds - elapsed;
                time.text = Clock(left);
                bar.anchorMax = new Vector2(Mathf.Clamp(1 - (float)left / duration, .02f, 1), 1);
            }
        }
    }
}
