using System;
using System.Collections.Generic;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.UI;

namespace MusicTycoon.Core.Telemetry
{
    /// <summary>
    /// Tells the server how the game is used (POST /api/v1/telemetry), for the operations console: which screen is open
    /// and for how long, buttons, failed calls, exceptions and frame rate. Never anything the player typed.
    /// It watches from outside: the router, the Hub and the button factory. A screen that covers them says so with
    /// <see cref="Cover"/>. It may lose events, but it never shows an error and never slows the game down.
    /// </summary>
    public sealed class PlayTracker : MonoBehaviour
    {
        [Serializable]
        private sealed class Event
        {
            public int seq;
            public long ago;
            public string kind, name, prev;
            public int ms;
            public double value;
            public int extra;
            public string detail;
            [NonSerialized] public DateTime at;
            [NonSerialized] public Stretch stretch;
        }

        [Serializable]
        private sealed class Report
        {
            public string session;
            public long playMs;
            public bool foreground;
            public string screen, device, os;
            public Event[] events;
        }

        /// <summary>One stretch of play. Coming back within half an hour continues it.</summary>
        private sealed class Stretch
        {
            public readonly string Key = Guid.NewGuid().ToString("N");
            public int Seq;
            public double PlayMs;
            public string Screen = "";
            public bool Foreground = true;
        }

        private const string OpenKey = "musictycoon.openSession";
        private const int BatchSize = 60, QueueLimit = 400, ExceptionsPerSession = 20;
        private const float SendEvery = 15, ReportAtLeastEvery = 30, LongestWait = 120;
        private const float SampleAfter = 5, SampleEvery = 60;
        private static readonly TimeSpan SameSession = TimeSpan.FromMinutes(30);

        private static PlayTracker instance;
        private static readonly List<(string screen, GameObject view)> covers = new();

        private readonly List<Event> queue = new();
        private Stretch stretch;
        private string crashed;
        private bool sending, launched;
        private float nextSend, waitAfterFailure, lastSent;
        private DateTime screenSince, pausedAt;
        private int exceptions;
        private string lastException;
        private int guideStep;
        private DateTime guideSince;

        // Frames since the last PERF event, and calls since the last NET event.
        private int frames;
        private float frameTime, longestFrame;
        private bool skipFrame = true;
        private int calls;
        private double callMs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (GameSession.Offline || instance != null) return;
            var go = new GameObject("Play tracker");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PlayTracker>();
        }

        /// <summary>A full-screen view outside the router (login, reward, ending) is open until it is destroyed.</summary>
        internal static void Cover(string screen, GameObject view)
        {
            if (!GameSession.Offline) covers.Add((screen, view));
        }

        /// <summary>The first-release guide reached a step (1 to 7).</summary>
        internal static void Guide(int step)
        {
            if (instance == null || step <= 0 || step == instance.guideStep) return;
            var now = DateTime.UtcNow;
            instance.Add("GUIDE", step.ToString(), instance.guideStep > 0 ? instance.guideStep.ToString() : "",
                instance.guideStep > 0 ? Ms(now - instance.guideSince) : 0);
            (instance.guideStep, instance.guideSince) = (step, now);
        }

        private void OnEnable()
        {
            Ui.Clicked += OnClick;
            ApiClient.Answered += OnAnswer;
            Application.logMessageReceived += OnLog;
            GameSession.SignedOut += Restart;
            // Still set when the game starts: the last run ended without a pause or a quit, so it crashed or was killed.
            crashed = PlayerPrefs.GetString(OpenKey, "");
            Begin();
            if (crashed.Length == 32) Add("CRASH", "", "", detail: crashed);
        }

        private void OnDisable()
        {
            Ui.Clicked -= OnClick;
            ApiClient.Answered -= OnAnswer;
            Application.logMessageReceived -= OnLog;
            GameSession.SignedOut -= Restart;
        }

        private void Begin()
        {
            stretch = new Stretch();
            exceptions = guideStep = 0;
            lastException = null;
            MarkOpen(true);
        }

