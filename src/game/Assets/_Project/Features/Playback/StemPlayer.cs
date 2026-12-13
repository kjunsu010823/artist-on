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
        private Coroutine pendingChange;

        public int Missing { get; private set; }
        public bool IsPlaying => startDsp > 0;

        public static StemPlayer Create(Transform parent)
        {
            var go = new GameObject("Stem player");
            go.transform.SetParent(parent, false);
            return go.AddComponent<StemPlayer>();
        }

        /// <summary>Replaces the song. <paramref name="bpm"/> sets the bar length (4/4) for part changes.</summary>
        public void Load(IEnumerable<(long sessionId, int soundLevel, string audioKey)> stems, int bpm)
        {
            Stop();
            foreach (var source in sources.Values) Destroy(source);
            sources.Clear();
            wanted.Clear();
            Missing = 0;
            barSeconds = 240.0 / Mathf.Max(30, bpm);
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

        /// <summary>Level 0 mutes the session; 1 rough, 2 skilled (rank 2~3). Applied at the next bar while playing.</summary>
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
            double now = AudioSettings.dspTime;
            double elapsed = System.Math.Max(0, now - startDsp);
            double next = startDsp + System.Math.Ceiling(elapsed / barSeconds) * barSeconds;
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

        /// <summary>Rank 0~1 (입문 · 실무) plays the rough stem, 2~3 (숙련 · 전문) the skilled one (D-42).</summary>
        public static int SoundLevel(int rank) => rank >= 2 ? 2 : 1;

        /// <summary>Tempo per genre from the asset list (발라드 72, R&B 90).</summary>
        public static int Bpm(string genreCode) => genreCode == "BALLAD" ? 72 : 90;
    }
}
