using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MusicTycoon.Features.Playback
{
    /// <summary>
    /// Plays one song as session stems (FR-008). Every stem of the song starts at the same DSP time and loops; a part
    /// is heard by raising its volume, so adding a part never restarts the music. Changes wait for the next bar
    /// (NFR-007). Stems of a song share length, BPM and start point (asset rule), which keeps the loops in step.
    /// Clips load from Resources/Audio/&lt;audioKey&gt;; a missing clip is skipped and counted in <see cref="Missing"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StemPlayer : MonoBehaviour
    {
        private const double StartDelay = .2;
        private const float Fade = .05f;

        private readonly Dictionary<(long session, int level), AudioSource> sources = new();
        private readonly Dictionary<long, int> wanted = new();
        private double startDsp = -1;
        private double barSeconds = 240.0 / 90;
        private double firstBar;               // seconds into the stems where bar 1 starts
        private double loopSeconds;            // stem length; the bar grid restarts with each loop
        private Coroutine pendingChange;

        public int Missing { get; private set; }
        public bool IsPlaying => startDsp > 0;

        internal double PlaybackBeat
        {
            get
            {
                double elapsed = System.Math.Max(0, AudioSettings.dspTime - startDsp);
                double position = loopSeconds > 0 ? elapsed % loopSeconds : elapsed;
                return (position - firstBar) * 4 / barSeconds;
            }
        }

        public static StemPlayer Create(Transform parent)
        {
            var go = new GameObject("Stem player");
            go.transform.SetParent(parent, false);
            return go.AddComponent<StemPlayer>();
        }

        /// <summary>
        /// Replaces the song. <paramref name="bpm"/> sets the bar length (4/4) and <paramref name="firstBeatMs"/> where
        /// bar 1 starts in the stems; part changes land on that grid.
        /// </summary>
        public void Load(IEnumerable<(long sessionId, int soundLevel, string audioKey)> stems, double bpm, int firstBeatMs)
        {
            Stop();
            foreach (var source in sources.Values) Destroy(source);
            sources.Clear();
            wanted.Clear();
            Missing = 0;
            barSeconds = 240.0 / System.Math.Max(30, bpm);
            firstBar = System.Math.Max(0, firstBeatMs) / 1000.0;
            loopSeconds = 0;
            foreach (var (sessionId, soundLevel, audioKey) in stems)
            {
                var clip = Resources.Load<AudioClip>("Audio/" + audioKey);
                if (clip == null)
                {
                    Missing++;
                    continue;
                }
                var source = gameObject.AddComponent<AudioSource>();
                source.clip = clip;
                source.loop = true;
                source.playOnAwake = false;
                source.volume = 0;
                sources[(sessionId, soundLevel)] = source;
                loopSeconds = System.Math.Max(loopSeconds, (double)clip.samples / clip.frequency);
            }
        }

        public void Play()
        {
            if (IsPlaying || sources.Count == 0) return;
            BgmPlayer.Duck(true);
            startDsp = AudioSettings.dspTime + StartDelay;
            foreach (var source in sources.Values) source.PlayScheduled(startDsp);
            ApplyNow();
        }

        public void Stop()
        {
            if (pendingChange != null) StopCoroutine(pendingChange);
            pendingChange = null;
            foreach (var source in sources.Values)
                if (source != null) source.Stop();
            if (startDsp > 0) BgmPlayer.Duck(false);
            startDsp = -1;
        }

        /// <summary>Level 0 mutes the session; <see cref="Skilled"/> plays it. Applied at the next bar while playing.</summary>
        public void SetPart(long sessionId, int soundLevel)
        {
            wanted[sessionId] = soundLevel;
            if (!IsPlaying) return;
            if (pendingChange != null) StopCoroutine(pendingChange);
            pendingChange = StartCoroutine(ApplyAtNextBar());
        }

        public void ClearParts()
        {
            var sessions = new List<long>(wanted.Keys);
            foreach (long session in sessions) wanted[session] = 0;
            if (IsPlaying) ApplyNow();
        }

        private IEnumerator ApplyAtNextBar()
        {
            double elapsed = System.Math.Max(0, AudioSettings.dspTime - startDsp);
            double loop = loopSeconds > 0 ? loopSeconds : double.MaxValue;
            double inLoop = elapsed % loop;
            double bar = firstBar + System.Math.Max(0, System.Math.Ceiling((inLoop - firstBar) / barSeconds)) * barSeconds;
            if (bar > loop) bar = loop + firstBar;     // the next bar line is in the next loop
            double next = startDsp + (elapsed - inLoop) + bar;
            while (AudioSettings.dspTime < next - Fade) yield return null;
            ApplyNow();
            pendingChange = null;
        }

        private void ApplyNow()
        {
            float volume = AudioPrefs.Bgm;
            foreach (var pair in sources)
            {
                wanted.TryGetValue(pair.Key.session, out int level);
                pair.Value.volume = level == pair.Key.level ? volume : 0;
            }
        }

        private void OnEnable() => AudioPrefs.Changed += ApplyVolume;

        private void OnDisable()
        {
            AudioPrefs.Changed -= ApplyVolume;
            Stop();
        }

        private void ApplyVolume()
        {
            if (IsPlaying) ApplyNow();
        }

        /// <summary>The one stem level songs have: every rank plays the skilled take (D-42, 12/18).</summary>
        public const int Skilled = 2;

        /// <summary>The song's tempo from the server, or the genre default from the asset list (발라드 72, R&B 90).</summary>
        public static double Bpm(double songBpm, string genreCode) => songBpm > 0 ? songBpm : genreCode == "BALLAD" ? 72 : 90;
    }
}
