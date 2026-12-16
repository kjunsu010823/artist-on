using System.Collections.Generic;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Playback
{
    /// <summary>Short sounds at the effect volume (FR-020). Clips load from Resources/Audio/sfx_&lt;name&gt;.</summary>
    public static class Sfx
    {
        // One source per sound: repeating a sound restarts it, and its pitch leaves the others alone.
        private static readonly Dictionary<string, AudioSource> Sources = new();
        private static GameObject player;

        public static void Play(string name, float pitch = 1)
        {
            if (!Application.isPlaying || AudioPrefs.Sfx <= 0) return;
            if (player == null)
            {
                player = new GameObject("Sound effects");
                Object.DontDestroyOnLoad(player);
            }
            if (!Sources.TryGetValue(name, out var source))
            {
                source = Sources[name] = player.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.clip = Resources.Load<AudioClip>("Audio/sfx_" + name);
                if (source.clip == null) Debug.LogWarning("Sound effect missing: Audio/sfx_" + name);
            }
            if (source.clip == null) return;
            source.volume = AudioPrefs.Sfx;
            source.pitch = pitch;
            source.Play();
        }

        private static void Click(Button _) => Play("button");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Sources.Clear();
            player = null;
            Ui.Clicked -= Click;
            Ui.Clicked += Click;
        }
    }
}
