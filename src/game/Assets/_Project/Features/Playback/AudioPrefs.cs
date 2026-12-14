using System;
using UnityEngine;

namespace MusicTycoon.Features.Playback
{
    /// <summary>Volumes 0~1 from the server settings (FR-020). Music players listen to <see cref="Changed"/>.</summary>
    public static class AudioPrefs
    {
        public static float Sfx { get; private set; } = .8f;
        public static float Bgm { get; private set; } = .8f;
        public static event Action Changed;

        /// <summary>Server values are 0~100.</summary>
        public static void Set(int sfx, int bgm)
        {
            Sfx = Mathf.Clamp01(sfx / 100f);
            Bgm = Mathf.Clamp01(bgm / 100f);
            Changed?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Sfx = Bgm = .8f;
            Changed = null;
        }
    }
}
