#if ARTIST_ON_STAGE && UNITY_ANDROID
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using CompressionLevel = System.IO.Compression.CompressionLevel;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    // Studio의 명시적 QA 실행 경로에서만 동작한다. 이 경로에서는 저장 데이터, 재생 컴포넌트, 다른 방을 생성하지 않는다.
    [DefaultExecutionOrder(-250)]
    internal sealed class StudioSolo : MonoBehaviour
    {
        const string Package = "com.musictycoon.game.artistonstudio";
        const int Width = 1460, Height = 720, Rate = 20, Frames = 160, FilmLevel = 2;
        const int Target = 60;
        const double Seconds = 8, TimeoutSeconds = 160;
        readonly System.Text.StringBuilder poses = new(8192);
        static readonly WorldPerformer[] Nobody = Array.Empty<WorldPerformer>();
        readonly WorldPerformer[] solo = new WorldPerformer[1];
        readonly List<double> intervals = new(600);
        readonly Artist haram = new() { id=0, name=Agency.Names[0], session=0, job=2 };
        enum Phase { Orient, Warm, Measure, Empty, Capture, Done }
        Phase phase;
        string log, archive;
        bool active;
        volatile bool error;
        int width, height, savedSleep, savedRate, began, level, frame, saved;
        double expires, start, last;
        float singing, paused;
        RenderTexture target;
        Texture2D snapshot;
        RainPractice room;
        ZipArchive bundle;

        internal static bool TryLaunch(Transform host)
        {
            if (Application.identifier != Package || !StageProbe.Active || StageProbe.Legacy ||
                StageProbe.Soak || StageProbe.Mix || StageProbe.BudgetTest) return false;
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            string run = intent.Call<string>("getStringExtra","studioSolo");
            if (run == null) return false;
            if (run.Length != 13 || !run.All(c=>c>='0' && c<='9') || intent.Call<bool>("hasExtra","studioSmoke"))
            {
                Application.Quit();
                return true;
            }
            host.gameObject.AddComponent<StudioSolo>().Arm(run);
            return true;
        }

        void Arm(string run)
        {
            string prefix = Path.Combine(Application.persistentDataPath,"studio-solo-"+run);
            log = prefix+".txt";
            archive = prefix+".zip";
            if (File.Exists(log) || File.Exists(archive)) { Application.Quit(); return; }
            savedSleep = Screen.sleepTimeout;
            savedRate = Application.targetFrameRate;
            expires = Time.realtimeSinceStartupAsDouble+TimeoutSeconds;
            active = true;
            Application.logMessageReceivedThreaded += OnLog;
            try
            {
                Note($"START run={run} package={Application.identifier}");
                Screen.sleepTimeout = SleepTimeout.NeverSleep;
                Application.targetFrameRate = Target;
            }
            catch (Exception) { Stop("ABORT startup"); }
        }

        void Note(string text) => File.AppendAllText(log,text+"\n");
        void OnLog(string message,string stack,LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) error = true;
        }

        void Setup()
        {
            width=Screen.width; height=Screen.height;
            target = new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32) { name="Solo rehearsal" };
            if (!target.Create()) throw new InvalidOperationException("target");
            var holder = new GameObject("Studio solo",typeof(RectTransform),typeof(RawImage),typeof(AspectRatioFitter));
            holder.transform.SetParent(transform,false);
            var display = holder.GetComponent<RawImage>();
            display.raycastTarget = false;
            display.texture = target;
            var fit = holder.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = Width/(float)Height;
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            var stage = new GameObject("Solo performer");
            stage.transform.SetParent(transform,false);
            stage.SetActive(false);
            solo[0] = new WorldPerformer(stage.transform,0);
            Note($"DISPLAY width={width} height={height} renderWidth={Width} renderHeight={Height} api={SystemInfo.graphicsDeviceType} target={Target}");
        }

        void Visit()
        {
            if (room != null) room.Dispose();
            room = new RainPractice();
            var actor = solo[0];
            actor.Hide();
            actor.Assign(haram,0,WorldPerformer.Seat(0,0),time:19);
            actor.Assign(haram,2,PracticeLayout.Foot(0),slot:0,time:20);
            if (!actor.Moving || actor.ArtistId!=0 || actor.Room!=2 || !RainPractice.Supports(solo))
                throw new InvalidOperationException("visit");
        }

        void Render(RainPractice practice, WorldPerformer[] people, int lv, float t)
        {
            float beat = (60+t)*95/60;
            if (!practice.Draw(target,people,lv,20+t,beat,SongDynamics.Sample(0,60+t),t<6,default))
                throw new InvalidOperationException("draw");
        }

        void Update()
        {
            if (!active) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (error) { Stop("ABORT unity"); return; }
            if (Input.touchCount>0 || Input.GetMouseButton(0) || Input.anyKeyDown) { Stop("ABORT input"); return; }
            if (now>=expires) { Stop("ABORT timeout"); return; }
            if (phase!=Phase.Orient && (!Application.isFocused || AudioListener.pause)) { Stop("ABORT focus"); return; }
            if (width>0 && (width!=Screen.width || height!=Screen.height)) { Stop("ABORT resize"); return; }
            try { Tick(now); }
            catch (Exception e) { Stop("ABORT "+phase+"-"+e.GetType().Name); }
        }

        void Tick(double now)
        {
            switch (phase)
            {
                case Phase.Orient:
                    if (!Application.isFocused || Screen.width<=Screen.height || Screen.height<1)
                    {
                        if (expires-now<TimeoutSeconds-8) Stop("ABORT orientation");
                        return;
                    }
                    Setup();
                    Visit();
                    start = Time.realtimeSinceStartupAsDouble;
                    phase = Phase.Warm;
                    break;
                case Phase.Warm:
                    Render(room,solo,FilmLevel,0);
                    if (now-start < 1) return;
                    Visit();
                    phase = Phase.Measure;
                    break;
                case Phase.Measure:
                    // 두 Update 사이의 실제 시간으로 프레임을 측정한다. 측정 종료 전에는 이미지 읽기나 파일 기록을 하지 않는다.
                    if (intervals.Count==0) { start=last=now; began=Time.frameCount; }
                    else intervals[intervals.Count-1]=(now-last)*1000;
                    if (now-start >= Seconds)
                    {
                        int n=intervals.Count;
                        if (n<2 || Time.frameCount-began!=n) throw new InvalidOperationException("clock");
                        intervals.Sort();
                        Note(FormattableString.Invariant($"TIMED level={FilmLevel} seconds={now-start:F6} frames={n} renders={n} p95Ms={intervals[(int)Math.Ceiling(.95*n)-1]:F3} maxMs={intervals[n-1]:F3} readbacks=0"));
                        snapshot = new Texture2D(Width,Height,TextureFormat.RGB24,false);
                        bundle = new ZipArchive(new FileStream(archive,FileMode.CreateNew,FileAccess.Write,FileShare.None),ZipArchiveMode.Create);
                        level=1;
                        phase=Phase.Empty;
                        return;
                    }
                    Render(room,solo,FilmLevel,(float)(now-start));
                    last=now;
                    intervals.Add(0);
                    break;
                case Phase.Empty:
                    // 빈방에는 악기 파지 캡처와 동일한 날씨 시계를 적용하고 입장 상태와 분리한다.
                    using (var empty = new RainPractice()) Render(empty,Nobody,level,70f/Rate);
                    WritePng($"LV{level}/empty.png");
                    poses.Clear().Append("frame,arm,eyes,lip,step,singing,lean,lift\n");
                    Visit();
                    frame=0;
                    phase=Phase.Capture;
                    break;
                case Phase.Capture:
                    Render(room,solo,level,frame/(float)Rate);
                    var pose=room.SoloPoseProbe;
                    var voice=room.VoiceProbe;
                    poses.Append(FormattableString.Invariant($"{frame},{pose.x},{pose.y},{pose.z},{pose.w},{voice.x},{voice.y},{voice.z}\n"));
                    if (frame==70) singing=voice.x;
                    if (frame==152) paused=voice.x;
                    WritePng($"LV{level}/frames/{frame:D3}.png");
                    if (++frame==Frames)
                    {
                        byte[] csv=System.Text.Encoding.UTF8.GetBytes(poses.ToString());
                        using (var stream=bundle.CreateEntry($"LV{level}/poses.csv",CompressionLevel.NoCompression).Open())
                            stream.Write(csv,0,csv.Length);
                        Note(FormattableString.Invariant($"LEVEL level={level} frames={frame} singing70={singing:F5} paused152={paused:F5}"));
                        if (!(Mathf.Abs(singing-1)<.001f && Mathf.Abs(paused)<.001f)) { Stop("ABORT voice"); return; }
                        if (++level<=3) phase=Phase.Empty;
                        else
                        {
                            bundle.Dispose();
                            bundle=null;
                            Note($"CAPTURE frames={Frames} fps={Rate} levels=3 png={saved}");
                            phase=Phase.Done;
                        }
                    }
                    break;
                case Phase.Done:
                    Stop("PASS");
                    break;
            }
        }

        void WritePng(string name)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                snapshot.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
            }
            finally { RenderTexture.active = previous; }
            byte[] png = snapshot.EncodeToPNG();
            using var stream = bundle.CreateEntry(name,CompressionLevel.NoCompression).Open();
            stream.Write(png,0,png.Length);
            saved++;
        }

        void OnApplicationPause(bool pause) { if (pause) Stop("ABORT pause"); }
        void OnApplicationFocus(bool focus) { if (!focus) Stop("ABORT focus"); }
        void OnDestroy() { Stop("ABORT destroy"); }

        void Stop(string reason)
        {
            if (!active) return;
            active=false;
            Application.logMessageReceivedThreaded -= OnLog;
            try
            {
                Screen.sleepTimeout=savedSleep;
                Application.targetFrameRate=savedRate;
                if (room!=null) room.Dispose();
                if (solo[0]!=null) solo[0].Dispose();
                if (target!=null) { target.Release(); Destroy(target); }
                if (snapshot!=null) Destroy(snapshot);
                if (bundle!=null) bundle.Dispose();
                Note(error ? "ABORT unity" : reason);
            }
            finally { Application.Quit(); }
        }
    }
}
#endif
