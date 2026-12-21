#if ARTIST_ON_STAGE
using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        internal bool SoakScene => page == Page.Idle && focusPinned && focusRoom == 2 &&
            !RewardsOpen && a.artists.Count == 4 && a.artists.TrueForAll(person => person.Room == 2);

        internal void SetSoakPlayback(bool play)
        {
            a.noSleep = play;
            a.music.paused = !play;
            if (!play) return;
            Go(Page.Idle);
            SetFocusRoom(2, true);
            world.Refresh();
        }
    }

    // 독립 테스트 패키지 전용이다. 네 구간 모두 같은 곡 위치에서 시작하며 시뮬레이션 진행은 별도로 멈춘다.
    [DefaultExecutionOrder(-300)]
    public sealed class StageSoak : MonoBehaviour
    {
        const int Interval = 15, Phases = 4, StopTemperature = 420;
        static int PhaseSeconds => StageProbe.SoakWindow;
        int touchEvents, keyEvents;
        double heldSince = -1;
        const string Header = "unixMs,elapsed,phase,policy,inPhase,dt,target,frames,renders,appFps,worldFps,maxFrameMs,slow100ms,trackMs,playing,batteryDeciC,level,scale,plugged,status,thermal,width,height";
        static readonly UTF8Encoding Utf8 = new(false);
        static int phase, renders;
        static double phaseStart;
        internal static bool ForceFull => phase == 0 || phase == 3;
        internal static float SecondsInPhase => phaseStart == 0 ? 0 : (float)Math.Max(0, Time.realtimeSinceStartupAsDouble - phaseStart);
        internal static void Rendered(int room, bool idle)
        {
            if (idle && room == 2) renders++;
        }

        AudioSource song;
        ArtistOnApp app;
        StreamWriter output;
        string id, statusPath;
        bool ended, running;
        double ready, origin, previous, previousFrame, maxFrame;
        int firstFrame, samples, slow, width, height;
        int temp, level, scale, plugged, status, thermal;
        int thermalLimit;
        double Elapsed => running ? Time.realtimeSinceStartupAsDouble - origin : 0;

        internal void Arm(ArtistOnApp owner, AudioSource music, long run)
        {
            app = owner;
            song = music;
            phase = renders = 0;
            phaseStart = 0;
            try
            {
                id = run.ToString(System.Globalization.CultureInfo.InvariantCulture);
                string stem = Path.Combine(Application.persistentDataPath, "soak-" + id);
                output = new StreamWriter(new FileStream(stem + ".csv", FileMode.CreateNew,
                    FileAccess.Write, FileShare.Read), Utf8) { AutoFlush = true };
                output.WriteLine(Header);
                statusPath = stem + ".status";
                if (song == null || song.clip == null) { Stop("clip"); return; }
                song.mute = true;
                song.loop = true;
                if (song.clip.loadState == AudioDataLoadState.Unloaded) song.clip.LoadAudioData();
                ready = Time.realtimeSinceStartupAsDouble + StageProbe.Wait;
                Publish("warmup", "none");
            }
            catch (Exception error) { Failed(error); }
        }

        void Sense()
        {
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var filter = new AndroidJavaObject("android.content.IntentFilter", "android.intent.action.BATTERY_CHANGED");
            // 빈 리시버의 시그니처를 명시하고 시스템의 최근 배터리 브로드캐스트만 읽는다. 상시 리스너는 등록하지 않는다.
            var method = AndroidJNI.GetMethodID(activity.GetRawClass(), "registerReceiver",
                "(Landroid/content/BroadcastReceiver;Landroid/content/IntentFilter;)Landroid/content/Intent;");
            using var battery = activity.Call<AndroidJavaObject>(method, null, filter);
            int Extra(string key) => battery.Call<int>("getIntExtra", key, -1);
            temp = Extra("temperature");
            level = Extra("level");
            scale = Extra("scale");
            plugged = Extra("plugged");
            status = Extra("status");
            thermal = -1;
            using var version = new AndroidJavaClass("android.os.Build$VERSION");
            if (version.GetStatic<int>("SDK_INT") >= 29)
            {
                using var constants = new AndroidJavaClass("android.os.PowerManager");
                thermalLimit = constants.GetStatic<int>("THERMAL_STATUS_SEVERE");
                using var power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                thermal = power.Call<int>("getCurrentThermalStatus");
            }
        }

        bool TooHot()
        {
            if (temp >= StopTemperature) Stop("battery_limit");
            else if (thermalLimit > 0 && thermal >= thermalLimit) Stop("thermal_severe");
            else if (temp == -1 && thermal < 0) Stop("no_sensors");
            return ended;
        }

        void StartPhase(double now)
        {
            phaseStart = now;
            song.timeSamples = 60 * song.clip.frequency;
            if (!song.isPlaying) song.Play();
        }

        void Update()
        {
            if (ended || app == null) return;
            try { Tick(); }
            catch (Exception error) { Failed(error); }
        }

        void Tick()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (!Application.isFocused || AudioListener.pause) { Stop("focus"); return; }
            // A transient key event (including a volume key) must not invalidate the whole run.
            // Leave immediately on Back or focus loss. Holding the screen also cancels.
            if (Input.GetKeyDown(KeyCode.Escape)) { Stop("back"); return; }
            if (Input.touchCount > 0 || Input.GetMouseButton(0))
            {
                if (heldSince < 0) { heldSince = now; touchEvents++; }
                if (now - heldSince >= .35) { Stop("hold"); return; }
            }
            else
            {
                heldSince = -1;
                if (Input.anyKeyDown) keyEvents++;
            }
            if (!app.SoakScene) { Stop("scene"); return; }
            if (!running)
            {
                if (now < ready) return;
                if (song.clip.loadState != AudioDataLoadState.Loaded)
                {
                    if (now > ready + 10) Stop("clip_timeout");
                    return;
                }
                Sense();
                if (TooHot()) return;
                app.SetSoakPlayback(true);
                width = Screen.width;
                height = Screen.height;
                origin = previousFrame = now = Time.realtimeSinceStartupAsDouble;
                running = true;
                StartPhase(now);
                Write(now, true);
                Publish("running", "none");
                return;
            }
            if (Screen.width != width || Screen.height != height) { Stop("resize"); return; }
            if (!song.isPlaying || !song.mute || AudioListener.volume > 0) { Stop("audio_state"); return; }
            if (Screen.sleepTimeout != SleepTimeout.NeverSleep) { Stop("sleep_policy"); return; }
            double frameTime = now - previousFrame;
            if (frameTime > .1) slow++;
            maxFrame = Math.Max(maxFrame, frameTime);
            previousFrame = now;
            if (now - origin < (samples + 1) * Interval) return;
            samples++;
            Sense();
            Write(now, false);
            if (TooHot()) return;
            if (samples * Interval >= Phases * PhaseSeconds) { Stop("complete"); return; }
            if (samples * Interval % PhaseSeconds == 0)
            {
                phase++;
                StartPhase(Time.realtimeSinceStartupAsDouble);
            }
            Publish("running", "none");
        }

        void Write(double now, bool first)
        {
            double dt = first ? 0 : now - previous;
            int frames = first ? 0 : Time.frameCount - firstFrame;
            int count = first ? 0 : renders;
            string policy = ForceFull ? "full" : "adaptive";
            double fps = first ? 0 : frames / dt;
            double world = first ? 0 : count / dt;
            double position = song.timeSamples * 1000.0 / song.clip.frequency;
            output.WriteLine(FormattableString.Invariant($"{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()},{now-origin:F4},{phase+1},{policy},{now-phaseStart:F4},{dt:F4},{Application.targetFrameRate},{frames},{count},{fps:F3},{world:F3},{maxFrame*1000:F2},{slow},{position:F2},{(song.isPlaying?1:0)},{temp},{level},{scale},{plugged},{status},{thermal},{width},{height}"));
            firstFrame = Time.frameCount;
            previous = now;
            renders = slow = 0;
            maxFrame = 0;
        }

        void Publish(string state, string reason)
        {
            string message = FormattableString.Invariant($"ON_SOAK run={id} state={state} reason={reason} phase={phase+1} samples={samples} elapsed={Elapsed:F2} batteryDeciC={temp} thermal={thermal} plugged={plugged} window={PhaseSeconds} touches={touchEvents} keys={keyEvents}");
            if (statusPath != null) File.WriteAllText(statusPath, message + "\n", Utf8);
            Debug.Log(message);
        }

        void Failed(Exception error)
        {
            Debug.LogException(error);
            Stop("error_" + error.GetType().Name);
        }

        void Stop(string reason)
        {
            if (ended) return;
            ended = true;
            try
            {
                if (song != null) song.Stop();
                if (app != null) app.SetSoakPlayback(false);
                output?.Dispose();
                Publish(reason == "complete" ? "completed" : "aborted", reason);
            }
            finally
            {
                Screen.sleepTimeout = SleepTimeout.SystemSetting;
                Application.Quit();
            }
        }

        void OnApplicationPause(bool paused) { if (app != null && paused) Stop("pause"); }
        void OnApplicationFocus(bool focused) { if (app != null && !focused) Stop("focus"); }
        void OnApplicationQuit() => Stop("quit");
        void OnDisable() => Stop("disabled");
    }
}
#endif
