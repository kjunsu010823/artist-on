#if ARTIST_ON_STAGE
using System;
using System.Collections;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn
{
    public sealed partial class ArtistOnApp
    {
        IEnumerator RunStageProbe()
        {
#if UNITY_ANDROID
            if(TryStudioSmoke())yield break;
#endif
            if (StageProbe.Soak)
            {
                Go(Page.Idle);
                SetFocusRoom(2, true);
                gameObject.AddComponent<StageSoak>().Arm(this, player.StageSource, StageProbe.SoakId);
                yield break;
            }
            Go(Page.Idle);
            SetFocusRoom(2, true);
            if (page != Page.Idle || a.artists.Count != 4 || !a.artists.TrueForAll(p => p.Room == 2))
                throw new InvalidOperationException("Expected four performers in FocusBand");

            // 준비 단계를 가려서 녹화 시 첫 번째 검정색이 아닌 프레임이 지정된 곡 위치와 일치하게 한다.
            var cover = Ui.Shape(transform, "Stage preroll", null, Color.black, Image.Type.Simple);
            Ui.Fill(cover.rectTransform);
            cover.raycastTarget = true;
            var music = player.StageSource;
            if (music == null || music.clip == null || a.music.current != 0)
                throw new InvalidOperationException("Expected the default song");
            var capture = StageProbe.Mix ? StageMixCapture.Prepare() : null;
            if (music.clip.loadState == AudioDataLoadState.Unloaded) music.clip.LoadAudioData();
            yield return new WaitForSecondsRealtime(1);
            while (music.clip.loadState == AudioDataLoadState.Loading) yield return null;
            if (music.clip.loadState != AudioDataLoadState.Loaded)
                throw new InvalidOperationException("Stage clip load failed");
            cover.rectTransform.SetAsLastSibling();
            Debug.Log($"ON_STAGE READY variant={StageProbe.Variant} at={StageProbe.At} wait={StageProbe.Wait} width={Screen.width} height={Screen.height}");
            yield return new WaitForSecondsRealtime(StageProbe.Wait);
            while (!Application.isFocused || AudioListener.pause) yield return null;
            music.timeSamples = Mathf.Min(StageProbe.At * music.clip.frequency, music.clip.samples - 1);
            a.music.paused = false;
            Go(Page.Idle);
            world.Refresh();
            Canvas.ForceUpdateCanvases();
            if (capture != null) capture.Trigger();
            music.Play();
            StageProbe.Start(music);
            cover.gameObject.SetActive(false);
            Destroy(cover.gameObject);
        }
    }

    public sealed partial class AlbumPlayer
    {
        internal AudioSource StageSource => source;
    }

    // 독립 테스트 패키지에서만 실행 인자를 읽는다. 기기 음량이나 정식 패키지의 저장 데이터를 바꾸지 않는다.
    internal static class StageProbe
    {
        internal static string Variant { get; private set; }
        internal static bool Active { get; private set; }
        internal static bool Legacy => Variant == "before";
        internal static int At { get; private set; }
        internal static int Wait { get; private set; }
        internal static bool Mix { get; private set; }
        internal static bool BudgetTest { get; private set; }
        internal static bool Soak { get; private set; }
        internal static int SoakWindow { get; private set; }
        internal static long SoakId { get; private set; }
        internal static double StartDsp { get; private set; }

        internal static bool ReadLaunch()
        {
            using var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unity.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            Variant = intent.Call<string>("getStringExtra", "stage");
            Active = Variant == "before" || Variant == "after";
            if (!Active) return false;
            Soak = Variant == "after" && intent.Call<bool>("getBooleanExtra", "soak", false);
            if (Soak)
            {
                AudioListener.volume = 0;
                SoakWindow = intent.Call<int>("getIntExtra", "soakWindow", 450) == 300 ? 300 : 450;
                string key = intent.Call<string>("getStringExtra", "soakId");
                SoakId = long.TryParse(key, out long value) && value > 0 ? value :
                    DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            }
            BudgetTest = !Soak && intent.Call<bool>("getBooleanExtra","budget",false);
            Mix = !Soak && intent.Call<bool>("getBooleanExtra", "mix", false);
            At = Mathf.Clamp(intent.Call<int>("getIntExtra", "at", 60), 0, 105);
            Wait = Mathf.Clamp(intent.Call<int>("getIntExtra", "wait", 6), 1, 20);
            string orientation = intent.Call<string>("getStringExtra", "orient");
            if (orientation == "wide") Screen.orientation = ScreenOrientation.LandscapeLeft;
            if (orientation == "tall") Screen.orientation = ScreenOrientation.Portrait;
            return true;
        }

        static AudioSource source;
        static AudioClip track;
        static readonly float[] mix = new float[512];
        static int frame, redraws;
        static double last, started;
        static float rms, delta, low, high, soft, strong;

        internal static void Start(AudioSource song)
        {
            StartDsp = AudioSettings.dspTime;
            source = song;
            track = song.clip;
            last = started = Time.realtimeSinceStartupAsDouble;
            frame = Time.frameCount;
            AudioSettings.GetDSPBufferSize(out int block, out int blocks);
            Debug.Log(FormattableString.Invariant($"ON_STAGE START variant={Variant} hz={track.frequency} sample={source.timeSamples} dsp={StartDsp:F6} outputHz={AudioSettings.outputSampleRate} block={block} blocks={blocks} target={Application.targetFrameRate} width={Screen.width} height={Screen.height}"));
        }

        internal static void Rendered(float beat, float strength, float lensHeight, int room, bool idle)
        {
            if (Soak) { StageSoak.Rendered(room, idle); return; }
            if (source == null || source.clip != track || track == null || !idle || room != 2) return;
            double now = Time.realtimeSinceStartupAsDouble;
            int sample = source.timeSamples;
            // 자세에 사용한 박자부터 렌더링 제출까지의 오디오 샘플 차이를 기록한다. 실제 스피커 지연을 뜻하지는 않는다.
            delta = Mathf.Max(delta, Mathf.Abs(sample / (float)track.frequency - beat * (60f / 95f)) * 1000);
            AudioListener.GetOutputData(mix, 0);
            float energy = 0;
            foreach (float x in mix) energy += x * x;
            rms = Mathf.Max(rms, Mathf.Sqrt(energy / mix.Length));
            low = redraws == 0 ? lensHeight : Mathf.Min(low, lensHeight);
            high = redraws == 0 ? lensHeight : Mathf.Max(high, lensHeight);
            soft = redraws == 0 ? strength : Mathf.Min(soft, strength);
            strong = redraws == 0 ? strength : Mathf.Max(strong, strength);
            redraws++;
            double dt = now - last;
            if (dt < 1) return;
            Debug.Log(FormattableString.Invariant($"ON_STAGE RUN variant={Variant} t={now-started:F4} dt={dt:F4} frames={Time.frameCount-frame} renders={redraws} fps={(Time.frameCount-frame)/dt:F2} world={redraws/dt:F2} low={low:F4} high={high:F4} strengthMin={soft:F4} strengthMax={strong:F4} playing={(source.isPlaying ? 1 : 0)} sample={sample} dsp={AudioSettings.dspTime:F5} beat={beat:F5} poseSampleMs={delta:F2} mixRms={rms:F6}"));
            last = now;
            frame = Time.frameCount;
            redraws = 0;
            rms = delta = 0;
        }
    }
}
#endif
