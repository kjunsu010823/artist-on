using UnityEngine;

namespace MusicTycoon.Features.Playback
{
    /// <summary>
    /// The agency BGM (FR-009): an unlocked song's full mix, looping, chosen in the showcase, or the default theme
    /// while none is chosen. It steps aside while stems or a reward scene play. Clips load from Resources/Audio/&lt;fullMixKey&gt;.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BgmPlayer : MonoBehaviour
    {
        private const string DefaultTheme = "bgm_default_theme";
        private static BgmPlayer instance;
        private AudioSource source;
        private string currentKey;
        private int ducks;
        private bool paused;
        internal static bool Paused => instance != null && instance.paused;

        private static BgmPlayer Instance
        {
            get
            {
                if (instance != null) return instance;
                var go = new GameObject("BGM player");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<BgmPlayer>();
                instance.source = go.AddComponent<AudioSource>();
                instance.source.loop = true;
                instance.source.playOnAwake = false;
                return instance;
            }
        }

        /// <summary>Empty or null plays the default theme.</summary>
        public static void PlayMix(string fullMixKey)
        {
            var player = Instance;
            if (string.IsNullOrEmpty(fullMixKey)) fullMixKey = DefaultTheme;
            if (fullMixKey == player.currentKey) return;
            player.currentKey = fullMixKey;
            player.paused = false;
            player.source.Stop();
            player.source.clip = null;
            var clip = Resources.Load<AudioClip>("Audio/" + fullMixKey);
            if (clip == null)
            {
                Debug.LogWarning("BGM clip missing: Audio/" + fullMixKey);
                if (fullMixKey == DefaultTheme) return;
                clip = Resources.Load<AudioClip>("Audio/" + DefaultTheme); // a chosen song not in this build: keep the theme
                if (clip == null) return;
            }
            player.source.clip = clip;
            player.Apply();
            if (player.ducks == 0) player.source.Play();
        }

        private static readonly System.Collections.Generic.Dictionary<string, bool> shipped = new();

        /// <summary>Whether this build carries the clip, e.g. a default lo-fi track whose file was added later.</summary>
        public static bool Has(string fullMixKey)
        {
            if (string.IsNullOrEmpty(fullMixKey)) return false;
            if (!shipped.TryGetValue(fullMixKey, out bool ok))
                shipped[fullMixKey] = ok = Resources.Load<AudioClip>("Audio/" + fullMixKey) != null;
            return ok;
        }

        /// <summary>Counted pause: every Duck(true) needs a Duck(false).</summary>
        public static void Duck(bool on)
        {
            if (instance == null) return;
            instance.ducks = Mathf.Max(0, instance.ducks + (on ? 1 : -1));
            instance.UpdatePlayback();
        }

        // The hub's pause survives a preview or reward completing. It never changes the saved song.
        internal static void TogglePause()
        {
            if (instance == null || instance.source.clip == null) return;
            instance.paused = !instance.paused;
            instance.UpdatePlayback();
        }

        private void UpdatePlayback()
        {
            if (source.clip == null) return;
            if (paused || ducks > 0) source.Pause();
            else if (source.time > 0) source.UnPause();
            else source.Play(); // chosen while ducked, never started
        }

        private void OnEnable() => AudioPrefs.Changed += Apply;
        private void OnDisable() => AudioPrefs.Changed -= Apply;
        private void Apply() => source.volume = AudioPrefs.Bgm;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => instance = null;
    }
}