        /// <summary>Another account may follow on this device, so nothing of it may join this session.</summary>
        private void Restart()
        {
            queue.Clear();
            Begin();
        }

        private void MarkOpen(bool open)
        {
            if (open) PlayerPrefs.SetString(OpenKey, stretch.Key);
            else PlayerPrefs.DeleteKey(OpenKey);
            PlayerPrefs.Save();
        }

        private static string CurrentScreen()
        {
            for (int i = covers.Count - 1; i >= 0; i--)
            {
                if (covers[i].view != null) return covers[i].screen;
                covers.RemoveAt(i);
            }
            return UIRouter.Top?.Id ?? AgencyHub.ScreenId ?? "";
        }

        private void LateUpdate()
        {
            float frame = Time.unscaledDeltaTime;
            if (skipFrame) skipFrame = false;
            else
            {
                stretch.PlayMs += Mathf.Min(frame, 1) * 1000;
                frames++;
                frameTime += frame;
                longestFrame = Mathf.Max(longestFrame, frame);
            }

            string screen = CurrentScreen();
            if (screen.Length > 0 && screen != stretch.Screen) Moved(screen);
            else if (frameTime >= SampleEvery) Sample();

            if (!sending && GameSession.IsLoggedIn && Time.unscaledTime >= nextSend
                && (queue.Count > 0 || Time.unscaledTime - lastSent >= ReportAtLeastEvery)) Send();
        }

        private void Moved(string screen)
        {
            var now = DateTime.UtcNow;
            string left = stretch.Screen;
            if (!launched) Add("START", "", "", (int)(Time.realtimeSinceStartup * 1000));
            else if (frameTime >= SampleAfter) Sample();
            launched = true;
            (frames, frameTime, longestFrame) = (0, 0, 0);
            Add("SCREEN", screen, left, left.Length > 0 ? Ms(now - screenSince) : 0);
            stretch.Screen = screen;
            screenSince = now;
        }

        private void Sample()
        {
            if (frames > 0)
                Add("PERF", stretch.Screen, "", (int)(longestFrame * 1000), Math.Round(frames / frameTime, 1),
                    (int)(Profiler.GetTotalAllocatedMemoryLong() >> 20));
            (frames, frameTime, longestFrame) = (0, 0, 0);
        }

        private void OnClick(Button button)
        {
            if (button == null) return;
            // Captions of rows and cards can hold names the players chose. A button's own face holds only ours.
            var face = button.transform.Find("Face");
            var caption = face != null ? button.GetComponentInChildren<Text>() : null;
            Add("TAP", WithoutDigits(button.name), stretch.Screen, detail: caption != null ? WithoutDigits(caption.text) : "");
        }

        private void OnAnswer(string method, string path, long status, double ms, string code)
        {
            // Asking for an agency or a recording that does not exist yet is how the game finds out: not a failure.
            if ((status >= 200 && status < 300) || code == "NO_AGENCY" || code == "NO_PRODUCTION")
            {
                calls++;
                callMs += ms;
                return;
            }
            int query = path.IndexOf('?');
            if (query >= 0) path = path.Substring(0, query);
            Add("API_ERROR", method + " /" + WithoutIds(path.TrimStart('/')), stretch.Screen, (int)ms, status, detail: code);
        }

        private void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception || exceptions >= ExceptionsPerSession) return;
            string name = message?.Split('\n')[0] ?? "";
            if (name == lastException) return; // an exception in Update comes back every frame
            lastException = name;
            exceptions++;
            Add("EXCEPTION", name, stretch.Screen, detail: stack);
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                pausedAt = DateTime.UtcNow;
                if (frameTime >= SampleAfter) Sample();
                Add("PAUSE", "", stretch.Screen);
                stretch.Foreground = false;
                MarkOpen(false);
                if (GameSession.IsLoggedIn && !sending) Send();
                return;
            }
            (frames, frameTime, longestFrame, skipFrame) = (0, 0, 0, true);
            if (pausedAt == default) return; // Unity also calls this once at the start
            if (DateTime.UtcNow - pausedAt > SameSession) Begin();
            else
            {
                stretch.Foreground = true;
                Add("RESUME", "", stretch.Screen, Ms(DateTime.UtcNow - pausedAt));
                MarkOpen(true);
            }
            nextSend = 0;
        }

        private void OnApplicationQuit()
        {
            Add("END", "", stretch.Screen);
            stretch.Foreground = false;
            MarkOpen(false);
            if (GameSession.IsLoggedIn && !sending) Send();
        }

        private void Add(string kind, string name, string prev, int ms = 0, double value = 0, int extra = 0, string detail = "")
        {
            if (queue.Count >= QueueLimit) return; // offline for long: the start of the story is worth more than its end
            queue.Add(new Event
            {
                seq = ++stretch.Seq, at = DateTime.UtcNow, stretch = stretch, kind = kind, name = Cut(name, 120), prev = Cut(prev, 40),
                ms = Mathf.Max(0, ms), value = value, extra = extra, detail = Cut(detail, 1500)
            });
        }

        private void Send()
        {
            if (calls > 0)
            {
                Add("NET", "api", stretch.Screen, (int)(callMs / calls), calls);
                (calls, callMs) = (0, 0);
            }
            // Events from before a long break still belong to the session they happened in.
            var of = queue.Count > 0 ? queue[0].stretch : stretch;
            int count = 0;
            while (count < queue.Count && count < BatchSize && queue[count].stretch == of) count++;
            var batch = queue.GetRange(0, count).ToArray();
            var now = DateTime.UtcNow;
            foreach (var e in batch) e.ago = Math.Max(0, Math.Min(86_400_000, (long)(now - e.at).TotalMilliseconds));

            sending = true;
            lastSent = Time.unscaledTime;
            int version = GameSession.Version;
            StartCoroutine(ApiClient.Report("api/v1/telemetry", new Report
            {
                session = of.Key, playMs = (long)of.PlayMs, foreground = of.Foreground, screen = of.Screen,
                device = SystemInfo.deviceModel, os = SystemInfo.operatingSystem, events = batch
            }, status => Sent(batch, status, version)));
        }

        private void Sent(Event[] batch, long status, int version)
        {
            sending = false;
            bool stored = status >= 200 && status < 300;
            // A report the server will never take must not block the ones behind it. After 401 the token is renewed elsewhere.
            bool refused = status >= 400 && status < 500 && status != 401 && status != 429;
            if (stored || refused)
                foreach (var e in batch) queue.Remove(e);
            waitAfterFailure = stored ? 0 : Mathf.Min(LongestWait, Mathf.Max(SendEvery, waitAfterFailure * 2));
            nextSend = Time.unscaledTime + (stored ? queue.Count >= BatchSize ? 1 : SendEvery : waitAfterFailure);
            if (version != GameSession.Version && status == 401) nextSend = Time.unscaledTime + 1;
        }

        private static int Ms(TimeSpan span) => (int)Math.Max(0, Math.Min(int.MaxValue, span.TotalMilliseconds));

        private static string Cut(string text, int length) =>
            string.IsNullOrEmpty(text) ? "" : text.Length <= length ? text : text.Substring(0, length);

        /// <summary>"Artist 12" and "Artist 7" are the same button; "1,200" is a price.</summary>
        private static string WithoutDigits(string text)
        {
            var kept = new System.Text.StringBuilder();
            foreach (char c in text ?? "")
                if (!char.IsDigit(c) && c != ',' && c != '\n') kept.Append(c);
            return Cut(kept.ToString().Trim(), 60);
        }

        /// <summary>productions/15/release → productions/{id}/release</summary>
        private static string WithoutIds(string path)
        {
            var parts = path.Split('/');
            for (int i = 0; i < parts.Length; i++)
                if (long.TryParse(parts[i], out _)) parts[i] = "{id}";
            return string.Join("/", parts);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            instance = null;
            covers.Clear();
        }
    }
}
